# server

Spring Boot 4 · Java 21 · Gradle · MySQL 8.4 · Flyway

뼈대 🟦 김준수. 패키지 주인은 [../README.md](../README.md) 5장.

- `com.musictycoon.common` · `wallet` · `account` · `music` · `production` · `summary` · `admin` · `ops` 🟦
- `com.musictycoon.agency` · `artist` · `gig` · `auction` · `mail` · `notification` · `tutorial` 🟩
- 첫 마이그레이션은 `docs/05-data/schema.sql`을 그대로 쓴다

## 실행

Docker Desktop을 켠 상태에서 `src/server`에서 실행한다.

```powershell
# 1) Java 없이: DB + API를 컨테이너로 (Unity · 어드민 웹 작업할 때)
docker compose --profile api up -d --build --wait    # API http://127.0.0.1:8080
docker compose --profile api down                    # 끄기 (DB 데이터는 남는다)

# 운영 콘솔까지: http://127.0.0.1:8081
docker compose --profile console up -d --build --wait
# Prometheus(19090)와 Grafana(13000, admin / local-grafana-1234)까지
docker compose --profile console --profile metrics up -d --build --wait

# 2) 서버 코드 작업할 때: DB만 컨테이너, API는 Gradle로
docker compose up -d --wait                          # MySQL 8.4, 127.0.0.1:13306
$env:MUSIC_TYCOON_DEV_FIXTURES = "true"; .\gradlew.bat bootRun
.\gradlew.bat test                                  # MySQL 8.4 컨테이너를 따로 띄워 통합 테스트
```

- 8080이 이미 쓰이고 있으면 `$env:MUSIC_TYCOON_API_PORT = "18080"` (컨테이너) 또는 `$env:PORT = "18080"` (bootRun)
- **Swagger UI** `http://127.0.0.1:8080/swagger-ui.html`. `POST /api/v1/auth/guest`로 받은 `accessToken`을 Authorize에 넣으면 바로 호출해 볼 수 있다
- **개발용 테스트 밴드**는 `MUSIC_TYCOON_DEV_FIXTURES=true`일 때 `POST /api/v1/dev/agency?full=true`로 편성한다. 처음부터 6명을 보유하므로 첫 영입을 시험할 때는 일반 기획사를 만든다.
- 컨테이너 실행의 첫 운영자는 `admin` / `local-admin-1234` (로컬 전용 기본값)
- 폰에서 붙을 때 `adb reverse tcp:8080 tcp:8080`

- 처음 시작할 때 Flyway가 `src/main/resources/db/migration`을 적용한다. 테이블 45개와 장르 2개 · 세션 6개가 생긴다
- `MUSIC_TYCOON_JWT_SECRET`(32바이트 이상)을 비워 두면 시작할 때마다 임의 키를 쓴다. 재시작하면 기존 토큰은 401이 된다
- AWS RDS는 `MUSIC_TYCOON_DB_URL` · `MUSIC_TYCOON_DB_USER` · `MUSIC_TYCOON_DB_PASSWORD`로 연결한다. URL에 `connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true`를 붙인다
- 첫 운영자: `MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD`(10자 이상)를 주고 한 번 시작하면 `admin`(ADMIN)이 생긴다. 운영자가 한 명이라도 있으면 아무 일도 하지 않는다
- 지표 수집: `MUSIC_TYCOON_METRICS_TOKEN`을 아는 수집기만 `/actuator/prometheus`를 읽는다. 비우면 아무도 읽을 수 없다
- 메신저 경보: `MUSIC_TYCOON_ALERT_WEBHOOK_URL`에 Mattermost · Slack · Discord의 수신 웹훅 주소를 넣는다. 비우면 콘솔에만 표시한다. 주소는 비밀이므로 저장소에 올리지 않는다
- Google 로그인: `MUSIC_TYCOON_GOOGLE_CLIENT_IDS`에 Android · 웹 OAuth 클라이언트 ID를 쉼표로. 비우면 503 `GOOGLE_NOT_CONFIGURED`

## 동시 접속과 DB 연결 대기

API 컨테이너도 아래 환경변수를 읽는다. Compose 실행 중 값을 바꾸면 API 컨테이너를 다시 생성한다. [Linux k6 동시 로그인 시험](../../tools/load-test/README.md)은 독립된 테스트 DB와 전용 네트워크에서 동시 접속을 재현하고 TCP 대기열 초과와 요청 성공률을 기록한다.

| 환경변수 | 기본값 | 역할 |
|---|---:|---|
| `MUSIC_TYCOON_ACCEPT_COUNT` | 1024 | Tomcat이 운영체제에 요청하는 수신 대기열 크기. 실제 크기는 OS에 따라 달라진다. |
| `MUSIC_TYCOON_HTTP_THREADS` | 24 | 동기 HTTP 요청을 처리하는 최대 스레드 수. HikariCP 연결 10개 기준의 시작값이다. |
| `SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE` | 10 | API 인스턴스 하나에서 로그인·HUD·일반 요청·배치가 공유하는 HikariCP의 최대 DB 연결 수. |
| `GAME_HUD_WORKERS` | 0 | 0이면 최대 DB 연결 수와 10 중 작은 값을 사용한다. 양수로 지정하면 풀 크기와 독립적으로 비동기 HUD 작업자 수를 정한다. |

커넥션 풀만 비교할 때는 `GAME_HUD_WORKERS=10`으로 고정한다. 작업자 수를 비교할 때는 먼저 선택한 풀 크기를 유지한다. 각 회차에서 Prometheus의 `hikaricp_connections_max`와 `game_hud_workers_limit`이 설정과 일치하는지 확인하고 `game_hud_workers_active`, `game_hud_reads_pending`, `hikaricp_connections_pending`을 함께 비교한다.

부하 시험에서는 한꺼번에 로그인하는 경우와 로그인 시각을 분산해 HUD·알림을 조회하는 경우를 분리한다. k6의 TCP 연결 거부 건수는 서버까지 도달한 요청 수와 함께 확인한다. 로그인에 실패하면 후속 조회 수가 줄어들므로 완료 건수가 같은 실행끼리 지연 시간을 비교한다.

스레드 수를 줄이면 일부 대기가 HTTP 요청 처리 전으로 옮겨갈 수 있다. 클라이언트의 로그인·HUD p95와 처리량, `hikaricp_connections_pending`, 커넥션 획득·점유 시간의 구간 평균을 같이 확인한다. 장시간 외부 호출이 많거나 DB 풀 크기를 변경한 환경은 별도로 재측정한다. 이전 Tomcat 기본 설정으로 비교하려면 `MUSIC_TYCOON_ACCEPT_COUNT=100`, `MUSIC_TYCOON_HTTP_THREADS=200`을 지정하고 서버를 재시작한다.

## HUD의 공통 설정 캐시 (TS-052)

HUD가 기획사 잠금을 잡고 완료된 일감을 정산한 뒤, 기존 요약 SQL에서 미수령 우편 수와 발매 여부를 함께 조회한다. 이때 읽은 기획사 레벨을 추천에 재사용한다. 잠금 해제 후보가 없으면 추천을 생략하고, 점수가 필요한 목표에서만 편성 점수를 계산한다.

| `GAME_RULES_MODE` | 범위 |
| --- | --- |
| `off` (기본값) | SQL 개선과 기존 요청 안의 설정 재사용. 별도 테이블이나 캐시 서비스 없이 동작한다. |
| `local` | 플레이어 HUD에서 버전이 일치하는 `game_config` 사본을 Caffeine으로 재사용한다. |
| `redis` | 동일한 Caffeine 경로에 Redis 7.4 공유 사본을 추가한다. 기동과 비동기 적재·갱신에 Redis를 사용한다. |
| `redis-only` | Caffeine 인스턴스를 만들지 않는다. 정산 중 설정을 이미 읽은 경우를 제외하고 HUD 요청마다 버전에 맞는 사본을 Redis에서 직접 읽는다. |

잔액·원장·활동 정산·운영자와 배치의 직접 조회는 MySQL에 둔다. 지급 처리 중 이미 읽은 설정은 요청 끝까지 유지한다. HUD 전체를 캐시하지 않는다. 곡과 일감의 변경 가능한 열은 계속 DB에서 읽는다.

### 로컬 Docker Compose에서 활성화

1. 기존 절차로 DB와 API를 먼저 실행해 Flyway를 끝낸다. 캐시를 사용할 DB에만 소유자 권한으로 [선택 설치 SQL](src/main/resources/db/optional/game-config-cache.sql)을 적용한다. 기존 테이블에 열을 추가하지 않고 버전 행 전용 테이블 1개와 DML 트리거 3개를 만든다. 캐시 활성화 전에 실행하고 복원한 DB에도 다시 적용한다. 기존 48개 테이블의 스키마 검사를 유지하기 위해 자동 마이그레이션과 분리했다.
2. 아래 명령은 이 디렉터리의 로컬 Compose DB 전용이다. PowerShell에서 실행한다. 운영 환경에서는 비밀 저장소를 사용한다.

```powershell
Get-Content -Raw -Encoding utf8 ./src/main/resources/db/optional/game-config-cache.sql |
  docker compose exec -T db sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -u root music_tycoon'
if ($LASTEXITCODE) { throw '설치 SQL을 확인하세요.' }
$env:GAME_RULES_MODE = 'local'
docker compose --profile api up -d --build --wait api

# 공유 캐시를 함께 시험할 때만 사용한다. 같은 환경 변수를 재기동 중에도 유지한다.
# Redis 단독 비교에는 아래 모드를 'redis-only'로 설정한다.
$env:GAME_RULES_MODE = 'redis'
$env:GAME_RULES_REDIS_PASSWORD = [guid]::NewGuid().ToString('N') + [guid]::NewGuid().ToString('N')
docker compose --profile cache up -d --wait redis
docker compose --profile api --profile cache up -d --build --wait api
```

컨테이너 이름 `redis`와 포트 6379를 내부망에서만 사용한다. Compose 밖에서는 `GAME_RULES_REDIS_HOST`, `GAME_RULES_REDIS_PORT`, `GAME_RULES_REDIS_PASSWORD`를 지정한다. 이 연결 설정은 격리된 로컬 단일 노드용이다. 캐시 메모리는 128MB이며 디스크 저장을 사용하지 않는다.

### 갱신과 장애 처리

- INSERT, UPDATE, DELETE는 `game_config_revision`의 UUID를 같은 트랜잭션에서 바꾼다. 앱 계정에서 세 트리거를 조회할 수 있어야 한다. 트리거를 우회하는 TRUNCATE·테이블 교체·복원 작업 전에는 캐시를 끈다.
- 요청이 버전을 읽을 때 공유 잠금을 걸어 패치와의 경계를 유지한다. 캐시에 그 버전이 없으면 현재 요청은 원래 DB 경로를 사용한다. 별도 스레드가 커밋된 사본을 읽어 동일 버전만 적재한다. Caffeine을 사용하는 두 모드는 최근 버전 최대 3개를 보관하며 30초 경과 후 다음 접근에서 비동기로 갱신한다.
- `redis-only`에서는 DB 연결과 잠금을 보유한 상태에서 Redis 응답과 역직렬화를 기다린다. Jedis 연결은 동시 DB 연결 10개와 적재 작업 1개에 맞춰 최대 11개다. `redis` 모드는 비동기 작업용으로 최대 2개를 사용한다. 단독 모드에서 누락 또는 오류가 발생하면 요청은 직접 DB를 읽고 백그라운드 적재는 한 번에 하나만 진행한다.
- Redis 키는 `ao:v1:rules:<revision>`이다. 24시간에 최대 10%의 임의 시간을 더해 만료한다. 연결 및 응답 제한은 각각 200ms다. Redis 장애 시 MySQL에서 다시 읽는다. 캐시 장애로 골드 지급을 재시도하지 않는다.
- 인증된 Prometheus 지표에서 `game_rules_local_hit_total`, `game_rules_local_miss_total`, `game_rules_db_load_total`, `game_rules_redis_{hit,miss,write,error}_total`을 확인한다. 전체 조회 SQL 횟수는 별도로 MySQL에서 확인한다.
- 복구 시 `GAME_RULES_MODE`를 `local` 또는 `off`로 바꾸고 API를 다시 기동한다. 운영 데이터와 원장을 지우지 않는다. 격리된 부하 시험은 [회귀 시험 도구](../../tools/load-test/README.md)를 사용한다.

## 로그인 직후 첫 HUD 조회 (TS-053)

- 게스트 세션 재발급 요청은 로그인 전용 작업자 4개가 처리한다. MVC 비동기 응답으로 대기 중인 Tomcat 스레드를 반환한다. DB 트랜잭션을 열기 전 서로 다른 키를 최대 32개까지 묶는다. 작업자는 묶음 생성 후 1ms가 지날 때까지만 추가로 기다린다. 대기열에서 이미 지난 시간은 여기에 포함한다. 같은 키의 중복 방문은 별도 묶음으로 넘기며 단독 요청은 개별 트랜잭션으로 처리한다.
- 로그인 대기열에는 묶음 128개까지 들어간다. 대기열이 가득 차 새 묶음을 받지 못하거나 작업 시작까지 5초 이상 걸리면 쓰기 전에 HTTP 503과 `LOGIN_BUSY`를 반환한다. 실행 중인 SQL의 제한 시간은 별도다. 클라이언트는 자동으로 쓰기를 재전송하지 않는다.
- Prometheus의 `game_login_groups_pending`, `game_login_writers_active`, `game_login_group_wait_seconds`로 대기 묶음 수, 작업 중인 스레드 수, 묶음 생성부터 작업 시작까지의 시간을 관찰한다. 묶음 공통 SQL은 대표 요청 한 건에 기록하며 성공·실패와 응답 크기는 각 응답이 끝날 때 집계한다.
- 계정 행을 잠근 뒤 활성 게스트에 대해 마지막 로그인 시각과 한국 날짜별 이력을 함께 기록한다. 잠겨 있거나 정지·미등록 상태인 계정은 기존 개별 검사 경로를 거친다. 입력 순서와 무관하게 게스트 키의 해시로 결과를 연결하고 커밋이 완료된 뒤 응답한다. 커밋 실패 시 같은 묶음에 포함된 최대 32명의 로그인이 실패할 수 있다. 결과를 알 수 없는 쓰기를 임의로 재시도하지 않는다. 그룹 처리를 끄려면 JVM 설정 `-Dgame.login.group-enabled=false`를 사용한다.
- 정산 등으로 거래가 필요한 HUD 조회는 활성 계정 확인과 기획사 잠금을 한 문장으로 처리한다. 잠금을 얻고 난 시각을 기준으로 일감·훈련·제작 유무를 확인한다. 일감이 진행 중이면 기존 정산 절차를 실행한 뒤 잔액과 알림 등을 다시 조회한다. 활동이 없을 때만 관련 상세 조회를 생략한다.
- MySQL Connector/J의 `useLocalSessionState`를 사용한다. 연결의 격리 수준이나 자동 커밋 상태는 JDBC API로 관리한다. 임의의 세션 변경 SQL을 추가하면 드라이버가 기억하는 상태와 불일치할 수 있다.
- `GAME_RULES_MODE=local`로 시험할 때는 위의 설정 버전 테이블과 트리거가 필요하다. 골드와 사용자별 HUD는 캐시하지 않는다. 부하 시험에서 첫 요청은 `hud_first_ms`, 7번째부터 12번째까지는 `hud_tail_ms`로 확인한다.

### 로그인 응답과 반복 HUD 조회 (TS-053 후속)

- `V20261220_1530__notification_unread.sql`은 기획사별 미확인 알림을 세기 위한 `(agency_id, read_at)` 인덱스를 추가한다. 시간순 목록 인덱스도 유지한다. 스키마 변경 전 해당 인덱스 이름의 중복 여부와 쓰기 부하를 확인한다.
- Connector/J의 서버 준비 문장 캐시는 물리 연결마다 최대 64개의 SQL을 재사용한다. SQL 길이 제한은 8,192자로 뒀다. 응답 본문, 유저별 재화 또는 로그인 토큰은 이 캐시에 저장되지 않는다. 운영 환경에서는 MySQL의 `Prepared_stmt_count`와 전체 DB 연결 수를 함께 본다.
- Spring MVC에서 아직 완료되지 않은 게스트 재접속 응답이 24개 이상이면 `GET /api/v1/hub/hud`의 읽기 작업을 전용 실행기로 넘긴다. 완료된 결과만 웹 스레드로 다시 전달한다. Spring Security와 요청별 설정, SQL 추적 문맥을 유지한다. 대기 중인 로그인 응답과 HUD 대기열 길이가 모두 임계값 미만일 때 동기 조회로 돌아간다. 새 동기 조회가 먼저 기다리던 HUD를 계속 앞지르는 현상을 줄이기 위해서다.
- 비동기 HUD 작업자는 다른 요청과 같은 HikariCP 연결 풀을 공유한다. `GAME_HUD_WORKERS` 또는 JVM 옵션 `-Dgame.hud.workers`로 작업자 수를 조정한다. 대기 중인 작업이 3,072개에 도달하면 직접 조회로 돌아간다. 동시에 마지막 슬롯을 두고 경쟁해 작업을 제출하지 못한 요청에는 503 `HUD_BUSY`를 반환한다. `-Dgame.hud.login-threshold=0`으로 부하 분기를 끌 수 있다.
- Prometheus에서 `game_login_responses_pending`, `game_hud_offloaded_total`, `game_hud_reads_pending`과 `game_hud_worker_wait_seconds`를 관찰한다. 읽기 작업 수와 큐 대기는 로그인 응답의 재배정 지연과 별도로 집계한다.
- 점수 캐시는 기본값이 꺼짐이다. 로컬 Caffeine 모드에서만 선택할 수 있다. 서버 시작 전에 DB 소유자가 트래픽을 중지한 상태에서 `src/main/resources/db/optional/game-config-cache.sql`과 `src/main/resources/db/optional/hud-goal-cache.sql`을 순서대로 적용한다. `GAME_RULES_MODE=local`과 JVM 옵션 `-Dgame.hud.goal-cache=true`를 지정한다. 설치 확인은 전체 트리거 3개와 18개, 각 버전 테이블의 공통 키를 사용한다. TRUNCATE, DDL, 복원 후에는 재설치 후 서버를 시작한다.
- 추천 캐시는 계정당 한 항목을 보관한다. 기획사 ID, 레벨, 멤버 수, 경매 예약 수, 사무실 레벨, 발매 여부, 게임 설정·곡 목록·기획사별 버전을 대조한다. 4인 이상 발매 기획사는 곡 도전 점수·조건을, 점수가 필요 없는 모집·사무실 확장 단계는 다음 곡 존재 여부만 재사용한다. 최대 16,384개, 마지막 사용 후 5분간 보관한다. 작은 팀이 사무실을 더 확장할 수 없고 빈자리도 없으면 기존 계산을 유지한다.
- `game_hud_goal_hit_total`과 `game_hud_goal_miss_total`은 추천 정보 조회만 센다. 곡·장르·장르별 세션은 공통 버전, 멤버·스킬·곡 해금은 해당 기획사 버전을 같은 트랜잭션에서 갱신한다. 전송된 멤버는 양쪽 기획사를 갱신한다. 쓰기 부하와 잠금 경합을 함께 확인한다. 끄려면 JVM 옵션을 false로 바꾸고 모든 인스턴스를 재시작한다. 옵션을 꺼도 트리거는 남으므로 쓰기 비용을 제거하려면 모든 인스턴스에서 끈 뒤 별도 점검 시간에 관련 트리거와 버전 테이블을 제거한다.
- `game.hud.goal-cache=true`일 때 유휴 HUD는 이미 인증한 계정으로 캐시를 먼저 찾는다. 저장한 정보가 있으면 한 번의 비잠금 SELECT로 활성 계정의 소유 기획사와 버전, 잔액·알림·우편·활동을 같은 시점에 확인한다. 요청에 해당 버전의 게임 규칙을 고정할 수 있고 모든 조건이 일치할 때만 DB에서 읽은 값과 추천 정보로 응답을 만든다. 동시에 진행 중인 거래는 커밋된 이후 시작한 조회에서 보인다. 재화·우편·알림·정산·최종 행동은 캐시하지 않는다.
- 계정·버전 불일치, 설정 미스, 진행 중인 일감·훈련·제작 등은 기존 READ COMMITTED 거래에서 계정과 기획사를 재확인하고 필요한 정산과 조회를 수행한다. 기존 거래 안에서도 단일 조회를 생략한다. `-Dgame.hud.snapshot=false`로 단일 조회 경로만 끌 수 있다. `game_hud_snapshot_total`로 해당 경로에서 처리한 건수를 확인한다. 기존 점수 캐시용 스키마 외에 추가 설치는 필요 없다.
- `hud_tail_ms`는 한 사용자당 12회 중 7~12번째 HUD를 합친 시간 분포다. `hud_first_ms`, `login_total_ms`와 함께 비교한다.

## 기획실 첫 아티스트 무료 영입 (안세영)

로그인한 기획사의 첫 후보와 회차별 초기 경험치를 서버에서 관리한다. 모든 요청은 `POST /api/v1/artists/first-recruit/` 아래에 있으며 공용 로그인 토큰을 사용한다.

| 경로 | 요청 본문 | 처리 |
| --- | --- | --- |
| `open` | 없음 | 최초 한 번 후보와 1번 결과를 생성한다. 다시 열면 기존 결과를 반환한다. |
| `reroll` | `{"expectedRollCount":1}` | 현재 저장된 결과 수가 요청과 일치할 때만 새 결과를 추가한다. 기본 3회까지 가능하다. |
| `confirm` | `{"rollNumber":1}` | 선택한 회차의 6개 경험치를 반영하고 소유권을 한 번 부여한다. 같은 회차 재요청은 기존 결과를 반환한다. |

`AVAILABLE`은 선택 가능, `RECRUITED`는 영입 완료, `INELIGIBLE`은 기존 밴드 등 지급 대상이 아닌 기획사다. 응답에는 잠재력 등급과 초기 세션별 경험치·랭크가 들어간다. 성장 한계는 `artist_skill`에만 저장한다. 응답 유실·충돌 시 `open`으로 현재 상태를 다시 읽는다.

## 일반 유료 영입 (안세영)

`V20261213_1830__paid_recruit.sql`이 일반 후보의 목록 번호와 교체 시각, 계약금·정원 설정을 추가한다. [영입 API](../../docs/06-api/api-spec.md#일반-유료-영입)를 참고한다.

- 첫 무료 영입 이후 기획사별 후보 3명을 유지한다. 서버 시각 기준 30분이 지나면 다음 조회 시 무료로 교체한다. 즉시 교체는 재화 50이다. 소속 멤버와 직전 후보는 다음 추첨에서 제외한다.
- 기획사 Lv.1은 C, Lv.2부터는 B도 등장한다. 기획실 정원은 레벨에 따라 3·4·6명이다. 활동 중인 소속 아티스트도 정원에 포함한다.
- 기획사 행을 잠그고 현재 후보, 비용과 조건을 재검사한다. 계약과 즉시 교체는 각각 `RECRUIT_COST`, `RECRUIT_REFRESH` 사유로 공용 지갑에 기록한다. 동일한 트랜잭션에서 계약과 결제를 처리하므로 잔액이 부족하면 둘 다 취소된다.
- 운영 수치는 `game_config`의 `artist.recruit.*`, `facility.office.capacity`에서 읽는다. [경제 설계](../../docs/02-game-design/economy.md)에 따라 6번째 계약금은 C 400·B 600이고 Lv.2부터 새 목록에 B 1명·C 2명을 제시한다. 확정 캐릭터를 우선 배치한 뒤 부족한 인원은 임시 이름과 이니셜로 표시한다.

## 기능 (준수)

| 패키지 | API | 내용 |
| --- | --- | --- |
| `account` | `/api/v1/auth/**`, `/api/v1/agency`, `/api/v1/settings` | 게스트 · Google 로그인, 게스트 → Google 연동, 기획사 만들기, 정지 · 차단, 볼륨 |
| `production` | `/api/v1/productions/**` | 녹음실 보드, 제작 시작 · 완료 · 발매, 평점 · 매출 · 연속 발매 감소, 해금, 진엔딩 |
| `music` | `/api/v1/songs/**` | 진열장, BGM 지정 |
| `summary` | `/api/v1/summary` | 자리 비운 사이 요약 |
| `admin` | `/admin/api/**` | 운영자 로그인, 유저 검색 · 상세, 지급 · 회수, 제재, 통계, 운영자 계정 |
| `ops` | `/admin/api/ops/**` | 실시간 관제, 경보, 게임 분석, 밸런스 패치, 전체 우편, 이상 행위, 점검 · 잠금, 감사 로그. [설계](../../docs/07-tech/ops-console.md) · [API](../../docs/06-api/admin-api.md) |

수치는 모두 `game_config`(가안, `V20261213_1100`)에서 읽는다. 짧은 곡 4곡 제목은 가제다 (D-41).

### 안세영 담당 서버 연동

`artist`, `agency`, `mail`, `notification`에서 9개 인터페이스를 구현한다. 공용 `InterimContracts`는 같은 타입의 빈이 없을 때만 동작한다. `ServerContractsTest`에서 각 인터페이스가 담당 패키지의 빈 하나만 사용하는지 검사한다.

| 영역 | 동작 |
| --- | --- |
| 아티스트 점유·성장 | 소속이 있는 대기 멤버만 배정한다. 영입과 제작에서 같은 랭크 기준을 읽고, 경험치는 한계 랭크의 끝까지 쌓인다. 기본값은 입문 119, 실무 479, 숙련 1,199다. 전문은 계속 누적한다. |
| 기획사 성장·시설·부스 | 기획사 경험치와 레벨을 함께 갱신한다. 녹음실 단계별 부스에서 진행 중인 제작과 부스를 쓰는 일감을 합산한다. 배정할 때 호출자가 기획사 행을 먼저 잠근다. 제작이 끝나면 부스가 비고, 발매 또는 취소 때 아티스트가 복귀한다. |
| 우편 | 같은 출처와 번호의 우편은 한 번만 만든다. 발송 시 잔액은 그대로다. 기본 기한은 30일이며 경매 반환금은 기한이 없다. HUD와 복귀 요약은 같은 서버 시각 기준으로 수령 가능한 우편만 센다. |
| 알림 | HUD는 읽지 않은 알림을 센다. `countSince`는 지정 시각을 초과한 알림 중 경매 예고·개장을 제외한다. 복귀 요약 화면에서는 제작 완료를 제작 기록으로 표시해 알림과 중복되지 않게 한다. |

연동 테스트 세 묶음을 따로 실행하려면 Docker를 켜고 `src/server`에서 다음 명령을 실행한다.

```powershell
.\gradlew.bat test --tests "*ContractsTest"
```

### 일감 배정과 자동 정산 (FR-016)

`V20261213_2110__gig_assignments.sql`이 공통 알바와 세션별 행사·일반 납품·상위 납품을 등록한다. 기본 보수와 시간은 `gig`, 기획사 경험치는 `game_config`의 `gig.agency.exp`에서 읽는다. 배정할 때 보수와 두 경험치 값을 저장한다. [일감 API](../../docs/06-api/api-spec.md)에서 조회·배정 요청과 오류 코드를 확인할 수 있다.

제작과 납품은 기획사 행을 먼저 잠그고 남은 녹음 부스를 확인한다. 제작이 끝나면 부스가 먼저 비고, 제작 멤버는 발매 때 복귀한다. 일감은 종료 시각이 지나면 `GigCompletion`이 조건부 갱신한 건만 정산한다. 보수와 원장, 세션·기획사 경험치, 멤버 복귀, 알림을 한 트랜잭션에서 처리한다. 기본 15초 주기의 작업과 HUD·복귀 요약·훈련·시설·제작·일감 화면이 같은 정산 경로를 사용한다.

Docker 실행 후 `src/server`에서 `.\gradlew.bat test --tests "*GigTest"`로 세션별 자격과 성장 한계, 두 기기 동시 배정, 제작과 부스 선점, 오프라인 및 중복 정산을 확인한다.

### 스토브리그 경매 (FR-012)

- Flyway `V20261213_2210`에서 개장 예고 기록과 설정 12개를 추가한다. `V20261213_2220`은 기존 출품의 최고 경험치 세션으로 주력을 채우고, 이후에는 출품 시점에 주력을 저장한다.
- `AuctionRounds.sync()`가 서버 시각으로 회차를 준비하고 개장·마감을 처리한다. 기본 주기는 3초이며 경매 요청 시에도 실행한다. 복귀 요약은 알림을 읽기 전에 기한이 지난 회차를 정산한다.
- 회차를 먼저 잠그고 기획사를 잠근다. `TOP` 입찰은 정원 한 자리와 이미 차감한 금액을 나타낸다. 본인의 가격 인상은 차액만 차감한다. 상회 시 `BID`와 해당 입찰 번호로 기한 없는 우편을 생성한다. 재화는 수령할 때 `MAIL_CLAIM` 원장에 기록한다.
- `GET /api/v1/auctions`, `POST /api/v1/auctions/bids`, `POST /api/v1/auctions/refunds/{mailId}/claim`은 로그인한 기획사를 기준으로 동작한다. 가격 또는 출품 버전이 바뀌면 새로 조회해 사용자가 다시 확인한다.
- `./gradlew test --tests '*AuctionTest'`로 격리된 MySQL에서 두 계정의 동시 입찰, 정원 경합, 30초 경계와 5회 연장, 반환·정산 재시도, 복귀 직후 결과와 훈련 후 출품 기록을 검사한다.

### 우편함과 보유 아이템 (FR-007 · FR-015)

운영자 지급은 우편을 생성한다. 사용자가 받으면 `MailClaims`가 기획사 → 우편 순으로 잠그고 `claimed_at`, 재화 원장(`MAIL_CLAIM`, `mail`, 우편 번호), `item_inventory`를 함께 반영한다. 경매 화면과 [우편함 API](../../docs/06-api/api-spec.md)는 같은 반환금을 중복 지급하지 않는다. 운영자 회수도 같은 기획사를 먼저 잠그며 보유량이 부족하면 거절한다.

- 일반 우편은 발송 시 `mail.expire.days`(기본 30일)를 적용한다. 경매 반환은 무기한으로 유지한다. HUD, 복귀 요약과 운영자 상세의 미수령 수는 같은 `MailQuery`를 사용한다.
- 기존 테이블을 사용하므로 추가 마이그레이션은 없다. 아이템 등록 시 공백 이름을 거절하며 기존 공백 이름은 코드로 표시한다.
- Docker를 실행하고 `src/server`에서 `.\gradlew.bat test --tests "*MailboxTest" --tests "*AuctionTest"`로 30일 경계, 누적과 회수, 재접속, 일반·경매 경로의 동시 수령, 전체 수령 실패 시 원복을 확인한다.

### 알림함 (FR-018)

- [알림 API](../../docs/06-api/api-spec.md)에서 `GET /api/v1/notifications`로 최신 알림을 읽고 `POST /api/v1/notifications/{notificationId}/read`와 `POST /api/v1/notifications/read-all`로 읽음 처리한다. 조회만으로는 읽음 상태가 바뀌지 않는다.
- HUD와 알림함은 `NotificationInbox.unreadCount`로 경매 공지를 포함한 전체 미읽음 수를 공유한다. 복귀 요약은 마지막 접속 시각을 기준으로 별도 집계한다. 기존 `notification` 테이블을 사용한다.
- 제작 완료 후 스케줄러보다 먼저 발매하면 발매 트랜잭션에서 완료 알림을 남긴다. 이미 처리했거나 취소한 제작은 추가 알림을 만들지 않는다.
- Docker를 실행하고 `.\gradlew.bat test --tests "*NotificationInboxTest" --tests "*ProductionFlowTest" --tests "*ServerContractsTest"`로 알림 조회, 동시 읽음, 계정 분리, 첫 발매와 HUD를 확인한다.

## 준수 담당 공용 기능

| 쓰는 곳 | 클래스 | 하는 일 |
| --- | --- | --- |
| 모든 API | `common.auth.CurrentAgency` | `id()` 로그인한 기획사 번호. 토큰 없으면 401, 기획사가 없거나 정지 계정이면 403 |
| 모든 타이머 | `common.time.GameClock` | `now()` 서버 시각, `today()` 한국 날짜 |
| 밸런스 값 | `common.config.GameConfig` | `get` · `getInt` · `getLong` · `getDecimal`. 앱 요청 하나에서는 한 번만 읽어 재사용한다. 키는 `기능.항목` (예: `auction.extend.seconds`) |
| 재화 | `wallet.WalletService` | `spend` · `earn`. 조건부 차감 + 원장 한 줄. 부족하면 `InsufficientCurrencyException` (409) |
| 부스 | `production.ProductionQuery` | `countBoothUse` 진행 중 제작 수 |
| 오류 응답 | `common.error.ApiException` | 본문 `{"code", "message"}`. 메시지는 화면에 그대로 띄울 수 있는 한국어 |

`agency.currency`는 지갑 밖에서 바꾸지 않는다. 지갑은 호출한 쪽 트랜잭션에 함께 묶인다.

## 세영 담당 연동 계약

[`com.musictycoon`](./src/main/java/com/musictycoon) 아래에 아티스트 점유·성장, 기획사 성장, 시설·부스 조회, 우편·알림용 Java 21 인터페이스가 있다. [공용 메서드 분담](../README.md#4-서로-부르는-메서드)에 따라 제작·발매와 지갑 연동에 사용한다. Spring 빈과 DB 트랜잭션은 서버 뼈대가 연결된 뒤 각 기능에서 구현한다.

## 온라인 방치 수입 정산

온라인 Unity는 로그인, 앱 복귀, 연결 회복, 재화·활동 변경, 활동 종료 시 HUD를 요청한다. 서버는 게스트·Google 로그인에서 정산을 먼저 끝내고 토큰을 반환한다. 세션이 살아 있는 앱 복귀는 `GET /api/v1/hub/hud`로 처리한다. 종료 요청이나 마지막 접속 시각은 정산 근거로 사용하지 않는다. 알림함의 5초 조회와 기존 일감·훈련 완료 작업은 별도로 동작한다.

### 금액과 시간

- Flyway `V20261220_1640__idle_settlement.sql`이 `agency_settlement`와 `settlement_history`를 추가한다. DB 연결의 UTC 설정을 유지한다. 기존 잔액과 원장은 그대로 둔다. 기획사별 마지막 원장이 없는데 잔액이 양수이거나 잔액이 다르면 도입 전에 복구해야 한다.
- `game.idle.enroll`의 기본값은 `true`다. 튜토리얼 완료 또는 건너뛰기와 멤버 보유를 모두 만족한 시점부터 적용한다. 기성 계정은 첫 유효 이벤트에서 가장 먼저 등록된 보유 멤버를 대표로 삼고 시간을 설정한다. 도입 이전 시간은 지급하지 않는다. 기존 계약은 신규 등록을 꺼도 계속 처리한다.
- 온라인 규칙 1은 로컬 `b792207` 창립 직후 C등급 기본 외주를 모델링한다. 첫 체력은 100, 완전 회복 뒤 120이다. 외주 30초당 279골드, 완충 기준 근무 150틱 뒤 휴식 8틱이다. 2,880틱까지 지원 적용 일 고정비 100,000골드, 이후 190,000골드다. 틱마다 수입을 먼저 더하고 잔액 내에서 고정비를 내며 나머지는 정수로 이월한다. 대표 멤버가 훈련·기간제 일감·제작 중이면 외주 수입을 멈춘다. 훈련·일감은 종료 배치가 지연되어도 예정 종료 시각 뒤 외주를 재개한다. 제작은 멤버 점유 해제까지 멈춘다.
- 서버의 완료된 30초 단위만 계산한다. 첫 86,400틱까지 적용하고 초과 틱을 기록한 뒤 기준 시각도 전진시킨다. 예를 들어 95초에 정산하면 3틱을 처리하고 남은 5초가 다음 구간에 포함된다. 화면의 `idle` 필드로 계산한 예상 잔액은 참고용이다. 서버가 인증된 소속, DB 상태, 단가와 잔액을 검사한다.
- 기획사 행을 먼저 잠그고 직전 구간, 원장, 새 잔액, 업무 상태를 함께 커밋한다. `IDLE_WORK`와 `IDLE_BILL`은 기획사와 종료 시각으로 정산 이력을 참조한다. 실패한 소비는 정산을 포함해 롤백한다. 정산 구간은 시작과 끝이 각각 고유하다. 기존 명령은 각 API의 가격·상태·버전 검사를 유지한다. 임의의 소비 명령을 자동 재시도해서는 안 된다.
- 계산 범위는 첫 외주 계약 한 명이다. 온라인의 기존 3종 시설, 유료 훈련, 정액 일감은 고유 규칙을 유지한다. 다른 멤버별 외주, 퍼즐 편집, 직원 승급, 대출, 자동 녹음과 로컬 세이브 이관은 포함하지 않는다. 이 프로필의 고정비와 기존 온라인 상품 가격이 같은 경제에 적용되므로 서비스 출시 전에 밸런스를 검토한다. 규칙 1의 단가를 직접 덮어쓰면 미처리 구간의 보상이 바뀐다. 새 규칙은 발효 시각과 별도 버전으로 분리해야 한다.

검증에는 `IdleSettlementTest`, `StarterContractTest`와 [k6 혼합 플레이 시험](../../tools/load-test/README.md)을 사용한다.
