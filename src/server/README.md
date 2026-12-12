# server

Spring Boot 4 · Java 21 · Gradle · MySQL 8.4 · Flyway

뼈대 🟦 김준수. 패키지 주인은 [../README.md](../README.md) 5장.

- `com.musictycoon.common` · `wallet` · `account` · `music` · `production` · `summary` · `admin` 🟦
- `com.musictycoon.agency` · `artist` · `gig` · `auction` · `mail` · `notification` · `tutorial` 🟩
- 첫 마이그레이션은 `docs/05-data/schema.sql`을 그대로 쓴다

## 세영 담당 연동 계약

[`com.musictycoon`](./src/main/java/com/musictycoon) 아래에 아티스트 점유·성장, 기획사 성장, 시설·부스 조회, 우편·알림용 Java 21 인터페이스가 있다. [공용 메서드 분담](../README.md#4-서로-부르는-메서드)에 따라 제작·발매와 지갑 연동에 사용한다. Spring 빈과 DB 트랜잭션은 서버 뼈대가 연결된 뒤 각 기능에서 구현한다.
