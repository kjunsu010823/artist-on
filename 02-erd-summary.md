# ERD 요약

> 상세 (컬럼 설명, 처리 흐름, 제약): [docs/05-data/erd.md](docs/05-data/erd.md) · 초안 2026-11-30
>
> 맨 위에 두 가지 전체 그림을 먼저 보여 줍니다.
> - **0-1. 도메인 지도:** 7개 영역이 어떻게 이어지는지 흐름으로 본 그림
> - **0-2. 전체 ERD:** 테이블 29개와 컬럼을 한 장에 모두 그린 그림 (작게 보이면 ①~⑦ 도메인별 그림을 보세요)
>
> ①~⑦은 크게 보이도록 도메인별로 나눠 그렸습니다. 이름만 있는 박스는 다른 도메인에 정의된 테이블입니다.

## 0-1. 도메인 지도

```mermaid
flowchart TB
    ACC["① 계정·기획사<br/>user_account · agency · facility"]
    ART["② 아티스트<br/>artist · artist_skill · recruit_candidate · training"]
    MUS["③ 음악 마스터<br/>session · genre · genre_session · song · song_stem"]
    PRD["④ 제작·발매·해금<br/>production · production_slot · release · unlocked_song"]
    AUC["⑤ 경매<br/>auction_round · auction_lot · bid"]
    MAIL["⑥ 우편·재화·아이템<br/>mail · currency_ledger · item · item_inventory"]
    OPS["⑦ 공통·운영<br/>notification · chart_entry · login_history · admin_user · admin_audit_log · game_config"]

    ACC -->|"기획사가 아티스트 보유"| ART
    MUS -->|"세션 정의"| ART
    ACC -->|"기획사가 제작"| PRD
    ART -->|"슬롯에 투입"| PRD
    MUS -->|"해금 대상 곡"| PRD
    ACC -->|"기획사가 입찰"| AUC
    AUC -->|"낙찰 시 소유자 지정"| ART
    AUC -->|"상회 시 반환 우편"| MAIL
    ACC -->|"재화·우편·아이템"| MAIL
    PRD -->|"발매 기록으로 차트 집계"| OPS
    OPS -->|"운영자 지급은 우편으로"| MAIL
```

## 0-2. 전체 ERD (한 장에 모두)

테이블 29개와 컬럼, 관계를 한 장에 모두 그린 원본입니다. 전체 연결을 한눈에 볼 때 쓰고, 컬럼을 읽을 때는 아래 도메인별 그림을 보세요.

```mermaid
erDiagram
    USER_ACCOUNT ||--|| AGENCY : "소유"
    AGENCY ||--|{ FACILITY : "시설 3종"
    AGENCY ||--o{ ARTIST : "보유"
    AGENCY ||--o{ RECRUIT_CANDIDATE : "영입 후보"
    ARTIST ||--o| RECRUIT_CANDIDATE : "후보로 등록"
    ARTIST ||--|{ ARTIST_SKILL : "세션별 숙련도 6개"
    SESSION ||--o{ ARTIST_SKILL : ""
    ARTIST ||--o{ TRAINING : "훈련"
    GENRE ||--|{ GENRE_SESSION : "4세션"
    SESSION ||--o{ GENRE_SESSION : ""
    GENRE ||--|{ SONG : "해금 곡"
    SONG ||--|{ SONG_STEM : "세션별 스템"
    SESSION ||--o{ SONG_STEM : ""
    AGENCY ||--o{ PRODUCTION : "제작"
    SONG ||--o{ PRODUCTION : "제작 중 BGM"
    PRODUCTION ||--o{ PRODUCTION_SLOT : "슬롯"
    ARTIST ||--o{ PRODUCTION_SLOT : "참여"
    PRODUCTION ||--o| RELEASE : "발매"
    RELEASE ||--o| UNLOCKED_SONG : "해금 발생"
    AGENCY ||--o{ UNLOCKED_SONG : "해금"
    SONG ||--o{ UNLOCKED_SONG : ""
    AUCTION_ROUND ||--|{ AUCTION_LOT : "출품 3명"
    ARTIST ||--o| AUCTION_LOT : "출품 대상"
    AUCTION_LOT ||--o{ BID : "입찰"
    AGENCY ||--o{ BID : "입찰자"
    AGENCY ||--o{ MAIL : "우편"
    AGENCY ||--o{ CURRENCY_LEDGER : "재화 이력"
    AGENCY ||--o{ ITEM_INVENTORY : "아이템"
    ITEM ||--o{ ITEM_INVENTORY : ""
    AGENCY ||--o{ NOTIFICATION : "알림"
    RELEASE ||--o{ CHART_ENTRY : "주간 순위"
    ADMIN_USER ||--o{ ADMIN_AUDIT_LOG : "지급·회수"
    AGENCY ||--o{ ADMIN_AUDIT_LOG : "대상"
    USER_ACCOUNT ||--o{ LOGIN_HISTORY : "로그인 기록"

    USER_ACCOUNT {
        bigint id PK
        varchar provider "GOOGLE · GUEST"
        varchar provider_uid UK
        varchar status
        timestamp linked_at "게스트 → Google 연동"
    }
    AGENCY {
        bigint id PK
        bigint user_id FK, UK
        varchar name UK "2~12자, 중복 불가"
        int level
        int exp
        bigint currency "사용 가능 재화, 0 이상"
        bigint current_bgm_song_id FK
        timestamp game_started_at "게임 날짜 기준"
        timestamp tutorial_done_at
        timestamp true_ending_at
        int best_chart_rank "역대 최고 차트 순위"
        int version "낙관적 잠금"
    }
    FACILITY {
        bigint id PK
        bigint agency_id FK
        varchar type "OFFICE · STUDIO · PRACTICE"
        int level
    }
    ARTIST {
        bigint id PK
        bigint owner_agency_id FK "후보·출품 중이면 NULL"
        varchar name
        varchar origin "RECRUIT · AUCTION"
        char potential_grade "잠재력 등급 S·A·B·C, 공개"
        varchar status "IDLE · TRAINING · PRODUCING"
    }
    ARTIST_SKILL {
        bigint artist_id PK, FK
        bigint session_id PK, FK
        int proficiency "현재 숙련도, 공개"
        int cap "성장 한계, 비공개"
    }
    RECRUIT_CANDIDATE {
        bigint id PK
        bigint agency_id FK
        bigint artist_id FK, UK
        bigint cost
        int required_level
        varchar status
    }
    TRAINING {
        bigint id PK
        bigint artist_id FK "진행 중 1건"
        bigint session_id FK
        int before_value
        int after_value "cap 초과 불가"
        timestamp ends_at
        varchar status
    }
    SESSION {
        bigint id PK
        varchar code UK "VOCAL · PIANO · STRINGS · DRUM · SYNTH_PAD · BASS"
        varchar icon_key
    }
    GENRE {
        bigint id PK
        varchar code UK "BALLAD · RNB"
        boolean released "false면 커밍순"
    }
    GENRE_SESSION {
        bigint genre_id PK, FK
        bigint session_id PK, FK
        int slot_order "1~4"
    }
    SONG {
        bigint id PK
        bigint genre_id FK
        int tier "장르별 1부터"
        int required_score "해금 기준 평점"
        bigint required_revenue "해금 기준 매출"
        varchar full_mix_key
        varchar reward_video_key
    }
    SONG_STEM {
        bigint song_id PK, FK
        bigint session_id PK, FK
        varchar audio_key "OGG"
    }
    PRODUCTION {
        bigint id PK
        bigint agency_id FK "진행 중 1건"
        bigint genre_id FK
        bigint target_song_id FK
        varchar status "IN_PROGRESS · DONE · RELEASED"
        bigint cost
        timestamp ends_at
    }
    PRODUCTION_SLOT {
        bigint production_id PK, FK
        bigint session_id PK, FK
        bigint artist_id FK "발매당 1세션"
        int proficiency_snapshot
    }
    RELEASE {
        bigint id PK
        bigint production_id FK, UK
        bigint agency_id FK
        bigint genre_id FK
        varchar title "기본값 자동 생성"
        varchar cover_key "앨범 커버"
        int filled_sessions "0~4"
        int score "전문가 평점"
        bigint revenue "발매 1건 매출"
        boolean unlock_passed
        timestamp released_at
    }
    UNLOCKED_SONG {
        bigint agency_id PK, FK
        bigint song_id PK, FK
        bigint release_id FK, UK
        timestamp unlocked_at
    }
    AUCTION_ROUND {
        bigint id PK
        timestamp opens_at UK "09 · 14 · 19 · 00시"
        timestamp closes_at "+10분"
        varchar status
    }
    AUCTION_LOT {
        bigint id PK
        bigint round_id FK
        bigint artist_id FK, UK
        bigint start_price
        bigint current_price
        bigint top_bid_id FK
        bigint winner_agency_id FK "회차당 1인 1명"
        varchar status "OPEN · SOLD · UNSOLD"
        int version
    }
    BID {
        bigint id PK
        bigint lot_id FK
        bigint round_id FK
        bigint agency_id FK "회차당 TOP 1개"
        bigint amount "묶인 재화"
        varchar status "TOP · OUTBID · WON"
    }
    MAIL {
        bigint id PK
        bigint agency_id FK
        varchar type "AUCTION_REFUND · ADMIN_GRANT · REWARD"
        bigint currency_amount
        varchar source_type UK "source_id와 쌍으로 유니크"
        bigint source_id UK
        timestamp expires_at "경매 반환은 NULL"
        timestamp claimed_at "1회만 수령"
    }
    CURRENCY_LEDGER {
        bigint id PK
        bigint agency_id FK
        bigint delta
        bigint balance_after
        varchar reason
        varchar ref_type
        bigint ref_id
    }
    ITEM {
        bigint id PK
        varchar code UK
        varchar name
    }
    ITEM_INVENTORY {
        bigint agency_id PK, FK
        bigint item_id PK, FK
        int quantity
    }
    NOTIFICATION {
        bigint id PK
        bigint agency_id FK
        varchar type
        varchar message
        varchar link_target
        timestamp read_at
    }
    CHART_ENTRY {
        timestamp week_start PK
        bigint genre_id PK "전체는 0"
        int rank PK
        bigint release_id FK
        int popularity "평점 50% + 매출 50%"
    }
    ADMIN_USER {
        bigint id PK
        varchar login_id UK
        varchar password_hash
        varchar role
    }
    ADMIN_AUDIT_LOG {
        bigint id PK
        bigint admin_id FK
        bigint target_agency_id FK
        varchar action "GRANT · REVOKE"
        bigint currency_delta
        varchar reason "필수"
    }
    GAME_CONFIG {
        varchar key PK
        varchar value "밸런스 수치"
    }
    LOGIN_HISTORY {
        bigint id PK
        bigint user_id FK
        date login_date "user_id와 쌍으로 UNIQUE"
        timestamp first_login_at "DAU 통계용"
    }
```

## ① 계정 · 기획사

```mermaid
erDiagram
    USER_ACCOUNT ||--|| AGENCY : "계정당 1개"
    AGENCY ||--|{ FACILITY : "시설 3종"

    USER_ACCOUNT {
        bigint id PK
        varchar provider "GOOGLE · GUEST"
        varchar provider_uid UK "Google 식별자 또는 기기 토큰"
        varchar status "ACTIVE · SUSPENDED"
        timestamp linked_at "게스트가 Google 연동한 시각"
    }
    AGENCY {
        bigint id PK
        bigint user_id FK "UNIQUE"
        varchar name UK "2~12자, 중복 불가"
        int level "기획사 레벨"
        int exp "경험치"
        bigint currency "사용 가능 재화 (0 이상)"
        bigint current_bgm_song_id FK "현재 BGM"
        timestamp game_started_at "게임 날짜 계산 기준"
        timestamp tutorial_done_at "튜토리얼 완료"
        timestamp true_ending_at "진엔딩 달성"
        int best_chart_rank "역대 최고 차트 순위"
        int version "낙관적 잠금"
    }
    FACILITY {
        bigint id PK
        bigint agency_id FK
        varchar type "OFFICE · STUDIO · PRACTICE"
        int level "레벨별 효과는 game_config"
    }
```

- 경매에 묶인 재화는 저장하지 않고, 최고 입찰(`bid.status = TOP`) 금액의 합으로 계산합니다.

## ② 아티스트

```mermaid
erDiagram
    AGENCY ||--o{ ARTIST : "보유"
    AGENCY ||--o{ RECRUIT_CANDIDATE : "영입 후보"
    ARTIST ||--o| RECRUIT_CANDIDATE : "후보로 등록"
    ARTIST ||--|{ ARTIST_SKILL : "세션 6개"
    SESSION ||--o{ ARTIST_SKILL : "세션 정의"
    ARTIST ||--o{ TRAINING : "훈련"

    ARTIST {
        bigint id PK
        bigint owner_agency_id FK "후보·경매 출품 중이면 NULL"
        varchar name
        varchar illustration_key "카드 일러스트"
        varchar origin "RECRUIT · AUCTION"
        char potential_grade "잠재력 등급 S·A·B·C, 공개"
        varchar status "IDLE · TRAINING · PRODUCING"
    }
    ARTIST_SKILL {
        bigint artist_id PK "FK"
        bigint session_id PK "FK"
        int proficiency "현재 숙련도 (공개)"
        int cap "성장 한계 (비공개)"
    }
    RECRUIT_CANDIDATE {
        bigint id PK
        bigint agency_id FK
        bigint artist_id FK "UNIQUE"
        bigint cost "영입 비용"
        int required_level "필요 기획사 레벨"
        varchar status "OPEN · RECRUITED · EXPIRED"
    }
    TRAINING {
        bigint id PK
        bigint artist_id FK "진행 중 1건"
        bigint session_id FK
        int before_value
        int after_value "cap을 넘지 않음"
        bigint cost
        timestamp ends_at
        varchar status "IN_PROGRESS · COMPLETED"
    }
```

## ③ 음악 마스터

```mermaid
erDiagram
    GENRE ||--|{ GENRE_SESSION : "4세션"
    SESSION ||--o{ GENRE_SESSION : "구성"
    GENRE ||--|{ SONG : "해금 곡"
    SONG ||--|{ SONG_STEM : "세션별 스템 4개"
    SESSION ||--o{ SONG_STEM : "구성"

    SESSION {
        bigint id PK
        varchar code UK "VOCAL · PIANO · STRINGS · DRUM · SYNTH_PAD · BASS"
        varchar name
        varchar icon_key "아이콘 에셋 키"
    }
    GENRE {
        bigint id PK
        varchar code UK "BALLAD · RNB"
        varchar name
        boolean released "false면 커밍순"
        int sort_order
    }
    GENRE_SESSION {
        bigint genre_id PK "FK"
        bigint session_id PK "FK"
        int slot_order "1~4"
    }
    SONG {
        bigint id PK
        bigint genre_id FK
        int tier "이번 범위는 1"
        varchar title
        int required_score "해금 기준 평점"
        bigint required_revenue "해금 기준 매출 (발매 1건)"
        varchar full_mix_key "완성 음원"
        varchar reward_video_key "해금 보상 씬"
    }
    SONG_STEM {
        bigint song_id PK "FK"
        bigint session_id PK "FK"
        varchar audio_key "OGG 스템"
    }
```

| 장르 | 세션 (slot_order 순) |
| --- | --- |
| 발라드 | 보컬 / 피아노 / 스트링 / 드럼 |
| R&B | 보컬 / 신스패드 / 베이스 / 드럼 |

## ④ 제작 · 발매 · 해금

```mermaid
erDiagram
    AGENCY ||--o{ PRODUCTION : "제작 (동시 1건)"
    SONG ||--o{ PRODUCTION : "제작 중 BGM"
    PRODUCTION ||--o{ PRODUCTION_SLOT : "슬롯"
    ARTIST ||--o{ PRODUCTION_SLOT : "참여 (발매당 1세션)"
    PRODUCTION ||--o| RELEASE : "발매"
    RELEASE ||--o| UNLOCKED_SONG : "해금 발생"
    AGENCY ||--o{ UNLOCKED_SONG : "해금 (곡당 1회)"
    SONG ||--o{ UNLOCKED_SONG : "해금된 곡"

    PRODUCTION {
        bigint id PK
        bigint agency_id FK
        bigint genre_id FK
        bigint target_song_id FK
        varchar status "IN_PROGRESS · DONE · RELEASED"
        bigint cost
        timestamp started_at
        timestamp ends_at "녹음실 레벨 반영"
    }
    PRODUCTION_SLOT {
        bigint production_id PK "FK"
        bigint session_id PK "FK"
        bigint artist_id FK "같은 제작에 중복 불가"
        int proficiency_snapshot "투입 시점 숙련도"
    }
    RELEASE {
        bigint id PK
        bigint production_id FK "UNIQUE"
        bigint agency_id FK
        bigint genre_id FK
        varchar title "기본값 자동 생성"
        varchar cover_key "앨범 커버"
        int filled_sessions "0~4"
        int score "전문가 평점"
        bigint revenue "발매 1건 매출"
        int trend_bonus_rate "보류 중 NULL"
        boolean unlock_passed "해금 판정"
        timestamp released_at
    }
    UNLOCKED_SONG {
        bigint agency_id PK "FK"
        bigint song_id PK "FK"
        bigint release_id FK "UNIQUE"
        timestamp unlocked_at
    }
```

- 해금 판정: 4세션 충족 + 평점 ≥ `song.required_score` + 매출 ≥ `song.required_revenue`

## ⑤ 경매

```mermaid
erDiagram
    AUCTION_ROUND ||--|{ AUCTION_LOT : "출품 3명"
    ARTIST ||--o| AUCTION_LOT : "출품 대상"
    AUCTION_LOT ||--o{ BID : "입찰"
    AGENCY ||--o{ BID : "입찰자"
    AGENCY ||--o{ AUCTION_LOT : "낙찰자"

    AUCTION_ROUND {
        bigint id PK
        timestamp opens_at UK "09 · 14 · 19 · 00시"
        timestamp closes_at "개장 + 10분, 연장 없음"
        varchar status "SCHEDULED · OPEN · SETTLING · CLOSED"
    }
    AUCTION_LOT {
        bigint id PK
        bigint round_id FK
        bigint artist_id FK "UNIQUE"
        bigint start_price
        bigint current_price
        bigint top_bid_id FK
        bigint winner_agency_id FK "회차당 1인 1명"
        varchar status "OPEN · SOLD · UNSOLD"
        int version "동시 입찰 감지"
    }
    BID {
        bigint id PK
        bigint lot_id FK
        bigint round_id FK
        bigint agency_id FK "회차당 TOP 1개"
        bigint amount "묶인 재화"
        varchar status "TOP · OUTBID · WON"
        timestamp outbid_at
    }
```

- 최고 입찰은 한 번에 아티스트 1명에게만: `bid(round_id, agency_id)` 부분 유니크 (`status = TOP`)

## ⑥ 우편 · 재화 · 아이템

```mermaid
erDiagram
    AGENCY ||--o{ MAIL : "우편"
    AGENCY ||--o{ CURRENCY_LEDGER : "재화 변동"
    AGENCY ||--o{ ITEM_INVENTORY : "아이템 보유"
    ITEM ||--o{ ITEM_INVENTORY : "아이템 정의"

    MAIL {
        bigint id PK
        bigint agency_id FK
        varchar type "AUCTION_REFUND · ADMIN_GRANT · REWARD"
        varchar title
        bigint currency_amount
        bigint item_id FK "NULL 가능"
        int item_qty
        varchar source_type "source_id와 쌍으로 UNIQUE"
        bigint source_id "원인 행 id"
        timestamp expires_at "경매 반환은 NULL"
        timestamp claimed_at "1회만 수령"
    }
    CURRENCY_LEDGER {
        bigint id PK
        bigint agency_id FK
        bigint delta "증감량"
        bigint balance_after
        varchar reason "RELEASE_REVENUE · BID_HOLD · MAIL_CLAIM 등"
        varchar ref_type
        bigint ref_id
    }
    ITEM {
        bigint id PK
        varchar code UK
        varchar name
        varchar type "종류 TBD"
    }
    ITEM_INVENTORY {
        bigint agency_id PK "FK"
        bigint item_id PK "FK"
        int quantity "0 이상"
    }
```

## ⑦ 공통 · 운영

```mermaid
erDiagram
    AGENCY ||--o{ NOTIFICATION : "알림"
    RELEASE ||--o{ CHART_ENTRY : "주간 순위"
    ADMIN_USER ||--o{ ADMIN_AUDIT_LOG : "처리"
    AGENCY ||--o{ ADMIN_AUDIT_LOG : "대상"
    USER_ACCOUNT ||--o{ LOGIN_HISTORY : "로그인 기록"

    NOTIFICATION {
        bigint id PK
        bigint agency_id FK
        varchar type "경매 예고·개장·상회·낙찰, 제작·훈련 완료"
        varchar message
        varchar link_target "이동할 화면"
        timestamp read_at
    }
    CHART_ENTRY {
        timestamp week_start PK
        bigint genre_id PK "전체 차트는 0"
        int rank PK
        bigint release_id FK
        int popularity "평점 50% + 매출 50%"
    }
    ADMIN_USER {
        bigint id PK
        varchar login_id UK
        varchar password_hash
        varchar role
        timestamp last_login_at
    }
    ADMIN_AUDIT_LOG {
        bigint id PK
        bigint admin_id FK
        bigint target_agency_id FK
        varchar action "GRANT · REVOKE"
        bigint currency_delta
        bigint item_id FK
        varchar reason "필수"
        bigint before_value
        bigint after_value
    }
    GAME_CONFIG {
        varchar key PK
        varchar value "하루 길이 · 경매 시간 · 비용 등"
    }
    LOGIN_HISTORY {
        bigint id PK
        bigint user_id FK
        date login_date "user_id와 쌍으로 UNIQUE"
        timestamp first_login_at "DAU 통계용"
    }
```

## 핵심 규칙 요약

| 게임 규칙 | DB에서 막는 방법 |
| --- | --- |
| 계정당 기획사 1개 | `agency.user_id` UNIQUE |
| 기획사 이름 중복 불가 | `agency.name` UNIQUE |
| 하루 로그인 기록 1행 | `login_history(user_id, login_date)` UNIQUE |
| 동시 제작 1건 | `production(agency_id)` 부분 유니크 (진행 중·완료 상태만) |
| 한 발매에 아티스트 1세션 | `production_slot(production_id, artist_id)` UNIQUE |
| 해금 보상 최초 1회 | `unlocked_song` PK (agency_id, song_id) |
| 최고 입찰은 한 번에 1명 | `bid(round_id, agency_id)` 부분 유니크 (status = TOP) |
| 회차당 1인 1명 낙찰 | `auction_lot(round_id, winner_agency_id)` UNIQUE |
| 반환 우편 중복 방지 | `mail(source_type, source_id)` UNIQUE |
| 재화 음수 방지 | `agency.currency` CHECK ≥ 0 + 조건부 UPDATE |

- ⏸ `trend_daily`(트렌드)는 보류 중이라 다이어그램에서 뺐습니다. 원천 데이터는 `release`에 있습니다.
