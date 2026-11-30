# ERD 요약

> 상세 (컬럼 설명, 처리 흐름, 제약): [docs/05-data/erd.md](docs/05-data/erd.md) · 초안 2026-11-30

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
        varchar name "2~12자"
        int level
        int exp
        bigint currency "사용 가능 재화, 0 이상"
        bigint current_bgm_song_id FK
        timestamp game_started_at "게임 날짜 기준"
        timestamp tutorial_done_at
        timestamp true_ending_at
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
        varchar title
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
```

| 영역 | 테이블 | 핵심 규칙 |
| --- | --- | --- |
| 계정·기획사 | user_account, agency, facility | 계정당 기획사 1개. 재화는 사용 가능 금액만 저장, 묶인 재화는 최고 입찰 합계로 계산 |
| 아티스트 | artist, artist_skill, recruit_candidate, training | 아티스트마다 6개 세션 숙련도 + 비공개 성장 한계 |
| 음악 마스터 | session, genre, genre_session, song, song_stem | 장르별 4세션, 해금 곡과 기준값, 세션별 OGG 스템 |
| 제작·발매 | production, production_slot, release, unlocked_song | 동시 제작 1건, 1발매 1세션, 해금 보상 1회 |
| 경매 | auction_round, auction_lot, bid | 하루 4회·10분, 최고 입찰은 한 번에 1명, 회차당 1인 1명 낙찰 |
| 우편·재화 | mail, currency_ledger, item, item_inventory | 반환 우편 중복 방지, 모든 재화 변동 기록 |
| 공통·운영 | notification, chart_entry, admin_user, admin_audit_log, game_config | 주간 차트 집계, 운영자 이력, 밸런스 수치 |
| ⏸ 보류 | trend_daily | 트렌드 보류 중이라 다이어그램에서 제외. 원천 데이터는 release |
