# Linux 동시 로그인 회귀 시험

`node run.mjs`는 Docker Compose 프로젝트를 새로 만들어 MySQL, 게임 API, k6를 내부 네트워크에서 실행한다. 외부에 포트를 열지 않는다. MySQL에 과거 이력이 담긴 테스트 스냅샷을 복원하고, API를 시작하기 전에 `restore-stats.sql`로 통계를 갱신한다. 실행을 마치면 이번에 만든 프로젝트의 컨테이너와 볼륨을 제거한다.

## 실행 준비

- Docker의 Linux 컨테이너와 Compose, Node.js 20 이상, 서버의 `bootJar` 파일을 사용한다.
- `music_tycoon` 전용 테스트 SQL 덤프와 같은 계정의 `guests.json`을 준비한다. SQL 덤프는 스키마 안의 테이블과 Flyway 이력을 포함해야 한다. **한 회차의 최대 인원**만큼 서로 다른 게스트 계정과 기획사가 필요하다. 기본 시험은 최소 1,000개, 3,000명 시험은 최소 3,000개가 필요하다.
- 스키마 덤프 뒤에 UTF-8 더미 데이터를 덧붙이면 덤프 끝에서 연결 설정이 바뀔 수 있다. 더미 데이터 INSERT 직전에 `SET NAMES utf8mb4;`를 명시한다. UTC 기준으로 생성한 이력에는 `SET time_zone = '+00:00';`도 적용한다.
- `guests.json`은 각 원소가 `userId`, `agencyId`, `guestKey`를 가진 배열이다. 각 회차는 배열 앞에서부터 가상 사용자 한 명당 한 계정을 배정한다. 실행기는 전체 계획에 필요한 범위에서 계정 수, 값의 형식과 중복을 먼저 검사한다. DB 복원 후 활성 게스트 계정과 소속 기획사, 게스트 키가 일치하는지도 확인한다. 누락이나 불일치가 있으면 첫 부하를 보내기 전에 중단한다.
- 덤프와 키 파일은 저장소 밖에 둔다. HTTP 디버깅과 요청 본문 로깅을 끈다.
- 기본 CPU 할당은 논리 CPU가 16개인 검증 장비 기준이다. k6는 0–3, API는 4–11, MySQL은 12–15를 쓴다. 다른 장비에서는 서로 겹치지 않게 `LOAD_K6_CPUS`, `LOAD_API_CPUS`, `LOAD_DB_CPUS`를 지정하고 `LOAD_K6_PROCS`를 k6에 배정한 CPU 수에 맞춘다. 커널과 물리 장비는 공유한다.

## 실행

저장소 루트에서 PowerShell로 실행한다. 마지막 경로에는 각 시험에 사용할 새 출력 폴더를 지정한다.

```powershell
Push-Location src/server
./gradlew.bat bootJar
Pop-Location
$jar = (Get-ChildItem -LiteralPath ./src/server/build/libs -Filter '*.jar' |
    Where-Object { $_.Name -notlike '*-plain.jar' }).FullName
node ./tools/load-test/run.mjs $jar D:/fixtures/before.sql D:/fixtures/guests.json D:/results/queue-1024
```

기본 순서는 500명 세 번, 1,000명 두 번이다. 출력 폴더 뒤에 `500 1000`을 붙이면 각 한 번씩 실행한다. 1,500명 이상은 직접 지정할 때만 실행한다. 아래 예시는 3,000개 이상의 계정이 있는 별도 덤프로 세 회차를 실행한다.

```powershell
node ./tools/load-test/run.mjs $jar D:/fixtures/large.sql D:/fixtures/large-guests.json D:/results/large 1500 2000 3000
```

컨테이너 기본 설정은 `MUSIC_TYCOON_ACCEPT_COUNT=1024`, `MUSIC_TYCOON_HTTP_THREADS=24`다. 비교할 때는 같은 JAR과 초기 스냅샷을 사용하고 한 번에 한 변수만 바꾼다. `LOAD_JRE_IMAGE`로 Java 21과 curl이 있는 로컬 이미지나 고정된 이미지 다이제스트를 지정할 수 있다. API는 항상 인자로 넘긴 JAR을 사용한다.

각 회차에서 동시에 시작한 가상 사용자 한 명이 게스트 로그인 한 번과 HUD 조회 12번을 수행한다. HUD 응답 후 다음 조회까지 1초를 기다린다. 애플리케이션 재시도와 시작 시각 분산은 없다. 요청 제한은 10초, 회차 간 대기는 5초다. 이 도구는 빠르게 회귀를 확인하기 위해 첫 회차부터 측정한다. TS-050과 TS-051의 본시험에는 연결 검사와 예열을 추가하고 Spring 지표도 수집했다. 응답이 늦어질수록 사용자별 요청 빈도가 낮아지므로 결과를 초당 고정 요청 수를 유지하는 시험과 구분한다.

## 로그인 직후 첫 HUD 비교

기본 12회 조회에서 `hud_first_ms`는 로그인 후 첫 성공 응답, `hud_tail_ms`는 7번째부터 12번째까지의 성공 응답이다. `hud_ms`는 전체 HUD 응답이다. `login_total_ms`는 TCP 연결이 포함된 로그인 시간이다. 한 회차에서 성공한 첫 HUD 수가 가상 사용자 수와 같은지 확인하고 오류·누락 건수도 함께 본다. 각 회차의 p95는 별도로 기록한다. 로그인 p95와 첫 HUD p95를 더한 값을 개별 플레이어의 p95로 사용하지 않는다.

## 게임 설정 캐시 비교

기본값은 `LOAD_RULES_MODE=off`다. 캐시 시험에는 버전별 설정 조회와 지표가 포함된 JAR이 필요하다. 각 모드를 실행할 때마다 같은 덤프를 새 MySQL에 복원한다.

| 모드 | 게임 설정 조회 방식 | 시험 환경 |
| --- | --- | --- |
| `off` | 요청 안에서만 설정을 재사용 | 기본 MySQL과 API |
| `local` | MySQL에서 확인한 버전의 설정을 Caffeine에 저장 | 버전 테이블과 트리거 추가 |
| `redis-only` | Caffeine을 사용하지 않고 HUD 요청에서 해당 버전을 Redis로 조회 | 버전 테이블, 트리거와 독립 Redis 컨테이너 추가 |
| `redis` | Caffeine 적재·갱신 때 Redis에서 같은 버전을 조회 | `local` 구성에 독립 Redis 컨테이너 추가 |

아래 PowerShell 예시는 캐시 기능이 포함된 동일 JAR로 네 모드를 차례로 실행한다. SQL 개선 전 기준선도 필요하면 변경 전 JAR로 `off` 시험을 따로 실행한다.

```powershell
$previousMode = $env:LOAD_RULES_MODE
try {
    foreach ($mode in 'off', 'local', 'redis-only', 'redis') {
        $env:LOAD_RULES_MODE = $mode
        node ./tools/load-test/run.mjs $jar D:/fixtures/large.sql D:/fixtures/large-guests.json "D:/results/rules-$mode" 1500 2000 3000
        if ($LASTEXITCODE -ne 0) { throw "$mode 시험 실패" }
    }
} finally {
    $env:LOAD_RULES_MODE = $previousMode
}
```

- `local`, `redis-only`, `redis`는 게스트 대조를 마친 뒤 API 기동 전에 `src/server/src/main/resources/db/optional/game-config-cache.sql`을 이번 시험에서 생성한 MySQL에만 관리자로 실행한다. API는 계속 `tester` 계정으로 접속한다.
- `redis-only`와 `redis`에서는 `redis:7.4-alpine`을 사용한다. 포트는 외부에 공개하지 않고 실행마다 임시 암호를 생성한다. 메모리 한도는 128MB, 정책은 `allkeys-lru`이며 RDB 자동 저장과 AOF는 끈다. 기본적으로 k6와 같은 논리 CPU를 공유한다. 별도 할당은 `LOAD_REDIS_CPUS`로 지정한다.
- 캐시 모드에서는 기동 시 설정 적재를 확인한 뒤 부하를 시작한다. `*-rules.json`에 모드, 누적 카운터와 차이(`delta`)를 남긴다. 첫 파일의 `before`에는 초기 적재가 포함되며 후속 파일의 `before`는 직전 회차의 `after`다. 두 값의 차이에는 회차 간 휴지기의 변화도 들어간다. `db_load`는 설정 사본을 MySQL에서 읽으려 한 횟수다. Redis는 처음에 비어 있어 `redis_miss` 후 `redis_write`가 증가한다. `redis_error`가 발생하면 캐시 비교를 중단한다.
- `redis-only`는 회차마다 `local_hit`과 `local_miss`의 증가량이 모두 0이고 `redis_hit`이 증가해야 한다. 앱의 `redis_hit`과 `redis_miss` 증가량을 독립 Redis의 `INFO stats`에서 얻은 `keyspace_hits`, `keyspace_misses` 증가량과 각각 대조한다. 정산 중 이미 설정을 읽은 요청은 그 값을 계속 쓰므로 전체 HUD 요청 수와 Redis 조회 수가 다를 수 있다.
- `local`과 `redis`는 회차마다 `local_hit`이 증가해야 한다. `redis`에서는 30초 이후 첫 조회가 비동기 갱신을 유발할 수 있어 짧은 회차에서 `redis_hit`이 0이어도 정상이다.

## 판정과 산출물

다음 다섯 가지 인원만 지정할 수 있다. 회차별로 모든 요청이 성공해야 한다.

| 동시 접속 인원 | 로그인 | HUD 조회 | 전체 요청 |
|---:|---:|---:|---:|
| 500 | 500 | 6,000 | 6,500 |
| 1,000 | 1,000 | 12,000 | 13,000 |
| 1,500 | 1,500 | 18,000 | 19,500 |
| 2,000 | 2,000 | 24,000 | 26,000 |
| 3,000 | 3,000 | 36,000 | 39,000 |

- 로그인한 사용자 ID, 소속 기획사 유무와 토큰, HUD 수치와 활동 응답도 확인한다. 첫 실패가 발생한 회차에서 멈추고 로그를 남긴다.
- `*.txt`는 k6 출력, `*.html`은 대시보드, `*.json`은 요약 통계다. `tcp_refused`와 전체 전송 오류를 구분한다. `login_tcp_ms`는 TCP 연결, `login_total_ms`는 연결을 포함하는 로그인 호출 전체, `guest_session_ms`와 `hud_ms`는 성공한 HTTP 요청의 전송·대기·수신 시간이다.
- `*-tcp.json`은 API 네트워크의 커널 카운터 전후 값과 차이다. `ListenOverflows`와 `ListenDrops`가 증가하면 성공률이 100%여도 대기열 포화를 조사한다. `limit`은 Linux의 `somaxconn`, `queue`는 Tomcat에 전달한 값이다. 설정값은 실제 큐 점유량과 구별한다.
- `restore-stats.tsv`는 스냅샷 복원 후 통계 갱신 결과다. MySQL이 훈련 이력을 0행으로 잘못 추정하면 HUD 요청마다 전체 훈련 이력을 훑을 수 있다. 테스트 DB의 통계를 갱신하고 `EXPLAIN ANALYZE`에서 `fk_artist_owner`와 `uq_training_active_artist` 사용을 확인한다. 이 단계는 테스트 데이터 복원용이며 게임 시작이나 요청마다 실행하지 않는다.

## TS-054 혼합 플레이 회귀 시험

기본 로그인 집중 시험과 별개로 `LOAD_PLAY_ARM`을 지정한다. 한 프로세스에 규모 하나만 주며 매번 새 격리 DB를 사용한다. 이 시나리오는 실제 훈련비를 차감하고 배정 상태를 바꾼다. 운영 DB나 기존 플레이 스키마에 시험 SQL을 실행하지 않는다.

```powershell
$env:LOAD_PLAY_ARM = "events"
foreach ($n in 1500, 2000, 3000) {
    node run.mjs $afterJar $fixture $guestFile "./events-$n" $n
}
Remove-Item Env:LOAD_PLAY_ARM
```

- `poll`은 TS-053 마지막 JAR과 15초 주기 HUD를 사용한다. `events`는 마이그레이션이 포함된 새 JAR과 이벤트 기반 HUD를 사용한다. 양쪽 모두 local Caffeine과 목표 캐시의 선택 SQL을 적용한다. k6 초기화는 계정 50개로 로그인과 첫 HUD만 실행한다.
- 공통 입력은 대기 중인 멤버가 있고 진행 중인 활동이 없는 테스트 계정 스냅샷과 같은 순서의 `guests.json`이다. TS-054에서는 3,000개 기획사와 기존 원장 192,108건을 사용했다. `play.mjs`는 500명 묶음마다 기존 잔액 50골드 이상, 훈련 가능 멤버 보유 여부를 확인하고 행동 대상을 결정한다. 고정된 배정은 결과 디렉터리의 `actions.json`으로 비교한다.
- `events`는 더미 계정에만 `idle-seed.sql`로 창립 직후 계약과 5분·6시간·31일 미접속 조건을 만든다. 초기 잔액은 바꾸지 않는다. 테스트가 끝나면 원장 합계와 최신 잔액, 정산 구간 연결, 수입·비용 전표를 대조한다. `idle-check.sql`의 훈련비 확인 기준 ID 292109는 해당 스냅샷 전용이다.
- 가상 사용자마다 한 번 로그인한 뒤 첫 HUD 수신부터 42초 동안 플레이한다. 방치 40%, 훈련 20%, 알바 배정 10%, 백그라운드 복귀 20%, 강제 종료 후 재로그인 10%의 가정이다. 시설 조회와 응답 후 5초 간격 알림 목록을 포함한다. 화면별 모든 리소스와 설정·음악·경매 목록은 포함하지 않는다. 예측 수입과 단순 화면 이동에는 HUD를 요청하지 않는다.
- 요청 제한은 10초며 실패 시 해당 사용자 흐름을 종료하고 재시도하지 않는다. `iterations`에는 도중에 실패한 사용자도 포함될 수 있다. `login_to_hud_ms.count`와 동작별 성공 수를 함께 확인한다. 지연은 HTTP 요청 하나의 p95와 로그인부터 첫 HUD 성공까지의 p95로 구분한다. 전후 모두 부하 툴의 대시보드 HTML, 표준 출력과 요약 JSON을 보존한다.
- 초기 시험 보고서의 JVM·MySQL 계측은 별도 수집기로 수행했다. 이 실행기는 동일한 k6 행동 시나리오와 DB 대사를 재현한다. `LOAD_PLAY_ARM`을 설정하지 않으면 기존 부하 시나리오를 실행한다.
- 추가 복구 시험은 `events`에서 `LOAD_RETRY_HUD=1`로 켠다. 실패한 HUD GET만 1초, 4초 뒤에 최대 2번 재시도한다. 첫 시도 실패는 HTTP 실패율과 타임아웃 임계치에 그대로 남으므로 최종 화면 진입에 모두 성공해도 종료 코드는 실패일 수 있다. `hud_retry_reqs`와 `login_to_hud_ms.count`를 함께 읽는다.

## DB 커넥션 풀과 HUD 작업자 분리 시험

`SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE`는 서버 한 대가 공유하는 최대 DB 연결 수다. 기본값은 10이다. `GAME_HUD_WORKERS`는 로그인 집중 시 HUD 조회를 처리하는 스레드 수다. 0이면 기존 동작대로 풀 크기와 10 중 작은 값으로 정한다. 양수를 지정하면 DB 풀 크기와 독립적으로 설정된다. 두 설정은 서버 시작 전에 지정한다. 실행기는 요청한 값과 부하 규모를 `pool-settings.json`에 기록한다. 실제 적용은 서버의 `hikaricp_connections_max`, `game_hud_workers_limit` 지표로 확인한다.

TS-055에서 시험한 8개 조합 중 풀 25개와 작업자 10개가 세 규모 모두 실패가 없고 기준 대비 첫 화면 p95의 평균 비율이 가장 낮았다. 이 조합으로 새 프로세스에서 3,000명 조건 한 회를 실행하는 예시다. 파일 인자는 위의 더미 데이터와 실행용 JAR 경로를 사용한다.

```powershell
$env:LOAD_PLAY_ARM = 'events'
$env:LOAD_RETRY_HUD = '0'
$env:SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE = '25'
$env:GAME_HUD_WORKERS = '10'
node tools/load-test/run.mjs $jar $snapshot $guests $newOutputDirectory 3000
```

1. 작업자 10개를 고정하고 DB 풀 크기 10, 15, 20, 25, 30을 비교한다.
2. 1단계의 최상위 풀 크기를 고정하고 작업자 10, 15, 20, 24를 비교한다. 첫 설정은 1단계 자료를 재사용한다.
3. 각 조합에서 1,500명, 2,000명, 3,000명을 세 번씩 실행한다. 새 출력 폴더와 초기 DB를 사용하며 시험 사이에는 부하를 겹치지 않는다. 실패한 실행의 요약과 출력을 보관한다.
4. 오류가 적은 조합을 우선한다. 성공한 사용자의 첫 화면 p95는 각 회차에서 구한 뒤 세 값의 중앙값과 범위를 확인한다. 단계별 탐색 결과는 시험한 조합에만 적용한다.

한 대의 API에 논리 CPU 8개, MySQL에 4개, k6에 4개를 할당한 시험 결과다. 운영에 적용할 때는 인스턴스 수에 따른 DB 전체 연결 수를 확인해야 한다. 3,000명 동시 시작에서 25/10은 세 번 모두 첫 HUD에 성공했고 첫 화면 진입 p95의 중앙값은 10.81초였다. 기존 10/10은 12.53초이며 첫 HUD 타임아웃 1,767건을 제외한 성공 사용자 기준이다. 훈련과 일감 배정의 p95는 증가했다. 서버 기본값은 유지한다.
