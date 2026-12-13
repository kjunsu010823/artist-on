# server

Spring Boot 4 · Java 21 · Gradle · MySQL 8.4 · Flyway

뼈대 🟦 김준수. 패키지 주인은 [../README.md](../README.md) 5장.

- `com.musictycoon.common` · `wallet` · `account` · `music` · `production` · `summary` · `admin` 🟦
- `com.musictycoon.agency` · `artist` · `gig` · `auction` · `mail` · `notification` · `tutorial` 🟩
- 첫 마이그레이션은 `docs/05-data/schema.sql`을 그대로 쓴다

## 실행

Docker Desktop을 켠 상태에서 `src/server`에서 실행한다.

```powershell
docker compose up -d --wait          # MySQL 8.4, 127.0.0.1:13306
.\gradlew.bat bootRun                 # API, 기본 8080. 다른 포트는 $env:PORT=18080
.\gradlew.bat test                    # MySQL 8.4 컨테이너를 따로 띄워 통합 테스트
```

- 처음 시작할 때 Flyway가 `src/main/resources/db/migration`을 적용한다. 테이블 32개와 장르 2개 · 세션 6개가 생긴다
- `MUSIC_TYCOON_JWT_SECRET`(32바이트 이상)을 비워 두면 시작할 때마다 임의 키를 쓴다. 재시작하면 기존 토큰은 401이 된다
- AWS RDS는 `MUSIC_TYCOON_DB_URL` · `MUSIC_TYCOON_DB_USER` · `MUSIC_TYCOON_DB_PASSWORD`로 연결한다. URL에 `connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true`를 붙인다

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
