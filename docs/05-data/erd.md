| 항목 | 내용 |
| --- | --- |
| 문서 ID | DATA-ERD |
| 작성자 | A / B |
| 상태 | 초안 |
| 최종 수정일 | 2026-11-30 |

# ERD 상세

상태: ✅ 확정(요구사항·화면정의서의 확정 결정에서 나온 구조) / 🟡 제안(설계 가정, 검토 필요) / ⬜ TBD / ⏸ 보류

이 문서는 [기능 요구사항](../01-requirements/functional.md)과 [화면정의서](../03-screens/screen-list.md)의 확정 결정을 데이터 구조로 옮긴 초안이다. 테이블 이름과 컬럼 타입은 관계형 DB 기준으로 적었고, DB 제품은 [아키텍처 문서](../07-tech/architecture.md)에서 정한다(⬜ TBD).

## 1. 설계 원칙

| 원칙 | 내용 | 상태 |
| --- | --- | --- |
| 서버가 기준 | 재화, 숙련도, 경매, 발매 결과는 모두 서버가 계산하고 저장한다. 클라이언트는 표시만 한다 | ✅ |
| 시간은 서버 시각 | 제작·훈련 종료 시각, 경매 개장·마감 시각은 모두 서버 시각(한국 시간)으로 저장한다. 앱을 꺼도 시간이 흐른다 | ✅ |
| 재화 변동은 모두 기록 | 재화가 바뀌는 모든 처리는 재화 변동 이력(ENT-23)에 한 줄을 남긴다 (NFR-002, NFR-006) | ✅ |
| 중복 처리 방지 | 우편 수령, 경매 정산, 해금처럼 한 번만 일어나야 하는 처리는 유니크 제약으로 DB에서 막는다 | ✅ |
| 숨은 값 | 아티스트의 성장 한계(cap)는 저장하지만 클라이언트 응답에는 넣지 않는다. 공개하는 것은 잠재력 등급(`artist.potential_grade`)뿐이다 | ✅ |
| 마스터 데이터 분리 | 장르, 세션, 해금 곡, 시설 수치처럼 운영자가 정하는 값은 마스터 테이블로 분리해 장르 추가 시 데이터만 늘린다 (NFR-005) | ✅ |

## 2. 전체 관계도

```mermaid
erDiagram
    USER_ACCOUNT ||--|| AGENCY : "소유"
    AGENCY ||--o{ FACILITY : "보유"
    AGENCY ||--o{ ARTIST : "보유"
    AGENCY ||--o{ RECRUIT_CANDIDATE : "영입 후보"
    ARTIST ||--o{ ARTIST_SKILL : "세션별 숙련도"
    SESSION ||--o{ ARTIST_SKILL : ""
    ARTIST ||--o{ TRAINING : "훈련"
    GENRE ||--o{ GENRE_SESSION : "4세션"
    SESSION ||--o{ GENRE_SESSION : ""
    GENRE ||--o{ SONG : "해금 곡"
    SONG ||--o{ SONG_STEM : "세션별 스템"
    AGENCY ||--o{ PRODUCTION : "제작"
    PRODUCTION ||--o{ PRODUCTION_SLOT : "슬롯"
    ARTIST ||--o{ PRODUCTION_SLOT : "참여"
    PRODUCTION ||--o| RELEASE : "발매"
    RELEASE ||--o| UNLOCKED_SONG : "해금 발생"
    AGENCY ||--o{ UNLOCKED_SONG : "해금"
    SONG ||--o{ UNLOCKED_SONG : ""
    AUCTION_ROUND ||--o{ AUCTION_LOT : "출품"
    ARTIST ||--o| AUCTION_LOT : "출품 대상"
    AUCTION_LOT ||--o{ BID : "입찰"
    AGENCY ||--o{ BID : "입찰자"
    AGENCY ||--o{ MAIL : "우편"
    AGENCY ||--o{ CURRENCY_LEDGER : "재화 이력"
    AGENCY ||--o{ ITEM_INVENTORY : "아이템"
    ITEM ||--o{ ITEM_INVENTORY : ""
    AGENCY ||--o{ NOTIFICATION : "알림"
    RELEASE ||--o{ CHART_ENTRY : "차트 집계"
    ADMIN_USER ||--o{ ADMIN_AUDIT_LOG : "운영 이력"
    USER_ACCOUNT ||--o{ LOGIN_HISTORY : "로그인 기록"
```

## 3. 엔티티 목록

| ID | 테이블 | 설명 | 관련 FR | 상태 |
| --- | --- | --- | --- | --- |
| ENT-01 | user_account | 로그인 계정 (Google, 게스트) | FR-001 | ✅ |
| ENT-02 | agency | 기획사 (플레이어 1명당 1개). 재화, 레벨, BGM, 진행 상태 | FR-002, FR-007 | ✅ |
| ENT-03 | facility | 기획사 시설 3종의 레벨 | FR-002 | ✅ |
| ENT-04 | artist | 아티스트 개체. 일반 영입·경매 출신 모두 | FR-003, FR-012 | ✅ |
| ENT-05 | artist_skill | 아티스트의 세션별 숙련도와 숨은 성장 한계 | FR-004 | ✅ |
| ENT-06 | recruit_candidate | 기획사별 일반 영입 후보 목록 | FR-003 | ✅ |
| ENT-07 | session | 세션 마스터 (보컬, 피아노, 스트링, 드럼, 신스패드, 베이스) | FR-005 | ✅ |
| ENT-08 | genre | 장르 마스터 (발라드, R&B, 커밍순) | FR-005 | ✅ |
| ENT-09 | genre_session | 장르별 4세션 구성 | FR-005 | ✅ |
| ENT-10 | song | 장르별 해금 곡 마스터와 해금 기준 | FR-009 | ✅ |
| ENT-11 | song_stem | 해금 곡의 세션별 오디오 스템 | FR-008 | ✅ |
| ENT-12 | production | 제작 진행 (실시간 로딩바) | FR-006 | ✅ |
| ENT-13 | production_slot | 제작에 투입된 세션별 아티스트 | FR-005, FR-006 | ✅ |
| ENT-14 | release | 발매 기록. 평점, 매출, 해금 판정 결과. 차트·트렌드 집계 원천 | FR-006, FR-011, FR-013 | ✅ |
| ENT-15 | unlocked_song | 기획사가 해금한 곡 | FR-009, FR-010 | ✅ |
| ENT-16 | training | 연습실 훈련 진행 | FR-004 | ✅ |
| ENT-17 | auction_round | 경매 회차 (하루 4회, 10분) | FR-012 | ✅ |
| ENT-18 | auction_lot | 회차별 출품 아티스트 (회차당 3명) | FR-012 | ✅ |
| ENT-19 | bid | 입찰. 최고 입찰 상태가 곧 묶인 재화 | FR-012 | ✅ |
| ENT-20 | mail | 우편함 (경매 반환, 운영자 지급, 보상) | FR-007, FR-012, FR-015 | ✅ |
| ENT-21 | item | 아이템 마스터 | FR-007 | ⬜ 종류 TBD |
| ENT-22 | item_inventory | 기획사별 아이템 보유량 | FR-007 | ⬜ |
| ENT-23 | currency_ledger | 재화 변동 이력 | FR-007, NFR-002, NFR-006 | ✅ |
| ENT-24 | notification | 알림함 | 공통 | ✅ |
| ENT-25 | chart_entry | 주간 차트 집계 결과 | FR-013 | ✅ |
| ENT-26 | trend_daily | 일별 장르 발매량과 트렌드 | FR-011 | ⏸ 보류 |
| ENT-27 | admin_user | 운영자 계정 | FR-015 | ✅ |
| ENT-28 | admin_audit_log | 운영자 지급·회수 이력 | FR-015 | ✅ |
| ENT-29 | game_config | 밸런스 수치 (하루 길이, 비용, 기준값 등) | 공통 | 🟡 |
| ENT-30 | login_history | 날짜별 로그인 기록. 어드민 DAU 통계용 | FR-015 | ✅ |

## 4. 엔티티 상세

타입 표기: `BIGINT`, `INT`, `VARCHAR(n)`, `BOOLEAN`, `TIMESTAMP`. 상태값은 `VARCHAR`에 아래 적은 코드만 넣는다. 모든 테이블에 `created_at`이 있고 표에서는 생략한다.

### ENT-01 user_account

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| provider | VARCHAR(20) | NOT NULL | `GOOGLE`, `GUEST` |
| provider_uid | VARCHAR(255) | NOT NULL | Google 계정 식별자 또는 게스트 기기 토큰 |
| status | VARCHAR(20) | NOT NULL | `ACTIVE`, `SUSPENDED` |
| last_login_at | TIMESTAMP | | |
| linked_at | TIMESTAMP | | 게스트가 Google 계정과 연동한 시각 |

- `UNIQUE (provider, provider_uid)`
- 앱을 열어 세션을 시작할 때 서버는 **갱신 전** `last_login_at`을 "마지막 접속"으로 읽어 돌아온 사이 요약(SCR-027)에 쓰고, 그다음 현재 시각으로 갱신한다. 새 컬럼은 필요 없다.
- 게스트도 경매를 포함한 모든 기능을 쓸 수 있다(2026-11-30). 권한은 `provider`로 나누지 않는다.
- 게스트를 Google 계정과 연동하면 같은 행의 `provider`와 `provider_uid`를 바꾼다. 기획사 데이터는 그대로 유지된다.

### ENT-02 agency

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| user_id | BIGINT | FK, UNIQUE | 계정당 기획사 1개 |
| name | VARCHAR(30) | NOT NULL, UNIQUE | 기획사 이름 (2~12자). 중복 불가, 금칙어는 서버에서 검사 |
| level | INT | NOT NULL | 기획사 레벨 |
| exp | INT | NOT NULL | 기획사 경험치 |
| currency | BIGINT | NOT NULL, CHECK ≥ 0 | **사용 가능 재화**. 경매에 묶인 재화는 포함하지 않는다 |
| current_bgm_song_id | BIGINT | FK → song, NULL | 현재 BGM. NULL이면 기본 테마 |
| game_started_at | TIMESTAMP | NOT NULL | 게임 날짜 계산 기준. 게임 날짜 = (현재 서버 시각 − 이 값) ÷ 하루 길이 |
| tutorial_done_at | TIMESTAMP | | 튜토리얼 완료 시각 |
| true_ending_at | TIMESTAMP | | 진엔딩 달성 시각 |
| best_chart_rank | INT | NULL | 내 발매곡의 역대 최고 순위 (전체 차트). 진엔딩 화면의 "최고 순위"에 사용 |
| version | INT | NOT NULL | 낙관적 잠금용. 재화를 바꿀 때마다 1 증가 |

- 경매에 묶인 재화(HUD 자물쇠 표시)는 저장하지 않고 `bid.status = 'TOP'`인 입찰 금액의 합으로 계산한다.
- 사운드·BGM 볼륨 설정은 기기에만 저장한다(🟡).

### ENT-03 facility

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| type | VARCHAR(20) | NOT NULL | `OFFICE`(보유 한도), `STUDIO`(제작 시간), `PRACTICE`(훈련 효율·훈련 슬롯) |
| level | INT | NOT NULL | |

- `UNIQUE (agency_id, type)`. 기획사 생성 시 3행을 함께 만든다.
- 레벨별 효과와 비용은 `game_config`에서 읽는다.

### ENT-04 artist

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| owner_agency_id | BIGINT | FK, NULL | 소유 기획사. 영입 후보나 경매 출품 중이면 NULL |
| name | VARCHAR(30) | NOT NULL | |
| illustration_key | VARCHAR(100) | | 카드 일러스트 에셋 키 |
| origin | VARCHAR(20) | NOT NULL | `RECRUIT`(일반 영입), `AUCTION`(스토브리그) |
| potential_grade | CHAR(1) | NOT NULL, CHECK IN ('S','A','B','C') | 잠재력 등급 (**공개**). 생성할 때 세션별 `cap` 중 최고값으로 정한다 |
| status | VARCHAR(20) | NOT NULL | `IDLE`, `TRAINING`, `PRODUCING` |
| acquired_at | TIMESTAMP | | 기획사에 들어온 시각 |

- 아티스트는 마스터가 아니라 **개체**다. 같은 이름이라도 숙련도와 한계가 다를 수 있다.
- `status`는 훈련·제작 투입을 막는 데 쓴다. 투입할 때 `UPDATE ... SET status = 'PRODUCING' WHERE id = ? AND status = 'IDLE'`처럼 조건부로 바꿔서, 영향받은 행이 0이면 거절한다.

### ENT-05 artist_skill

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| artist_id | BIGINT | PK, FK | |
| session_id | BIGINT | PK, FK | 6개 세션 전부에 대해 행이 있다 |
| proficiency | INT | NOT NULL, CHECK 0~100 | 현재 숙련도 (공개) |
| cap | INT | NOT NULL, CHECK proficiency ≤ cap | 성장 한계 (**비공개**) |

- 아티스트 1명당 6행이다. 여러 세션이 고르게 높은 아티스트와 한 세션에 특화된 아티스트를 모두 표현할 수 있다.
- 경매 아티스트는 생성할 때 `cap`을 일반 영입보다 높게 뽑는다. 분포는 `game_config`에서 정한다(⬜).
- API는 `cap`을 응답에 넣지 않는다. 연습실은 `proficiency = cap`일 때만 "성장 멈춤"을 표시한다.
- `artist.potential_grade`는 아티스트를 만들 때 `cap`으로 한 번 계산해 저장한다. 응답에서 등급만 보내므로 한계 수치가 새지 않는다. 등급 구간은 `game_config`에서 정한다(⬜).

### ENT-06 recruit_candidate

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | 후보를 받은 기획사 |
| artist_id | BIGINT | FK, UNIQUE | 후보 아티스트 (소유자 NULL 상태) |
| cost | BIGINT | NOT NULL | 영입 비용 |
| required_level | INT | NOT NULL | 필요 기획사 레벨. 미충족이면 카드 잠금 |
| status | VARCHAR(20) | NOT NULL | `OPEN`, `RECRUITED`, `EXPIRED` |
| expires_at | TIMESTAMP | | 후보 갱신 주기 (⬜ TBD) |

### ENT-07 session (마스터)

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| code | VARCHAR(20) | UNIQUE | `VOCAL`, `PIANO`, `STRINGS`, `DRUM`, `SYNTH_PAD`, `BASS` |
| name | VARCHAR(20) | NOT NULL | 화면 표시 이름 |
| icon_key | VARCHAR(30) | NOT NULL | 아이콘 에셋 키 (`mic`, `piano` 등, 화면 설계의 아이콘 목록과 같음) |

### ENT-08 genre (마스터)

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| code | VARCHAR(20) | UNIQUE | `BALLAD`, `RNB`, 이후 추가 |
| name | VARCHAR(20) | NOT NULL | |
| released | BOOLEAN | NOT NULL | false면 "커밍순"으로 잠금 표시 |
| sort_order | INT | NOT NULL | |

- 진엔딩 조건 "출시된 모든 장르"는 `released = true`인 장르를 기준으로 판정한다.

### ENT-09 genre_session (마스터)

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| genre_id | BIGINT | PK, FK | |
| session_id | BIGINT | PK, FK | |
| slot_order | INT | NOT NULL, 1~4 | 슬롯 보드 표시 순서 |

| 장르 | 세션 (slot_order 순) |
| --- | --- |
| 발라드 | 보컬 / 피아노 / 스트링 / 드럼 |
| R&B | 보컬 / 신스패드 / 베이스 / 드럼 |

### ENT-10 song (마스터)

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| genre_id | BIGINT | FK | |
| tier | INT | NOT NULL | 이번 범위는 장르당 1곡(tier 1). 상위 곡은 tier를 늘려 추가 |
| title | VARCHAR(100) | NOT NULL | |
| required_score | INT | NOT NULL | 해금 기준 평점 (⬜ 값 TBD) |
| required_revenue | BIGINT | NOT NULL | 해금 기준 매출, 발매 1건 기준 (⬜ 값 TBD) |
| full_mix_key | VARCHAR(100) | NOT NULL | 완성 음원 (전체 세션 믹스) |
| reward_video_key | VARCHAR(100) | NOT NULL | 해금 보상 씬 영상 |

- `UNIQUE (genre_id, tier)`
- 제작 시 해금 대상 곡은 "해당 장르에서 아직 해금하지 않은 가장 낮은 tier"로 정한다(🟡). 모두 해금했으면 최고 tier 곡을 다시 쓴다.

### ENT-11 song_stem (마스터)

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| song_id | BIGINT | PK, FK | |
| session_id | BIGINT | PK, FK | 해당 장르의 4세션만 |
| audio_key | VARCHAR(100) | NOT NULL | 세션별 OGG 스템 |

- 슬롯 보드는 이 4개를 동시에 반복 재생하고, 빈 슬롯의 스템만 음소거한다.

### ENT-12 production

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| genre_id | BIGINT | FK | |
| target_song_id | BIGINT | FK → song | 제작 중 BGM으로 깔리는 해금 대상 곡 |
| status | VARCHAR(20) | NOT NULL | `IN_PROGRESS` → `DONE` → `RELEASED` |
| cost | BIGINT | NOT NULL | 제작 비용 (시작 시 차감) |
| started_at | TIMESTAMP | NOT NULL | |
| ends_at | TIMESTAMP | NOT NULL | 녹음실 레벨을 반영한 종료 시각 |

- **동시 제작 1건:** `status IN ('IN_PROGRESS', 'DONE')`인 행은 기획사당 1개만 허용한다 (부분 유니크 인덱스, 6장 참고).
- `DONE`은 서버가 따로 바꾸지 않고, 조회 시 `ends_at ≤ 현재 시각`이면 완료로 본다(🟡). 발매 API가 호출될 때 `RELEASED`로 바꾼다.

### ENT-13 production_slot

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| production_id | BIGINT | PK, FK | |
| session_id | BIGINT | PK, FK | 해당 장르의 세션만 허용 |
| artist_id | BIGINT | FK | |
| proficiency_snapshot | INT | NOT NULL | 투입 시점의 해당 세션 숙련도. 평점 계산에 사용 |

- **1발매 1세션:** `UNIQUE (production_id, artist_id)`로 같은 아티스트가 두 슬롯에 들어가는 것을 막는다.
- 빈 슬롯은 행이 없는 것으로 표현한다. 채운 세션 수 = 행 개수.

### ENT-14 release

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| production_id | BIGINT | FK, UNIQUE | 제작 1건당 발매 1건 |
| agency_id | BIGINT | FK | |
| genre_id | BIGINT | FK | 차트 장르 탭, 트렌드 집계에 사용 |
| title | VARCHAR(100) | NOT NULL | 발매 곡명. 기본값은 자동 생성(예: "R&B 싱글 #12"), 발매할 때 바꿀 수 있음 (🟡 결정 대기) |
| cover_key | VARCHAR(100) | NOT NULL | 앨범 커버 에셋 키 (장르별 커버 프리셋 중 하나) |
| filled_sessions | INT | NOT NULL, 0~4 | |
| score | INT | NOT NULL | 전문가 평점 = 투입 아티스트의 해당 세션 숙련도 기반 |
| revenue | BIGINT | NOT NULL | 매출 = 평점 × 기획사 레벨·시설 보정. 이 발매 1건의 값 |
| trend_bonus_rate | INT | NULL | 트렌드 보너스 (⏸ 보류 중에는 NULL) |
| unlock_passed | BOOLEAN | NOT NULL | 4세션 충족 + 평점 기준 + 매출 기준을 모두 통과했는지 |
| released_at | TIMESTAMP | NOT NULL | 차트 주간 집계 기준 |

- 해금 판정에 쓴 기준값은 `song`에서 읽고, 판정 결과만 저장한다.
- 이 테이블이 "유저 발매 로그"다. 차트와 (보류 중인) 트렌드 집계가 모두 여기서 출발한다.

### ENT-15 unlocked_song

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| agency_id | BIGINT | PK, FK | |
| song_id | BIGINT | PK, FK | |
| release_id | BIGINT | FK, UNIQUE | 해금을 일으킨 발매 |
| unlocked_at | TIMESTAMP | NOT NULL | |

- **보상 씬 최초 1회:** PK가 (기획사, 곡)이라 같은 곡은 두 번 해금되지 않는다. INSERT가 중복으로 실패하면 결과 카드에 "해금 완료" 배지만 보여준다.
- 진엔딩 판정: 출시 장르마다 해금한 곡이 1곡 이상이면 `agency.true_ending_at`을 채운다.

### ENT-16 training

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| artist_id | BIGINT | FK | |
| session_id | BIGINT | FK | 훈련할 세션 |
| before_value | INT | NOT NULL | |
| after_value | INT | NOT NULL | `min(before + 상승량, cap)` |
| cost | BIGINT | NOT NULL | |
| started_at | TIMESTAMP | NOT NULL | |
| ends_at | TIMESTAMP | NOT NULL | |
| status | VARCHAR(20) | NOT NULL | `IN_PROGRESS`, `COMPLETED` |

- 아티스트당 진행 중 훈련은 1건(부분 유니크). 기획사 동시 훈련 수는 연습실 레벨의 슬롯 수를 넘지 않게 서버에서 검사한다.
- 완료 처리 시 `artist_skill.proficiency = after_value`로 바꾸고 알림을 만든다.

### ENT-17 auction_round

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| opens_at | TIMESTAMP | UNIQUE | 09:00 / 14:00 / 19:00 / 00:00 (한국 시간) |
| closes_at | TIMESTAMP | NOT NULL | `opens_at + 10분`. 연장 없음 |
| status | VARCHAR(20) | NOT NULL | `SCHEDULED` → `OPEN` → `SETTLING` → `CLOSED` |

- 회차와 출품 아티스트는 배치가 미리 만든다. 닫힘 화면의 "다음 회차 미리 보기"는 `SCHEDULED` 회차의 출품 목록이다.

### ENT-18 auction_lot

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| round_id | BIGINT | FK | |
| artist_id | BIGINT | FK, UNIQUE | 출품 아티스트 (`origin = AUCTION`, 소유자 NULL) |
| start_price | BIGINT | NOT NULL | 스탯 기반 시작가 (공식 ⬜) |
| current_price | BIGINT | NOT NULL | 현재 최고가. 입찰이 없으면 시작가 |
| top_bid_id | BIGINT | FK → bid, NULL | 현재 최고 입찰 |
| winner_agency_id | BIGINT | FK, NULL | 낙찰 기획사 |
| status | VARCHAR(20) | NOT NULL | `OPEN`, `SOLD`, `UNSOLD` |
| version | INT | NOT NULL | 동시 입찰 충돌 감지 |

- 회차당 3행 (출품 수 3명, ✅ 확정).
- `UNIQUE (round_id, winner_agency_id)`: 회차당 1인 1명 낙찰을 DB에서도 보장한다 (NULL은 중복 허용).

### ENT-19 bid

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| lot_id | BIGINT | FK | |
| round_id | BIGINT | FK | 규칙 검사용으로 회차를 함께 저장 |
| agency_id | BIGINT | FK | |
| amount | BIGINT | NOT NULL | 입찰가 = 묶인 재화 |
| status | VARCHAR(20) | NOT NULL | `TOP`(최고가·재화 묶임), `OUTBID`(상회됨·우편 반환), `WON`(낙찰·재화 소진) |
| outbid_at | TIMESTAMP | | |

- **최고 입찰은 한 번에 1명 (A안):** `status = 'TOP'`인 입찰은 회차·기획사당 1개만 허용한다 (부분 유니크 인덱스). 이 때문에 마감 시 한 기획사가 두 명을 낙찰받는 일이 구조적으로 생기지 않는다.
- 로트당 `TOP`은 항상 1개 이하다. 새 최고 입찰이 들어오면 기존 `TOP`을 `OUTBID`로 바꾸는 작업을 같은 트랜잭션에서 한다.

### ENT-20 mail

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| type | VARCHAR(30) | NOT NULL | `AUCTION_REFUND`, `ADMIN_GRANT`, `REWARD` |
| title | VARCHAR(100) | NOT NULL | 예: "남도윤 경매 상회 입찰로 반환된 재화" |
| currency_amount | BIGINT | NOT NULL | |
| item_id | BIGINT | FK, NULL | 아이템 지급 시 |
| item_qty | INT | NULL | |
| source_type | VARCHAR(30) | NOT NULL | `BID`, `ADMIN_AUDIT`, ... |
| source_id | BIGINT | NOT NULL | 원인 행 id |
| expires_at | TIMESTAMP | NULL | 경매 반환은 NULL(기한 없음), 그 외 30일 |
| claimed_at | TIMESTAMP | NULL | 받은 시각 |

- `UNIQUE (source_type, source_id)`: 같은 입찰에 대해 반환 우편이 두 번 만들어지지 않는다.
- 수령은 `UPDATE mail SET claimed_at = now() WHERE id = ? AND claimed_at IS NULL`로 처리하고, 영향받은 행이 1일 때만 재화를 더한다. 중복 수령 방지 (NFR-002).

### ENT-21 item, ENT-22 item_inventory

| 테이블 | 컬럼 | 설명 |
| --- | --- | --- |
| item | id, code, name, type | 아이템 마스터. 종류는 ⬜ TBD |
| item_inventory | agency_id (PK), item_id (PK), quantity (CHECK ≥ 0) | 보유량 |

- 이번 범위에서 아이템은 어드민 지급·회수 대상으로만 쓴다 (FR-007).

### ENT-23 currency_ledger

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| delta | BIGINT | NOT NULL | 증감량 (음수 가능) |
| balance_after | BIGINT | NOT NULL | 처리 후 사용 가능 재화 |
| reason | VARCHAR(30) | NOT NULL | 아래 표 |
| ref_type | VARCHAR(30) | | 원인 테이블 |
| ref_id | BIGINT | | 원인 행 id |

| reason | 발생 시점 |
| --- | --- |
| `RELEASE_REVENUE` | 발매 결과 반영 |
| `PRODUCTION_COST` | 제작 시작 |
| `TRAINING_COST` | 훈련 시작 |
| `FACILITY_UPGRADE` | 시설 업그레이드 |
| `RECRUIT` | 일반 영입 |
| `BID_HOLD` | 입찰 (재화 묶음) |
| `MAIL_CLAIM` | 우편 수령 (경매 반환, 운영자 지급 포함) |
| `ADMIN_REVOKE` | 운영자 회수 (즉시 차감) |

- 낙찰 시에는 이미 `BID_HOLD`로 빠진 재화가 소진되는 것이므로 추가 기록이 없다.

### ENT-24 notification

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| type | VARCHAR(30) | NOT NULL | `AUCTION_OPENING_SOON`, `AUCTION_OPEN`, `AUCTION_OUTBID`, `AUCTION_WON`, `AUCTION_LOST`, `PRODUCTION_DONE`, `TRAINING_DONE`, `TREND_CHANGED`(⏸) |
| message | VARCHAR(200) | NOT NULL | |
| link_target | VARCHAR(50) | | 이동할 화면 (예: `SCR-018`) |
| read_at | TIMESTAMP | | |

- 돌아온 사이 요약(SCR-027)은 `created_at > 마지막 접속`인 알림과, 아직 받지 않은 우편(`mail.claimed_at IS NULL`) 수를 묶어 보여 준다. 우편은 알림 행이 없을 수 있어(어드민 지급) 우편 테이블에서 따로 센다. 개장 예고·개장 알림(`AUCTION_OPENING_SOON`, `AUCTION_OPEN`)은 지난 일이므로 요약에서 뺀다.
- 앱 밖 푸시는 시연 이후로 미뤘으므로(2026-11-30) 푸시 토큰 테이블은 두지 않는다.
- 경매 개장 예고·개장 알림은 회차 기준으로 한 번만 만들고, 기획사별로 행을 만들지 않는 방식도 가능하다(🟡). 3주 범위에서는 단순하게 기획사별 행으로 시작한다.

### ENT-25 chart_entry

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| week_start | TIMESTAMP | PK | 주간 집계 시작 (월요일 00:00, 🟡) |
| genre_id | BIGINT | PK | 전체 차트는 0 같은 예약값으로 표현 (🟡) |
| rank | INT | PK | |
| release_id | BIGINT | FK | |
| popularity | INT | NOT NULL | 평점 50% + 매출 50% (각각 정규화) |

- 배치가 주기적으로 `release`를 집계해 상위 50위까지 저장한다. 내 최고 순위는 내 발매만 따로 계산해 반환한다.
- 주간 집계 때 모든 기획사의 이번 주 최고 순위도 함께 계산해, 기존 `agency.best_chart_rank`보다 높으면 갱신한다. 상위 50위 밖이어도 기록된다.

### ENT-26 trend_daily (⏸ 보류)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| date (PK), genre_id (PK) | DATE, BIGINT | 집계일, 장르 |
| release_count | INT | 그날 유효 발매 수 |
| is_next_trend | BOOLEAN | 최저 발매 장르 여부 |

- 테이블만 정의해 두고 이번 범위에서는 만들지 않는다. `release`에 필요한 원천 데이터가 이미 있으므로 보류가 풀리면 배치만 추가하면 된다.

### ENT-27 admin_user, ENT-28 admin_audit_log

| 테이블 | 컬럼 | 설명 |
| --- | --- | --- |
| admin_user | id, login_id (UNIQUE), password_hash, role, last_login_at | 게임 계정과 분리된 운영자 계정 (NFR-003) |
| admin_audit_log | id, admin_id, target_agency_id, action(`GRANT`, `REVOKE`), currency_delta, item_id, item_qty, reason(필수), before_value, after_value | 지급·회수 이력. 지급은 이 행을 원인으로 우편을 만든다 |

### ENT-29 game_config (🟡)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| key | VARCHAR(50) PK | 예: `GAME_DAY_MINUTES`(5), `AUCTION_DURATION_MINUTES`(10), `MAIL_EXPIRE_DAYS`(30), 시설 레벨별 비용·효과 |
| value | VARCHAR(500) | 숫자 또는 JSON |

- 밸런스 수치를 코드에 넣지 않고 여기서 읽는다. 실제 값은 [밸런스 문서](../02-game-design/economy.md)에서 정한다.

### ENT-30 login_history

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| user_id | BIGINT | FK | |
| login_date | DATE | NOT NULL | 서버 기준(한국 시간) 날짜 |
| first_login_at | TIMESTAMP | NOT NULL | 그날 첫 로그인 시각 |

- `UNIQUE (user_id, login_date)`: 하루에 한 행만 남긴다. 그날 첫 로그인 때 INSERT하고, 이미 있으면 무시한다.
- 일일 활성 유저(DAU) = 해당 날짜의 행 수. 신규 가입 수는 `user_account.created_at`으로 센다.

## 5. 핵심 처리별 데이터 변화

### 5.1 제작 → 발매 → 해금

1. **제작 시작:** `agency.currency` 차감(조건부 UPDATE) → `production` INSERT (동시 제작 1건 인덱스가 중복을 막음) → `production_slot` INSERT → 투입 아티스트 `status = 'PRODUCING'` → `currency_ledger(PRODUCTION_COST)`.
2. **발매하기:** `ends_at ≤ 현재 시각` 확인 → 평점·매출 계산 → `release` INSERT → `agency.currency` 증가 + `currency_ledger(RELEASE_REVENUE)` → `production.status = 'RELEASED'` → 아티스트 `status = 'IDLE'`.
3. **해금 판정:** 4세션 충족, 평점 ≥ 기준, 매출 ≥ 기준이면 `unlocked_song` INSERT 시도. 성공하면 보상 씬을 재생하고, 중복으로 실패하면 "해금 완료" 배지만 표시한다.
4. **진엔딩:** 출시 장르를 모두 해금했고 `true_ending_at`이 비어 있으면 채운다.

### 5.2 경매 입찰 (A안)

한 트랜잭션에서 처리한다.

1. 회차가 `OPEN`이고 `현재 시각 < closes_at`인지 확인한다.
2. 대상 `auction_lot`을 잠그고 읽는다 (`SELECT ... FOR UPDATE`, 또는 `version`으로 낙관적 잠금).
3. 입찰가 > `current_price`인지 확인한다. 아니면 "현재가가 변경되었습니다"로 거절한다.
4. 내 기획사의 같은 회차 `TOP` 입찰이 다른 로트에 있으면 거절한다. 같은 로트에서 금액을 올리는 경우는 기존 입찰을 `OUTBID`로 바꾸고 그 금액을 즉시 돌려준다(🟡 같은 로트 재입찰은 우편 대신 차액만 묶는 방식도 가능).
5. `agency.currency`를 입찰가만큼 조건부 차감한다 (`WHERE currency >= ?`). 실패하면 재화 부족으로 거절한다.
6. 기존 최고 입찰이 있으면 `bid.status = 'OUTBID'` → `mail(AUCTION_REFUND)` INSERT (`source = BID, 기존 bid id`) → `notification(AUCTION_OUTBID)`.
7. 새 `bid(TOP)` INSERT → `auction_lot.current_price`, `top_bid_id`, `version` 갱신 → `currency_ledger(BID_HOLD)`.

### 5.3 경매 마감 정산

`closes_at`이 지난 회차를 배치가 처리한다. 회차 `status`를 `SETTLING`으로 바꾼 뒤 로트별로 진행한다.

1. `top_bid_id`가 있으면 `bid.status = 'WON'`, `auction_lot.status = 'SOLD'`, `winner_agency_id` 기록, `artist.owner_agency_id` 지정 → `notification(AUCTION_WON)`.
2. 입찰이 없으면 `auction_lot.status = 'UNSOLD'` (출품 아티스트 재사용 여부 ⬜ TBD).
3. 모든 로트가 끝나면 회차 `status = 'CLOSED'`. 배치가 중간에 실패해도 상태값 기준으로 다시 실행할 수 있다 (NFR-004).

### 5.4 우편 수령

`mail.claimed_at`을 조건부로 채우고, 성공했을 때만 `agency.currency` 증가 + `currency_ledger(MAIL_CLAIM)`. 아이템이면 `item_inventory` 증가.

## 6. 제약·인덱스 요약

| 규칙 | 구현 | 관련 결정 |
| --- | --- | --- |
| 계정당 기획사 1개 | `agency.user_id` UNIQUE | FR-001 |
| 기획사 이름 중복 불가 | `agency.name` UNIQUE | 정책 POL-ACC-002 |
| 하루 로그인 기록 1행 | `login_history(user_id, login_date)` UNIQUE | FR-015 |
| 동시 제작 1건 | `production(agency_id)` 부분 유니크, `status IN ('IN_PROGRESS','DONE')` | 화면정의서 7.2 #13 |
| 1발매 1세션 | `production_slot(production_id, artist_id)` UNIQUE | 7.1 #5 |
| 해금 보상 1회 | `unlocked_song` PK (agency_id, song_id) | 7.2 #9 |
| 최고 입찰 1명 (A안) | `bid(round_id, agency_id)` 부분 유니크, `status = 'TOP'` | 7.3 #1 |
| 회차당 1인 1명 낙찰 | `auction_lot(round_id, winner_agency_id)` UNIQUE | 7.2 #3 |
| 반환 우편 중복 방지 | `mail(source_type, source_id)` UNIQUE | FR-012 |
| 재화 음수 방지 | `agency.currency` CHECK ≥ 0 + 조건부 UPDATE | FR-007 |
| 아티스트 진행 중 훈련 1건 | `training(artist_id)` 부분 유니크, `status = 'IN_PROGRESS'` | FR-004 |

- 부분 유니크 인덱스는 PostgreSQL에서 바로 쓸 수 있다. MySQL을 쓰면 "조건을 만족할 때만 값이 들어가는 생성 컬럼 + 일반 유니크 인덱스"로 같은 효과를 낸다(🟡).

## 7. 미결정 사항

| 항목 | 상태 |
| --- | --- |
| DB 제품 (PostgreSQL / MySQL) | ⬜ TBD (아키텍처 문서) |
| 같은 로트에서 금액을 올릴 때 반환 방식 (우편 반환 / 차액만 추가로 묶기) | 🟡 우편 반환으로 가정 |
| 유찰된 경매 아티스트 처리 (다음 회차 재출품 / 폐기) | ⬜ TBD |
| 일반 영입 후보 갱신 주기 | ⬜ TBD |
| 성장 한계 분포, 평점·매출 공식, 해금 기준값 | ⬜ 밸런스 문서 |
| 차트 "전체" 탭의 genre_id 표현 방식 | 🟡 예약값 0으로 가정 |
| 아이템 종류 | ⬜ TBD |
| 발매 곡명 기본값 (자동 생성 + 발매 시 변경 가능) | 🟡 결정 대기 |
