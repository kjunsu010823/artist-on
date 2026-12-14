# server

Spring Boot 4 · Java 21 · Gradle · MySQL 8.4 · Flyway

뼈대 🟦 김준수. 패키지 주인은 [../README.md](../README.md) 5장.

- `com.musictycoon.common` · `wallet` · `account` · `music` · `production` · `summary` · `admin` 🟦
- `com.musictycoon.agency` · `artist` · `gig` · `auction` · `mail` · `notification` · `tutorial` 🟩
- 첫 마이그레이션은 `docs/05-data/schema.sql`을 그대로 쓴다

## 실행

Docker Desktop을 켠 상태에서 `src/server`에서 실행한다.

```powershell
# 1) Java 없이: DB + API를 컨테이너로 (Unity · 어드민 웹 작업할 때)
docker compose --profile api up -d --build --wait    # API http://127.0.0.1:8080
docker compose --profile api down                    # 끄기 (DB 데이터는 남는다)

# 2) 서버 코드 작업할 때: DB만 컨테이너, API는 Gradle로
docker compose up -d --wait                          # MySQL 8.4, 127.0.0.1:13306
$env:MUSIC_TYCOON_DEV_FIXTURES = "true"; .\gradlew.bat bootRun
.\gradlew.bat test                                  # MySQL 8.4 컨테이너를 따로 띄워 통합 테스트
```

- 8080이 이미 쓰이고 있으면 `$env:MUSIC_TYCOON_API_PORT = "18080"` (컨테이너) 또는 `$env:PORT = "18080"` (bootRun)
- **Swagger UI** `http://127.0.0.1:8080/swagger-ui.html`. `POST /api/v1/auth/guest`로 받은 `accessToken`을 Authorize에 넣으면 바로 호출해 볼 수 있다
- **개발용 테스트 밴드** (`MUSIC_TYCOON_DEV_FIXTURES=true`일 때만): 로그인한 게스트로 `POST /api/v1/dev/agency?full=true` → 기획사가 없으면 진짜 기획사 만들기로 `개발<유저번호>`를 만들고, 하람 + 세션별 실무 5명을 넣는다. 영입(세영)이 연결되면 지운다. 컨테이너 실행은 기본으로 켜져 있다
- 컨테이너 실행의 첫 운영자는 `admin` / `local-admin-1234` (로컬 전용 기본값)
- 폰에서 붙을 때 `adb reverse tcp:8080 tcp:8080`

- 처음 시작할 때 Flyway가 `src/main/resources/db/migration`을 적용한다. 테이블 32개와 장르 2개 · 세션 6개가 생긴다
- `MUSIC_TYCOON_JWT_SECRET`(32바이트 이상)을 비워 두면 시작할 때마다 임의 키를 쓴다. 재시작하면 기존 토큰은 401이 된다
- AWS RDS는 `MUSIC_TYCOON_DB_URL` · `MUSIC_TYCOON_DB_USER` · `MUSIC_TYCOON_DB_PASSWORD`로 연결한다. URL에 `connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true`를 붙인다
- 첫 운영자: `MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD`(10자 이상)를 주고 한 번 시작하면 `admin`(ADMIN)이 생긴다. 운영자가 한 명이라도 있으면 아무 일도 하지 않는다
- Google 로그인: `MUSIC_TYCOON_GOOGLE_CLIENT_IDS`에 Android · 웹 OAuth 클라이언트 ID를 쉼표로. 비우면 503 `GOOGLE_NOT_CONFIGURED`

## 기능 (준수)

| 패키지 | API | 내용 |
| --- | --- | --- |
| `account` | `/api/v1/auth/**`, `/api/v1/agency`, `/api/v1/settings` | 게스트 · Google 로그인, 게스트 → Google 연동, 기획사 만들기, 정지 · 차단, 볼륨 |
| `production` | `/api/v1/productions/**` | 녹음실 보드, 제작 시작 · 완료 · 발매, 평점 · 매출 · 연속 발매 감소, 해금, 진엔딩 |
| `music` | `/api/v1/songs/**` | 진열장, BGM 지정 |
| `summary` | `/api/v1/summary` | 자리 비운 사이 요약 |
| `admin` | `/admin/api/**` | 운영자 로그인, 유저 검색 · 상세, 지급 · 회수, 제재, 통계, 운영자 계정 |

수치는 모두 `game_config`(가안, `V20261213_1100`)에서 읽는다. 짧은 곡 4곡 제목은 가제다 (D-41).

### 세영 님 인터페이스의 임시 구현

`common/interim/InterimContracts`가 `ArtistLock` · `ArtistGrowth` · `AgencyGrowth` · `FacilityQuery` · `BoothService` · `MailService` · `MailQuery` · `NotificationService` · `NotificationQuery`를 economy.md 가안대로 임시 구현한다. 자동 설정(`@ConditionalOnMissingBean`)이라 세영 님이 같은 인터페이스의 `@Component`를 올리면 그 빈이 쓰이고 임시 구현은 저절로 빠진다. 지울 필요 없다.

## 준수 담당 공용 기능

| 쓰는 곳 | 클래스 | 하는 일 |
| --- | --- | --- |
| 모든 API | `common.auth.CurrentAgency` | `id()` 로그인한 기획사 번호. 토큰 없으면 401, 기획사가 없거나 정지 계정이면 403 |
| 모든 타이머 | `common.time.GameClock` | `now()` 서버 시각, `today()` 한국 날짜 |
| 밸런스 값 | `common.config.GameConfig` | `get` · `getInt` · `getLong` · `getDecimal`. 키는 `기능.항목` (예: `auction.extend.seconds`) |
| 재화 | `wallet.WalletService` | `spend` · `earn`. 조건부 차감 + 원장 한 줄. 부족하면 `InsufficientCurrencyException` (409) |
| 부스 | `production.ProductionQuery` | `countBoothUse` 진행 중 제작 수 |
| 오류 응답 | `common.error.ApiException` | 본문 `{"code", "message"}`. 메시지는 화면에 그대로 띄울 수 있는 한국어 |

`agency.currency`는 지갑 밖에서 바꾸지 않는다. 지갑은 호출한 쪽 트랜잭션에 함께 묶인다.

## 세영 담당 연동 계약

[`com.musictycoon`](./src/main/java/com/musictycoon) 아래에 아티스트 점유·성장, 기획사 성장, 시설·부스 조회, 우편·알림용 Java 21 인터페이스가 있다. [공용 메서드 분담](../README.md#4-서로-부르는-메서드)에 따라 제작·발매와 지갑 연동에 사용한다. Spring 빈과 DB 트랜잭션은 서버 뼈대가 연결된 뒤 각 기능에서 구현한다.
