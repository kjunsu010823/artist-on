# server

Spring Boot 4 · Java 21 · Gradle · MySQL 8.4 · Flyway

## 일일 트렌드와 주간 음원 차트

서버에서 발매가 확정된 `release` 기록을 집계한다. 한국 시간 기준으로 종료된 전일과 이전 주(월요일~일요일)를 처리하며, 최초 가동 시 직전 기간부터 시작한다. 이후 중단된 기간은 5분마다 최대 7개씩 복구한다.

- `GET /api/v1/market/trends?date=2026-12-20`은 장르별 발매 수, 매출, 발매 점유율 및 전일 점유율 차이를 반환한다. 비율은 basis point 단위로 10000이 100%다.
- `GET /api/v1/market/charts?weekStart=2026-12-14&genreId=0`은 전체 또는 개별 장르의 상위 50개 발매 기록을 반환한다. 평점과 매출은 각 차트의 최대값 대비 비율을 계산한 후 각각 50% 반영한다. 동점은 평점, 매출, 발매 ID 순으로 결정한다.
- 날짜를 생략하면 최근 종료된 기간을 조회한다. 아직 집계되지 않은 기간은 `MARKET_NOT_READY` 404를 반환한다. 종료되지 않은 기간은 400이다. 기존 플레이어 인증을 사용한다.
- 운영 환경에서는 기존 worker 프로필에서만 실행한다. `musictycoon.jobs.market-daily-ms`, `musictycoon.jobs.market-weekly-ms`, `musictycoon.jobs.market-reward-ms`로 실행 간격을 설정할 수 있다.
- Scheduler가 Spring Batch 6.1의 JobOperator로 `marketSnapshotJob`과 `weeklyRewardJob`을 시작한다. 같은 기간과 업무 종류는 같은 JobInstance를 사용한다. 실패한 Job은 다음 스케줄러 실행 때 재시작한다. JobRepository 메타데이터는 Flyway가 관리하며 부팅 시 Job 자동 실행은 꺼 두었다.
- `market_snapshot`의 기간 키와 집계 결과는 같은 트랜잭션으로 확정된다. 주간 보상은 전체 TOP 50에서 기획사별 최고 순위 한 건을 사용한다. 지급 계획에 1위 1000원, 2~3위 600원, 4~10위 300원, 11~50위 100원을 확정한다. 운영자는 `market.reward.*` 설정에 초기 보상액을 조절할 수 있다.
- 정산은 지급 계획 Step과 우편 발송 Step으로 나뉜다. 우편을 10건씩 커밋하고 `weekly_chart_reward`의 기획사·주차 키와 우편 출처 키로 재실행 시 중복을 차단한다. 플레이어는 기존 우편함에서 보상을 수령한다.
- 처리 중 SQL 예외는 다음 실행에서 복구한다. 강제 프로세스 종료 시 MySQL 세션 락이 해제되어 새 워커가 중단된 JobExecution과 실행 중 Step을 실패로 정리한 뒤 동일 JobInstance를 재시작한다. 완료된 Step과 지급 기록을 유지한다. 복구 스캔은 `musictycoon.jobs.market-recovery-ms` 간격(기본 5초)으로 수행한다.
- 세션 락을 사용하는 새 워커를 처음 배포할 때는 이전 버전 워커를 정상 종료한 뒤 시작한다. 운영 워커의 DB 풀은 잡 실행용 연결 외에 락 전용 연결 1개를 수용해야 한다(운영 기본값 10). 동일 스키마의 모든 시장 Job이 같은 락을 사용한다.

검증 명령은 `.\gradlew.bat test --tests 'com.musictycoon.market.*'`이다. 부하 테스트는 별도 MySQL Testcontainers 인스턴스에서 `$env:MARKET_BENCHMARK='1'; .\gradlew.bat test --tests 'com.musictycoon.market.MarketLoadTest'`로 실행한다. 1만 건과 10만 건의 고정 데이터에서 준비 시간을 제외하고 집계당 4회 측정한다.

프로세스 강제 종료 및 HTTP 부하 재현은 `tools/market_crash_load.py`를 사용한다. 스크립트는 별도의 MySQL 컨테이너와 API·워커 프로세스를 시작하며, 운영 DB와 접속 정보를 사용하지 않는다. `--jar`, `--label before|after`, `--out` 옵션을 전달한다.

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
| `production` | `/api/v1/productions/**` | 녹음실 보드, 제작 시작 · 완료 · 발매, 평점 · 매출, 해금, 진엔딩 |
| `market` | `/api/v1/market/**` | [주간 트렌드, 감상·소장, 팬 랭킹과 우편 정산](docs/weekly-market.md) |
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
