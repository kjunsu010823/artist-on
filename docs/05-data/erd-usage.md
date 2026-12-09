| 항목 | 내용 |
| --- | --- |
| 문서 ID | DATA-ERD-USAGE |
| 작성자 | A / B |
| 상태 | 초안 |
| 최종 수정일 | 2026-12-09 |

# ERD 사용처 정리

모든 테이블과 컬럼이 **어느 화면 · 어떤 처리에서 쓰이는지**, 다른 테이블과 **왜 연결되는지**를 정리한 문서다. 기준은 [schema.sql](schema.sql)(테이블 29개)이고, 컬럼 타입과 제약은 [erd.md](erd.md), 그림은 [전체 ERD](../../02-erd-full.png) · [도메인 지도](../../02-erd-도메인맵.png)를 본다.

**표기** · 화면 ID는 [화면정의서](../03-screens/screen-list.md), FR은 [기능 요구사항](../01-requirements/functional.md), FLOW는 [사용자 흐름](../04-user-flows/user-flows.md)과 같다 · ● 쓰기(만들거나 바꿈) · ○ 읽기(보여 주거나 계산에 씀) · 🔸 지금은 쓰는 곳이 없는 예비 컬럼 · ⏸ 보류 기능용

모든 테이블에 있는 `created_at`(만든 시각)은 표에서 생략했다. 정렬, 통계, 돌아온 사이 요약(SCR-027)의 "마지막 접속 이후" 판단에 쓴다.

## 목차

1. [테이블 × 화면 사용 지도](#1-테이블--화면-사용-지도)
2. [핵심 처리별 데이터 흐름](#2-핵심-처리별-데이터-흐름)
3. [도메인별 상세](#3-도메인별-상세): ① 계정·기획사 · ② 아티스트 · ③ 음악 마스터 · ④ 제작·발매·해금 · ⑤ 경매 · ⑥ 우편·재화·아이템 · ⑦ 공통·운영
4. [열린 항목](#4-열린-항목)

## 1. 테이블 × 화면 사용 지도

| 열 | 화면 묶음 |
| --- | --- |
| 시작·허브 | SCR-001 로그인 · 이름 입력, SCR-002 허브 · HUD, SCR-019 설정, SCR-020 튜토리얼, SCR-027 자리 비운 사이 |
| 사무실 | SCR-003 시설, SCR-004 일반 영입, SCR-007 아티스트 상세 (방 SCR-021) |
| 연습실 | SCR-008 훈련 (방 SCR-023) |
| 녹음실 | SCR-009 장르 선택, SCR-010 슬롯 보드, SCR-011 제작 진행, SCR-012 발매 결과, SCR-013 해금 보상 씬 (방 SCR-022) |
| 진열장 | SCR-014 음반 진열장, SCR-015 진엔딩 (방 SCR-025) |
| 경매 | SCR-005 경매, SCR-006 입찰 확인 (방 SCR-024) |
| 우편·알림 | SCR-017 알림함, SCR-018 우편함 |
| 차트 | SCR-016 빌보드 차트 (방 SCR-026) |
| 어드민 | SCR-101 유저 검색, SCR-102 지급·회수, SCR-103 통계 |
| 서버 배치 | 사람이 누르지 않아도 서버가 처리: 경매 회차 생성·정산, 후보 생성, 훈련 완료, 차트 주간 집계 |

| 테이블 | 시작·허브 | 사무실 | 연습실 | 녹음실 | 진열장 | 경매 | 우편·알림 | 차트 | 어드민 | 서버 배치 |
| --- | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: |
| user_account | ● | | | | | | | | ○ | |
| agency | ● | ● | ● | ● | ● | ● | ● | ○ | ● | ● |
| facility | ● | ● | ○ | ○ | | | | | | |
| login_history | ● | | | | | | | | ○ | |
| artist | | ● | ● | ● | | ○ | | | ○ | ● |
| artist_skill | | ○ | ● | ○ | | ○ | | | | ● |
| recruit_candidate | | ● | | | | | | | | ● |
| training | ○ | | ● | | | | | | | ● |
| session | | ○ | ○ | ○ | | ○ | | | | |
| genre | | | | ○ | ○ | | | ○ | ○ | |
| genre_session | | | | ○ | | | | | | |
| song | ○ | | | ○ | ○ | | | | | |
| song_stem | | | | ○ | | | | | | |
| production | ○ | | | ● | | | | | | |
| production_slot | | | | ● | | | | | | |
| release | | | | ● | | | | ○ | ○ | ○ |
| unlocked_song | | | | ● | ○ | | | | ○ | |
| auction_round | ○ | | | | | ○ | | | | ● |
| auction_lot | | | | | | ● | | | ○ | ● |
| bid | ○ | | | | | ● | | | | ● |
| mail | ○ | | | | | ● | ● | | ● | |
| currency_ledger | | ● | ● | ● | | ● | ● | | ● | |
| item | | | | | | | ○ | | ○ | |
| item_inventory | | | | | | | ● | | ● | |
| notification | ○ | | | | | ● | ● | | | ● |
| chart_entry | | | | | | | | ○ | | ● |
| admin_user | | | | | | | | | ● | |
| admin_audit_log | | | | | | | | | ● | |
| game_config | ○ | ○ | ○ | ○ | | ○ | ○ | | | ○ |

**한눈에 보는 특징**

- `agency`는 거의 모든 화면이 쓴다. 재화가 바뀌는 곳마다 `agency.currency`와 `currency_ledger`가 같이 바뀐다.
- 음악 마스터(`session` · `genre` · `genre_session` · `song` · `song_stem`)는 읽기만 한다. 운영자가 데이터로 넣고, 장르를 추가할 때도 이 다섯 테이블에 행만 늘린다.
- 경매 · 차트 · 훈련 완료는 **서버 배치**가 바꾼다. 화면은 결과를 읽기만 한다.

## 2. 핵심 처리별 데이터 흐름

버튼 하나를 눌렀을 때 어떤 테이블이 바뀌는지 보여 준다. 원통 모양이 테이블이다.

### 2.1 곡 만들고 발매하기 (FLOW-03 · 04, FR-005 ~ 010)

```mermaid
flowchart LR
    A["SCR-010 슬롯 보드<br/>[제작]"] --> P[("production<br/>production_slot")]
    A --> AR[("artist.status<br/>= PRODUCING")]
    A --> C1[("agency.currency −<br/>currency_ledger<br/>PRODUCTION_COST")]
    R1[("genre_session · song<br/>song_stem · artist_skill<br/>facility · game_config")] -. 읽기 .-> A
    B["SCR-011 제작 진행<br/>[발매]"] --> RL[("release")]
    B --> C2[("agency.currency +<br/>currency_ledger<br/>RELEASE_REVENUE")]
    B --> AR2[("artist.status = IDLE<br/>production = RELEASED")]
    RL --> J{"4세션 + 평점 + 매출<br/>기준 통과?"}
    J -->|"처음 통과"| U[("unlocked_song")] --> S13["SCR-013 해금 보상 씬"]
    J -->|"미달 · 이미 해금"| H["허브"]
    U --> E{"출시 장르<br/>모두 해금?"}
    E -->|"예"| T[("agency.true_ending_at")] --> S15["SCR-015 진엔딩"]
```

### 2.2 경매 입찰과 정산 (FLOW-05, FR-012)

```mermaid
flowchart LR
    BT["배치: 회차 개설<br/>09 · 14 · 19 · 00시"] --> R[("auction_round<br/>auction_lot ×3<br/>artist · artist_skill")]
    A["SCR-006 입찰 확인<br/>[입찰]"] --> B[("bid = TOP")]
    A --> L[("auction_lot<br/>current_price · top_bid_id")]
    A --> C[("agency.currency −<br/>currency_ledger BID_HOLD")]
    A --> O{"기존 최고 입찰<br/>있음?"}
    O -->|"예"| OB[("기존 bid = OUTBID<br/>mail AUCTION_REFUND<br/>notification")]
    CL["배치: 10분 뒤 마감"] --> W[("bid = WON · lot = SOLD<br/>artist.owner_agency_id<br/>notification")]
    OB --> M["SCR-018 우편함<br/>[받기]"] --> MC[("mail.claimed_at<br/>agency.currency +<br/>currency_ledger MAIL_CLAIM")]
```

### 2.3 영입 · 훈련 · 시설 (FLOW-02, FR-002 ~ 004)

```mermaid
flowchart LR
    G["배치: 영입 후보 생성"] --> RC[("recruit_candidate<br/>artist · artist_skill")]
    A["SCR-004 일반 영입<br/>[영입]"] --> A1[("recruit_candidate = RECRUITED<br/>artist.owner_agency_id")]
    B["SCR-008 훈련<br/>[훈련]"] --> B1[("training · artist.status = TRAINING")]
    TD["배치: 훈련 시간 끝"] --> B2[("artist_skill.proficiency<br/>training = COMPLETED<br/>notification TRAINING_DONE")]
    C["SCR-003 시설<br/>[업그레이드]"] --> C1[("facility.level")]
    A --> L[("agency.currency −<br/>currency_ledger")]
    B --> L
    C --> L
```

### 2.4 접속 · 돌아온 사이 · 우편 (FLOW-01 · 07, FR-001)

```mermaid
flowchart LR
    A["SCR-001 로그인"] --> U[("user_account<br/>last_login_at 갱신 전 값 읽기")]
    A --> LH[("login_history<br/>하루 1행")]
    N["처음 시작<br/>[이름 입력 → 시작]"] --> AG[("agency · facility ×3")]
    U --> W["SCR-027 자리 비운 사이"]
    NT[("notification<br/>created_at > 마지막 접속")] -. 읽기 .-> W
    ML[("mail<br/>claimed_at IS NULL")] -. 읽기 .-> W
    W --> S["SCR-018 우편함 · SCR-011 발매 · SCR-023 연습실"]
```

### 2.5 운영자 지급 · 회수와 통계 (FLOW-08, FR-015)

```mermaid
flowchart LR
    S["SCR-101 유저 검색"] -. 읽기 .-> R1[("user_account · agency<br/>artist · release<br/>currency_ledger")]
    G["SCR-102 [지급]"] --> AL[("admin_audit_log GRANT")] --> M[("mail ADMIN_GRANT")] --> U["유저가 우편함에서 받기"]
    V["SCR-102 [회수]"] --> AL2[("admin_audit_log REVOKE<br/>agency.currency − 또는 item_inventory −<br/>currency_ledger ADMIN_REVOKE")]
    T["SCR-103 통계"] -. 읽기 .-> R2[("login_history · user_account<br/>release · unlocked_song<br/>currency_ledger · auction_lot")]
```

## 3. 도메인별 상세

각 도메인 그림은 누르면 원본 SVG가 열려 확대해 볼 수 있다.

### ① 계정 · 기획사

[![① 계정 · 기획사](erd/01-account.svg)](erd/01-account.svg)

#### user_account · 로그인 계정 (FR-001)

로그인 수단 하나당 1행. 게임 데이터는 갖지 않고 `agency`로 이어진다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 계정 번호 | agency · login_history가 가리킴, 어드민 검색의 유저 ID |
| provider | GOOGLE / GUEST | SCR-001 로그인 방식, SCR-019 "Google 연동" 버튼을 게스트에게만 표시 |
| provider_uid | Google 계정 식별자 또는 게스트 기기 토큰 | 로그인할 때 계정 찾기. (provider, provider_uid) 중복 불가 |
| status | ACTIVE / SUSPENDED | 🔸 계정 제재 기능이 정해지면 로그인 차단에 사용 |
| last_login_at | 마지막 접속 시각 | SCR-027 (갱신 전 값으로 "그사이 생긴 일"을 찾음), SCR-101 최근 접속 |
| linked_at | 게스트가 Google과 연동한 시각 | SCR-019 연동 상태, 연동 이력 확인 |

#### agency · 기획사 (FR-002, FR-007)

플레이어 한 명의 게임 데이터 중심. 거의 모든 테이블이 이 표를 가리킨다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 기획사 번호 | 게임 데이터 테이블 대부분이 가리킴 |
| user_id | 주인 계정 | 계정당 기획사 1개 (UNIQUE) |
| name | 기획사 이름 2 ~ 12자 | SCR-001 이름 입력, 차트 곡 옆 기획사명, SCR-101 검색. 중복 불가 |
| level | 기획사 레벨 | HUD, 영입 카드 잠금(`recruit_candidate.required_level`), 매출 보정 |
| exp | 경험치 | HUD 경험치 바, SCR-012 "경험치 +N" |
| currency | **사용 가능** 재화 (경매에 묶인 금액 제외) | HUD, 모든 비용 차감·수익 반영. 0 미만 불가 |
| current_bgm_song_id | 현재 BGM 곡 (비면 기본 테마) | HUD 미니 BGM, SCR-013 · SCR-014 "BGM으로 설정" |
| game_started_at | 게임 시작 시각 | HUD 게임 날짜 = (지금 − 이 값) ÷ 하루 길이 |
| tutorial_done_at | 튜토리얼 완료 시각 | 비어 있으면 SCR-020 튜토리얼 시작 |
| true_ending_at | 진엔딩 달성 시각 | SCR-015 1회 재생 판단, 허브 "진엔딩 달성" 배지, SCR-014 다시 보기 |
| best_chart_rank | 역대 최고 순위 (전체 차트) | 전광판 방 "내 최고 순위", 진엔딩 기록. 차트 배치가 갱신 |
| version | 수정 횟수 | 동시에 두 요청이 재화를 바꿀 때 충돌 감지 |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| user_account → agency (1 : 1) | 로그인 수단과 게임 데이터를 분리. 게스트가 Google로 연동해도 기획사는 그대로 |
| song → agency.current_bgm_song_id (1 : N) | BGM은 해금 곡 중 하나라서 곡 마스터를 가리킴 |

#### facility · 시설 (FR-002)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 시설 번호 | |
| agency_id | 기획사 | 기획사 생성 때 3행을 함께 만듦. (기획사, 종류) 중복 불가 |
| type | OFFICE / STUDIO / PRACTICE | SCR-003 시설 3종 |
| level | 시설 레벨 | 사무실 → 보유 한도(SCR-004), 녹음실 → 제작 시간(SCR-011), 연습실 → 훈련 슬롯 수(SCR-008), 허브 방 외형 |

#### login_history · 로그인 기록 (FR-015)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 기록 번호 | |
| user_id | 계정 | 계정 기준으로 하루 1행 |
| login_date | 날짜 (한국 시간) | SCR-103 일일 활성 유저(DAU) = 그날 행 수 |
| first_login_at | 그날 첫 로그인 시각 | 접속 시간대 분석 |

### ② 아티스트

[![② 아티스트](erd/02-artist.svg)](erd/02-artist.svg)

#### artist · 아티스트 (FR-003, FR-012)

아티스트는 마스터가 아니라 **한 명 한 명이 개체**다. 같은 이름이라도 숙련도와 한계가 다르다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 아티스트 번호 | 숙련도 · 훈련 · 제작 슬롯 · 영입 후보 · 경매 출품이 가리킴 |
| owner_agency_id | 소유 기획사. 영입 후보·경매 출품 중이면 비어 있음 | 명단(SCR-007, SCR-021), 슬롯 보드 트레이. 영입·낙찰 때 채워짐 |
| name | 이름 | 모든 아티스트 카드 |
| illustration_key | 카드 일러스트 에셋 키 | 카드 그림 (에셋 C01 · C02) |
| origin | RECRUIT / AUCTION | SCR-007 "출신" |
| potential_grade | 잠재력 S · A · B · C (공개) | SCR-004 · SCR-005 · SCR-006 · SCR-007 배지 |
| status | IDLE / TRAINING / PRODUCING | 작업 중인 아티스트 잠금 (SCR-008 · SCR-010 비활성) |

#### artist_skill · 세션별 숙련도 (FR-004)

아티스트 1명당 6행(세션 6개).

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| artist_id · session_id | 어느 아티스트의 어느 세션 | |
| proficiency | 현재 숙련도 0 ~ 100 (공개) | 카드 상위 2세션(SCR-004 · 005), 상세(SCR-007), 트레이 정렬·예상 평점(SCR-010), 훈련 결과 |
| cap | 성장 한계 (**비공개**) | 훈련 상한, "성장 멈춤" 표시(SCR-008), 잠재력 등급 계산. API 응답에 넣지 않음 |

#### recruit_candidate · 영입 후보 (FR-003)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 후보 번호 | |
| agency_id | 후보를 받은 기획사 | 기획사마다 다른 후보 목록 (SCR-004) |
| artist_id | 후보 아티스트 (소유자 비어 있음) | 카드 내용. 아티스트 1명은 후보 1번만 |
| cost | 영입 비용 | SCR-004 카드 가격, 영입 때 차감 |
| required_level | 필요 기획사 레벨 | 미달이면 카드 잠금 "Lv.3 필요" |
| status | OPEN / RECRUITED / EXPIRED | 카드 상태 "영입 완료" |
| expires_at | 후보 만료 시각 | 🔸 후보 갱신 주기가 정해지면 사용 |

#### training · 훈련 (FR-004)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 훈련 번호 | |
| artist_id · session_id | 누가 어느 세션을 훈련 | SCR-008, 연습실 방(SCR-023) 아티스트 자리 |
| before_value | 시작 때 숙련도 | 완료 토스트 "보컬 62 → 67" |
| after_value | 끝난 뒤 숙련도 (한계 이하) | 완료 처리 때 채움, SCR-027 훈련 결과 |
| cost | 훈련 비용 | 시작 때 차감 |
| started_at · ends_at | 시작 · 종료 시각 | HUD 작업 타이머, 진행 막대 |
| status | IN_PROGRESS / COMPLETED | 아티스트당 진행 중 훈련 1건 (계산 컬럼 + UNIQUE) |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| agency → artist (1 : N) | 보유 아티스트. 비어 있으면 아직 누구의 것도 아님 |
| artist → artist_skill (1 : 6) · session → artist_skill | 세션마다 숙련도와 한계가 따로 있음 |
| artist → recruit_candidate (1 : 0..1) · agency → recruit_candidate | 어느 기획사에 어떤 아티스트를 후보로 보여 줬는지 |
| artist → training · session → training | 어느 아티스트가 어느 세션을 훈련 중인지. 기획사는 아티스트 소유자로 알 수 있음 |

### ③ 음악 마스터

[![③ 음악 마스터](erd/03-music.svg)](erd/03-music.svg)

운영자가 넣는 고정 데이터. 게임 중에는 읽기만 한다. 장르를 추가하면 이 다섯 테이블에 행만 늘린다 (NFR-005).

#### session · 세션 (FR-005)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 세션 번호 | 숙련도 · 장르 구성 · 스템 · 훈련 · 제작 슬롯이 가리킴 |
| code | VOCAL · PIANO · STRINGS · DRUM · SYNTH_PAD · BASS | 서버·클라이언트가 세션을 구분하는 고정 값 |
| name | 화면 이름 (보컬 등) | 모든 세션 라벨 |
| icon_key | 아이콘 에셋 키 (mic · piano 등) | 세션 아이콘 (에셋 F01) |

#### genre · 장르 (FR-005, FR-010)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 장르 번호 | |
| code | BALLAD · RNB … | 고정 구분 값 |
| name | 화면 이름 | SCR-009 장르 카드, SCR-016 장르 탭 |
| released | 출시 여부 | false면 "커밍순" 잠금. 진엔딩 조건 "출시된 모든 장르"의 기준 |
| sort_order | 표시 순서 | SCR-009 카드 순서, 차트 탭 순서 |

#### genre_session · 장르별 세션 (FR-005)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| genre_id · session_id | 이 장르에 쓰이는 세션 | 발라드: 보컬 · 피아노 · 스트링 · 드럼, R&B: 보컬 · 신스패드 · 베이스 · 드럼 |
| slot_order | 1 ~ 4 슬롯 순서 | SCR-010 슬롯 배치, SCR-009 카드의 세션 아이콘 순서 |

#### song · 해금 곡 (FR-009)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 곡 번호 | 제작 대상 · 해금 기록 · BGM이 가리킴 |
| genre_id | 장르 | 장르별 해금 곡 |
| tier | 곡 단계 (이번 범위는 1) | 상위 곡을 추가할 때 늘림. (장르, 단계) 중복 불가 |
| title | 곡 제목 | SCR-013, SCR-014, HUD 미니 BGM |
| required_score · required_revenue | 해금 기준 평점 · 매출 | SCR-009 "해금 조건", SCR-012 기준선 비교, 해금 판정 |
| full_mix_key | 완성 음원 파일 | SCR-013 · SCR-014 재생, BGM (에셋 D09 · D10) |
| reward_video_key | 해금 보상 영상 파일 | SCR-013 영상 (에셋 E01 · E02) |

#### song_stem · 곡 스템 (FR-008)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| song_id · session_id | 어느 곡의 어느 세션 소리 | |
| audio_key | 세션별 OGG 파일 | SCR-010에서 4개를 동시에 반복 재생하고 빈 슬롯만 음소거 (에셋 D01 ~ D08) |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| genre · session → genre_session | 장르마다 4세션 구성이 다름 |
| genre → song (1 : N) | 장르마다 해금 곡이 있고, 이후 상위 곡이 늘어남 |
| song · session → song_stem | 곡을 세션별 소리로 나눠야 슬롯을 채울 때마다 소리가 더해짐 |

### ④ 제작 · 발매 · 해금

[![④ 제작 · 발매 · 해금](erd/04-production.svg)](erd/04-production.svg)

#### production · 제작 (FR-006)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 제작 번호 | |
| agency_id | 기획사 | 기획사당 동시 제작 1건 (계산 컬럼 + UNIQUE) |
| genre_id | 장르 | 발매 기록으로 이어짐 |
| target_song_id | 해금 대상 곡 | 슬롯 보드 · 제작 중 재생되는 스템의 곡, 해금 판정 대상 |
| status | IN_PROGRESS → DONE → RELEASED | 녹음실 방 "제작 중 · 발매 대기", HUD 타이머 |
| cost | 제작 비용 | 시작 때 차감 |
| started_at · ends_at | 시작 · 종료 시각 | SCR-011 로딩바, 끝나야 [발매] 활성 |

#### production_slot · 제작 슬롯 (FR-005)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| production_id · session_id | 어느 제작의 어느 슬롯 | 빈 슬롯은 행이 없음 → 행 수 = 채운 세션 수 |
| artist_id | 투입 아티스트 | 한 제작에 같은 아티스트 두 번 불가 |
| proficiency_snapshot | 투입할 때 숙련도 | 평점 계산, SCR-010 예상 평점 |

#### release · 발매 (FR-006, FR-013)

이 테이블이 "유저 발매 로그"다. 차트와 (보류 중인) 트렌드가 모두 여기서 출발한다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 발매 번호 | 해금 기록 · 차트가 가리킴 |
| production_id | 어느 제작의 발매인지 | 제작 1건당 발매 1건 |
| agency_id · genre_id | 누가 · 어느 장르 | 차트 장르 탭, SCR-101 발매 이력, SCR-103 장르별 발매 수 |
| title | 곡명 (기본 자동 생성) | SCR-012, SCR-016 차트 |
| cover_key | 앨범 커버 에셋 | SCR-012, SCR-016 (에셋 C04) |
| filled_sessions | 채운 세션 수 0 ~ 4 | SCR-012 "세션 충족", 해금 조건 |
| score | 전문가 평점 | SCR-012, 차트 인기도 50% |
| revenue | 이 발매 1건의 매출 | SCR-012, 해금 조건, 차트 인기도 50%, 수익 반영 |
| trend_bonus_rate | 트렌드 보너스 | ⏸ 트렌드 보류 중에는 비어 있음 |
| unlock_passed | 해금 조건 통과 여부 | SCR-012 "해금 조건 달성" 도장, SCR-103 해금 달성률 |
| released_at | 발매 시각 | 차트 주간 집계 기준, SCR-103 오늘 발매 수 |

#### unlocked_song · 해금 기록 (FR-009, FR-010)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| agency_id · song_id | 누가 어느 곡을 해금했는지 | (기획사, 곡) 중복 불가 → 보상 씬은 처음 1번만 |
| release_id | 해금을 일으킨 발매 | 어떤 발매로 해금했는지 기록 |
| unlocked_at | 해금 시각 | SCR-014 진열장 순서, 진엔딩 판정 |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| agency · genre · song → production | 누가 어느 장르로 어느 곡을 목표로 만드는지 |
| production · session · artist → production_slot | 어느 슬롯에 누구를 넣었는지 |
| production → release (1 : 0..1) | 제작이 끝나고 [발매]를 눌러야 발매가 생김 |
| release ↔ production (기획사 · 장르까지 묶은 복합 외래키) | 발매의 기획사 · 장르가 제작과 다를 수 없게 DB가 막음 |
| release → unlocked_song (1 : 0..1) | 해금은 특정 발매 1건으로 일어남 |
| release → chart_entry | 차트 순위의 원천 |

### ⑤ 경매

[![⑤ 경매](erd/05-auction.svg)](erd/05-auction.svg)

#### auction_round · 경매 회차 (FR-012)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 회차 번호 | |
| opens_at | 개장 시각 (09 · 14 · 19 · 00시) | SCR-005 "14:00 회차", 닫힘 화면 일정, 허브 FA 시장 LIVE 배지 |
| closes_at | 마감 시각 = 개장 + 10분 | SCR-005 남은 시간, 마감 뒤 입찰 거절 |
| status | SCHEDULED → OPEN → SETTLING → CLOSED | 열림 / 닫힘 화면 전환, 정산 배치 재실행 |

#### auction_lot · 출품 (FR-012)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 출품 번호 | |
| round_id | 회차 | 회차당 3명 |
| artist_id | 출품 아티스트 (소유자 비어 있음) | 카드 내용 (이름 · 숙련도 · 잠재력) |
| start_price | 시작가 | SCR-005 카드 |
| current_price | 현재 최고가 | SCR-005 · SCR-006, 3초마다 갱신 |
| top_bid_id | 현재 최고 입찰 | [내 입찰 중] 표시, 마감 때 낙찰자 결정 |
| winner_agency_id | 낙찰 기획사 | 회차당 1인 1명 낙찰 (UNIQUE), SCR-103 낙찰가 |
| status | OPEN / SOLD / UNSOLD | 카드 상태 |
| version | 수정 횟수 | 동시 입찰 충돌 감지 |

#### bid · 입찰 (FR-012)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 입찰 번호 | 반환 우편의 원인(`mail.source_id`) |
| lot_id · round_id | 어느 출품 · 회차 | 회차가 같이 있어야 "회차당 최고 입찰 1명"을 DB가 막음 |
| agency_id | 입찰한 기획사 | 내 입찰 상태 |
| amount | 입찰가 = 묶인 재화 | HUD 묶인 재화 = TOP 입찰 금액의 합, 반환 금액 |
| status | TOP / OUTBID / WON | [내 입찰 중] · [상회됨] 표시 |
| outbid_at | 상회된 시각 | 🔸 기록용 (화면에는 우편 · 알림 시각을 씀) |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| auction_round → auction_lot (1 : 3) | 회차마다 출품 3명 |
| artist → auction_lot (1 : 0..1) | 서버가 만든 경매 아티스트를 출품 |
| auction_lot → bid (1 : N) · agency → bid | 누가 어느 출품에 얼마를 걸었는지 |
| bid → auction_lot.top_bid_id (0..1) | 현재 최고 입찰을 바로 찾기 위함. 같은 출품의 입찰만 가리킬 수 있음 |
| agency → auction_lot.winner_agency_id | 낙찰자 기록 + 회차당 1인 1명 제약 |

### ⑥ 우편 · 재화 · 아이템

[![⑥ 우편 · 재화 · 아이템](erd/06-mail.svg)](erd/06-mail.svg)

#### mail · 우편 (FR-007, FR-012, FR-015)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 우편 번호 | |
| agency_id | 받는 기획사 | SCR-018, HUD 우편 배지, SCR-027 |
| type | AUCTION_REFUND / ADMIN_GRANT / REWARD | 우편 종류 라벨 |
| title | 제목 | SCR-018 목록 |
| currency_amount | 받을 재화 | [받기] 때 사용 가능 재화에 더함 |
| item_id · item_qty | 받을 아이템 · 수량 | 운영자 아이템 지급 |
| source_type · source_id | 원인 (입찰 · 운영 이력 등) | 같은 원인으로 우편이 두 번 생기지 않음 (UNIQUE) |
| expires_at | 보관 기한 (경매 반환은 없음, 그 외 30일) | SCR-018 남은 기간 |
| claimed_at | 받은 시각 | 한 번만 받기 (비어 있을 때만 수령) |

#### currency_ledger · 재화 이력 (FR-007, NFR-002 · 006)

재화가 바뀔 때마다 1행. 잔액이 왜 이렇게 됐는지 거꾸로 추적할 수 있다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 이력 번호 | |
| agency_id | 기획사 | SCR-101 상세 "재화 변동 이력" |
| delta | 증감 (음수 가능) | SCR-103 재화 발행 · 소모량 |
| balance_after | 처리 후 잔액 | 오류 추적 |
| reason | RELEASE_REVENUE · PRODUCTION_COST · TRAINING_COST · FACILITY_UPGRADE · RECRUIT · BID_HOLD · MAIL_CLAIM · ADMIN_REVOKE | 이력 라벨, 통계 분류 |
| ref_type · ref_id | 원인 테이블 · 행 | 이력에서 원인(발매 · 입찰 · 우편 …)으로 이동 |

#### item · 아이템, item_inventory · 아이템 보유 (FR-007)

| 테이블 · 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| item.id · code · name | 아이템 정의 | SCR-102 지급 대상 목록, 우편 아이템 표시 |
| item.type | 분류 | 🔸 아이템 종류가 정해지면 사용 |
| item_inventory.agency_id · item_id | 누가 어떤 아이템을 | 우편 수령 때 증가, 운영자 회수 때 감소 |
| item_inventory.quantity | 보유 수량 (0 이상) | SCR-101 상세 |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| agency → mail · currency_ledger · item_inventory | 기획사별 우편함, 재화 이력, 아이템 보유 |
| item → mail · item_inventory · admin_audit_log | 우편으로 보내고, 보유하고, 운영자가 지급 · 회수하는 아이템 |

### ⑦ 공통 · 운영

[![⑦ 공통 · 운영](erd/07-ops.svg)](erd/07-ops.svg)

#### notification · 알림 (공통)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 알림 번호 | |
| agency_id | 받는 기획사 | |
| type | 경매 개장 예고 · 개장 · 상회 · 낙찰 · 유찰, 제작 완료, 훈련 완료, 트렌드(⏸) | SCR-017 아이콘 · 문구, 토스트 |
| message | 알림 문구 | SCR-017, 토스트 |
| link_target | 이동할 화면 (예: SCR-018) | SCR-017 [이동], 토스트 터치 |
| read_at | 읽은 시각 | HUD 알림 배지 (안 읽은 수), [모두 읽음] |

SCR-027 돌아온 사이 요약은 `created_at > 마지막 접속`인 알림을 모아 보여 준다.

#### chart_entry · 주간 차트 (FR-013)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| week_start | 주간 시작 | SCR-016 "이번 주" |
| genre_id | 0 = 전체, 그 외 장르 | SCR-016 탭 (0을 쓰려고 장르 외래키는 걸지 않음) |
| rank | 순위 | SCR-016 상위 50위, 전광판 방 Top 3 |
| release_id | 순위에 오른 발매 | 곡명 · 기획사 · 커버 표시 |
| popularity | 인기도 = 평점 50% + 매출 50% | SCR-016 점수 |

#### admin_user · 운영자, admin_audit_log · 운영 이력 (FR-015, NFR-003)

| 테이블 · 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| admin_user.login_id · password_hash | 어드민 로그인 | 게임 계정과 분리된 운영자 계정 |
| admin_user.role | 권한 | 🔸 권한 종류가 정해지면 사용 |
| admin_user.last_login_at | 최근 로그인 | 운영자 관리 |
| admin_audit_log.admin_id · target_agency_id | 누가 누구에게 | SCR-102 이력 표 "운영자 · 대상" |
| admin_audit_log.action | GRANT / REVOKE | 지급 · 회수 구분 |
| admin_audit_log.currency_delta · item_id · item_qty | 얼마나 · 무엇을 | 이력 표 |
| admin_audit_log.reason | 사유 (필수) | 이력 표 "사유" |
| admin_audit_log.before_value · after_value | 처리 전 · 후 값 | 이력 표 "변경 전 · 후" |

#### game_config · 밸런스 설정

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| key · value | 설정 이름 · 값 (숫자 또는 JSON) | 하루 길이(5분), 경매 시간(10분), 우편 보관(30일), 시설 레벨별 비용 · 효과, 잠재력 등급 구간 등. 밸런스 수치를 코드에 넣지 않고 여기서 읽음 |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| agency → notification | 기획사별 알림함 |
| release → chart_entry | 순위는 발매 기록으로 매김 |
| admin_user → admin_audit_log · agency → admin_audit_log | 누가 누구에게 지급 · 회수했는지 남김 (NFR-006) |
| user_account → login_history | 접속은 기획사가 아니라 계정 단위로 셈 |

## 4. 열린 항목

ERD는 지금 구조로 진행하고, 아래는 구현하면서 정한다.

| 구분 | 항목 | 관련 |
| --- | --- | --- |
| 🔸 예비 컬럼 | `user_account.status`(계정 제재), `admin_user.role`(권한), `recruit_candidate.expires_at`(후보 갱신), `bid.outbid_at`, `item.type` | 기능이 정해지면 사용 |
| 쓰임새 미정 | 아이템은 지급 · 회수만 있고 게임 안에서 쓸 곳이 없음 | C3 시간 단축 아이템 결정 |
| 규칙 필요 | 경험치 획득량 · 레벨 기준 · 레벨 보상 | `agency.exp`, 밸런스 문서 |
| 처리 주체 | 제작 · 훈련 완료 알림을 언제 만들지 (배치 / 접속 시) | `notification`, SCR-027 |
| 처리 주체 | 만료된 영입 후보 · 유찰된 경매 아티스트 행 정리 | `artist` |
| 통계 기준 | 재화 발행 · 소모에서 입찰 묶음(BID_HOLD) · 반환 수령을 뺄지 | `currency_ledger`, SCR-103 |
| 기록 의미 | 지급(GRANT)은 우편으로 가므로 `before_value · after_value`를 언제 기준으로 적을지 | `admin_audit_log`, SCR-102 |
| 화면과 차이 | SCR-101 "닉네임" 검색 (닉네임 컬럼 없음 → 기획사명으로 검색) | `agency.name` |
| 화면과 차이 | 전광판 방 "장르별 최고 순위" (전체 최고 순위만 저장) | `agency.best_chart_rank` |
| 서버 검증 | BGM은 해금한 곡만, 제작 대상 곡 · 슬롯 세션은 그 장르의 것만, 슬롯 아티스트는 내 소유만 | 외래키만으로는 막히지 않음 |
