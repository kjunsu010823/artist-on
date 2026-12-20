# ERD 상세

| 항목 | 내용 |
| --- | --- |
| 문서 ID | DATA-ERD |
| 작성자 | A / B |
| 상태 | 초안 |
| 최종 수정일 | 2026-12-16 |

12월 13일 영입·훈련·시설·일감·경매를 반영한 [실행용 스키마](schema.sql)는 테이블 33개였고, 12월 16일 운영 콘솔 테이블 15개를 더해 테이블 48개, 외래키 73개다. 아래 Workbench 모델과 그림은 12월 11일 버전이라 ENT-34 이후 테이블이 없다. 영입 후보와 회차별 결과는 ENT-06·34, 경매 예고와 출품 주력 세션은 ENT-17·18을 참고한다.

음악 타이쿤 데이터 구조의 상세다. 대표 산출물은 저장소 맨 앞의 [ERD.mwb](../../ERD.mwb)(MySQL Workbench 8.0 모델)이다. 테이블 32개, 외래키 51개, MySQL 8.4 (AWS RDS) 기준. 요구사항정의서의 12/11 결정 (D-xx)을 반영했다. Workbench가 그린 화면은 [ERD-workbench.png](erd/ERD-workbench.png)이다. 선을 굵게 그린 전체 ERD는 [ERD.png](erd/ERD.png)(위: 전체 ERD, 아래: 도메인 지도)이고, 같은 그림의 [ERD.svg](erd/ERD.svg)는 내려받아 크롬 · 엣지로 열면 휠로 확대 · 축소, 드래그로 이동하고, 테이블을 누르면 그 테이블의 연결선만 강조된다.

## 0. 한눈에 보기

**도메인 지도**: 7개 영역과 영역 사이 외래키 수

[![도메인 지도](erd/00-domain-map.png)](erd/00-domain-map.svg)

**Workbench 화면 (ERD.mwb)**: 테이블 32개와 외래키 51개. 실선 = 식별 관계, 점선 = 비식별 관계, 선이 겹치는 곳은 넘어가는 표시

[![Workbench ERD](erd/ERD-workbench.png)](erd/ERD-workbench.png)

**전체 ERD (굵은 선)**: 한 테이블에서 나가는 선은 줄기 하나에서 가지로 갈라진다. 색 = 출발한 테이블

[![전체 ERD](erd/ERD.png)](erd/00-full.svg)

상태: ✅ 확정(요구사항·화면정의서의 확정 결정에서 나온 구조) / 🟡 제안(설계 가정, 검토 필요) / ⬜ TBD / ⏸ 보류

이 문서는 [요구사항정의서](../../요구사항정의서.md#fr)와 [화면정의서](../../화면정의서.md)의 확정 결정을 데이터 구조로 옮긴 초안이다. 실제 스키마는 [docs/05-data/schema.sql](schema.sql)(MySQL 8.4 기준, 🟡, 전문은 9장)이고, 그림은 그 스키마에서 `tools/erd`의 `npm run build`로 만든다. 테이블 · 컬럼이 어느 화면에서 쓰이는지는 [8장](#usage)에 있다.

## 1. 설계 원칙

| 원칙 | 내용 | 상태 |
| --- | --- | --- |
| 서버가 기준 | 재화, 숙련도, 경매, 발매 결과는 모두 서버가 계산하고 저장한다. 클라이언트는 표시만 한다 | ✅ |
| 시간은 서버 시각 | 제작·훈련 종료 시각, 경매 개장·마감 시각은 모두 서버 시각(한국 시간)으로 저장한다. 앱을 꺼도 시간이 흐른다 | ✅ |
| 재화 변동은 모두 기록 | 재화가 바뀌는 모든 처리는 재화 변동 이력(ENT-23)에 한 줄을 남긴다 (NFR-002, NFR-006) | ✅ |
| 중복 처리 방지 | 우편 수령, 경매 정산, 해금처럼 한 번만 일어나야 하는 처리는 유니크 제약으로 DB에서 막는다 | ✅ |
| 숨은 값 | 아티스트의 성장 한계 랭크(`artist_skill.limit_rank`)는 저장하지만 응답에는 넣지 않는다. 공개하는 것은 잠재력 등급과, 랭크가 오를 때 "다음 랭크까지 갈 수 있는지"뿐이다 (D-02) | ✅ |
| 마스터 데이터 분리 | 장르, 세션, 해금 곡, 시설 수치처럼 운영자가 정하는 값은 마스터 테이블로 분리해 장르 추가 시 데이터만 늘린다 (NFR-005) | ✅ |

## 2. 전체 관계도

전체 ERD와 도메인 지도는 [0장](#0-한눈에-보기)에, 도메인별로 크게 나눈 그림은 [8장 사용처](#usage)의 각 도메인 첫머리에 있다. 모든 그림은 누르면 원본 SVG가 열린다.

## 3. 엔티티 목록

| ID | 테이블 | 설명 | 관련 FR | 상태 |
| --- | --- | --- | --- | --- |
| ENT-01 | user_account | 로그인 계정 (Google, 게스트) | FR-001 | ✅ |
| ENT-02 | agency | 기획사 (플레이어 1명당 1개). 재화, 레벨, BGM, 진행 상태 | FR-002, FR-007 | ✅ |
| ENT-03 | facility | 시설 3종 (기획실 · 연습실 · 녹음실)의 레벨 | FR-002 | ✅ |
| ENT-04 | artist | 아티스트 개체. 일반 영입·경매 출신 모두 | FR-003, FR-012 | ✅ |
| ENT-05 | artist_skill | 아티스트의 세션별 경험치와 숨은 한계 랭크 | FR-004 | ✅ |
| ENT-06 | recruit_candidate | 기획사별 첫 무료 영입과 일반 영입 후보 | FR-003 | ✅ |
| ENT-07 | session | 세션 마스터 (보컬, 피아노, 스트링, 드럼, 신스패드, 베이스) | FR-005 | ✅ |
| ENT-08 | genre | 장르 마스터 (발라드, R&B, 커밍순) | FR-005 | ✅ |
| ENT-09 | genre_session | 장르별 4세션 구성 | FR-005 | ✅ |
| ENT-10 | song | 장르별 해금 곡 3개 (순서 · 대표곡)와 해금 기준 | FR-009 | ✅ |
| ENT-11 | song_stem | 해금 곡의 세션별 오디오 스템, 소리 2단계 | FR-008 | ✅ |
| ENT-12 | production | 제작 진행 (실시간 로딩바) | FR-006 | ✅ |
| ENT-13 | production_slot | 제작에 투입된 세션별 아티스트 | FR-005, FR-006 | ✅ |
| ENT-14 | release | 발매 기록. 평점, 매출, 해금 판정 결과. 연속 발매 감소와 (보류 중인) 차트의 원천 | FR-006, FR-009 | ✅ |
| ENT-15 | unlocked_song | 기획사가 해금한 곡 | FR-009, FR-010 | ✅ |
| ENT-16 | training | 연습실 훈련 진행 | FR-004 | ✅ |
| ENT-17 | auction_round | 경매 회차 (하루 4회, 10분, 마감 연장) | FR-012 | ✅ |
| ENT-18 | auction_lot | 회차별 출품 아티스트 (회차당 3명) | FR-012 | ✅ |
| ENT-19 | bid | 입찰. 최고 입찰 상태가 곧 묶인 재화, 재입찰은 차액만 | FR-012 | ✅ |
| ENT-20 | mail | 우편함 (경매 반환, 운영자 지급, 보상) | FR-007, FR-012, FR-015 | ✅ |
| ENT-21 | item | 아이템 마스터 | FR-007 | ⬜ 종류 (D-44) |
| ENT-22 | item_inventory | 기획사별 아이템 보유량 | FR-007 | ⬜ |
| ENT-23 | currency_ledger | 재화 변동 이력 | FR-007, NFR-002, NFR-006 | ✅ |
| ENT-24 | notification | 알림함 | FR-018 | ✅ |
| ENT-25 | chart_entry | 주간 차트 집계 결과 | FR-013 | ⏸ 차트 보류 |
| ENT-26 | trend_daily | 일별 장르 발매량과 트렌드 | FR-011 | ⏸ 보류 |
| ENT-27 | admin_user | 운영자 계정과 역할 (조회 전용 · 지급 · 관리자) | FR-015 | ✅ |
| ENT-28 | admin_audit_log | 운영자 지급·회수 이력 | FR-015 | ✅ |
| ENT-29 | game_config | 밸런스 수치 (랭크 기준, 비용, 기준값 등) | NFR-005 | 🟡 |
| ENT-30 | login_history | 날짜별 로그인 기록. 어드민 DAU 통계용 | FR-015 | ✅ |
| ENT-31 | gig | 일감 마스터 (알바 · 행사 대타 · 파트 납품) | FR-016 | ✅ |
| ENT-32 | gig_assignment | 아티스트에게 맡긴 일감과 보수 정산 | FR-016 | ✅ |
| ENT-33 | account_sanction | 계정 제재 기록 (경고 · 기간 정지 · 영구 정지 · 해제) | FR-015 | ✅ |
| ENT-34 | recruit_roll | 첫 무료 영입의 회차별 초기 경험치 | FR-003 | ✅ |
| ENT-35 | ops_setting | 점검 모드와 기능 잠금 | FR-015 | ✅ |
| ENT-36 | ops_minute | 서버별 1분 성능 기록 (60일 보관) | FR-015 | ✅ |
| ENT-37 | ops_alert_rule | 경보 규칙 | FR-015 | ✅ |
| ENT-38 | ops_incident | 규칙이 연 인시던트 | FR-015 | ✅ |
| ENT-39 | ops_incident_note | 인시던트 대응 기록 | FR-015 | ✅ |
| ENT-40 | balance_patch | 밸런스 패치의 상태 · 검토 · 예약 · 롤백 | FR-015 | ✅ |
| ENT-41 | balance_patch_change | 패치가 바꾸는 값 (전 · 후) | FR-015 | ✅ |
| ENT-42 | ops_campaign | 조건에 맞는 유저 전체에게 보내는 우편 · 공지 | FR-015 | ✅ |
| ENT-43 | ops_campaign_target | 발송 대상과 보냄 여부 | FR-015 | ✅ |
| ENT-44 | ops_risk_case | 이상 행위 검토 건 | FR-015 | ✅ |
| ENT-45 | ops_audit | 운영자 조작 기록 (해시 체인) | FR-015 | ✅ |
| ENT-46 | ops_audit_head | 해시 체인의 끝 (1행) | FR-015 | ✅ |
| ENT-47 | play_session | 앱을 켜서 끌 때까지의 플레이 한 번 | FR-015 | ✅ |
| ENT-48 | play_event | 세션 안의 화면 · 버튼 · 실패 · 예외 · fps (30일 보관) | FR-015 | ✅ |
| ENT-49 | ops_traffic | 기능 · 앱 버전 · 응답 코드별 1분 요청 기록 (60일 보관) | FR-015 | ✅ |
| ENT-50 | ai_usage | AI 매니저의 기획사 · 날짜별 질문 수와 비용 | FR-021 | ✅ |
| ENT-51 | ai_feedback | AI 매니저 답변 평가 (좋아요 · 아쉬워요) | FR-021 | ✅ |

## 4. 엔티티 상세

타입 표기: `BIGINT`, `INT`, `VARCHAR(n)`, `BOOLEAN`, `TIMESTAMP`. 상태값은 `VARCHAR`에 아래 적은 코드만 넣는다. 모든 테이블에 `created_at`이 있고 표에서는 생략한다.

### ENT-01 user_account

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| provider | VARCHAR(20) | NOT NULL | `GOOGLE`, `GUEST` |
| provider_uid | VARCHAR(255) | NOT NULL | Google 계정 식별자 또는 게스트 기기 토큰 |
| status | VARCHAR(20) | NOT NULL | `ACTIVE`, `SUSPENDED`(기간 정지), `BANNED`(영구 정지). 제재 기록은 ENT-33 |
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
| name | VARCHAR(12) | NOT NULL, UNIQUE, CHECK 2~12자 | 기획사 이름 (2~12자). 중복 불가, 금칙어는 서버에서 검사 |
| level | INT | NOT NULL | 기획사 레벨 |
| exp | INT | NOT NULL | 기획사 경험치 |
| currency | BIGINT | NOT NULL, CHECK ≥ 0 | **사용 가능 재화**. 경매에 묶인 재화는 포함하지 않는다 |
| current_bgm_song_id | BIGINT | FK → song, NULL | 현재 BGM. NULL이면 기본 테마 |
| game_started_at | TIMESTAMP | NOT NULL | 게임을 시작한 시각. 게임 날짜는 없다 (D-20) |
| tutorial_done_at | TIMESTAMP | | 첫 발매로 튜토리얼을 완료한 시각 |
| tutorial_skipped_at | TIMESTAMP | | 첫 발매 안내를 건너뛴 시각 |
| true_ending_at | TIMESTAMP | | 진엔딩 달성 시각 (모든 곡 해금) |
| best_chart_rank | INT | NULL | 내 발매곡의 역대 최고 순위 (전체 차트). 진엔딩 화면의 "최고 순위"에 사용 |
| version | INT | NOT NULL | 낙관적 잠금용. 재화를 바꿀 때마다 1 증가 |
| sfx_volume · bgm_volume | TINYINT | NOT NULL, 0~100 | 설정 화면의 볼륨. 서버에 저장해 다음 접속에도 유지 (FR-020) |

- 경매 화면의 묶인 재화는 `bid.status = 'TOP'`인 입찰 금액으로 계산한다. 최고 입찰 중인 기획사는 영입 정원 한 자리를 예약한다.
- 기획사 이름은 바꿀 수 없다 (D-54). 금칙어 목록은 미정.

### ENT-03 facility

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| type | VARCHAR(20) | NOT NULL | `OFFICE` 기획실(정원), `STUDIO` 녹음실(제작 시간 · 부스), `PRACTICE` 연습실(훈련 효율 · 좌석). 대기실은 레벨이 없어 행이 없다 |
| level | INT | NOT NULL | |

- `UNIQUE (agency_id, type)`. 기획사 생성 시 3행을 함께 만든다.
- 레벨별 효과와 비용은 `game_config`에서 읽는다 (가안: docs/02-game-design/economy.md).
- 연습석 · 녹음 부스 수는 레벨로 정하고, 진행 중인 `training` · `production` · 부스를 쓰는 `gig_assignment` 수로 자리가 남았는지 검사한다.

### ENT-04 artist

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| owner_agency_id | BIGINT | FK, NULL | 소유 기획사. 영입 후보나 경매 출품 중이면 NULL |
| name | VARCHAR(100) | NOT NULL | |
| illustration_key | VARCHAR(100) | | 카드 일러스트 에셋 키 |
| origin | VARCHAR(20) | NOT NULL | `RECRUIT`(일반 영입), `AUCTION`(스토브리그) |
| potential_grade | CHAR(1) | NOT NULL, CHECK IN ('S','A','B','C') | 잠재력 등급 (**공개**). 생성할 때 세션별 `limit_rank` 분포로 정한다 |
| status | VARCHAR(20) | NOT NULL | `IDLE`(대기실), `TRAINING`, `PRODUCING`, `ON_GIG`(일감), `DISCARDED`(유찰로 폐기, D-36) |

- 아티스트는 마스터가 아니라 **개체**다. 같은 이름이라도 숙련도와 한계가 다를 수 있다.
- `status`는 훈련 · 제작 · 일감 중복 투입을 막는 데 쓴다. 한 아티스트는 셋 중 하나만 한다. 투입할 때 `UPDATE ... SET status = 'PRODUCING' WHERE id = ? AND status = 'IDLE'`처럼 조건부로 바꿔서, 영향받은 행이 0이면 거절한다.

### ENT-05 artist_skill

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| artist_id | BIGINT | PK, FK | |
| session_id | BIGINT | PK, FK | 6개 세션 전부에 대해 행이 있다 |
| exp | INT | NOT NULL, CHECK ≥ 0 | 누적 경험치 (공개, 화면에 경험치로 표시). 랭크는 `game_config`의 기준으로 계산: 입문 0 · 실무 120 · 숙련 480 · 전문 1,200 (가안) |
| limit_rank | TINYINT | NOT NULL, 0~3 | 성장 한계 랭크 (**비공개**). 0 입문 ~ 3 전문 |

- 아티스트 1명당 6행이다. 여러 세션이 고르게 높은 아티스트와 한 세션에 특화된 아티스트를 모두 표현할 수 있다.
- 경험치는 한계 랭크의 끝을 넘지 않는다. 한계 랭크에 닿으면 연습실에 "더 이상 성장하지 않습니다"를 보여 준다.
- 랭크가 오를 때 서버는 "다음 랭크까지 갈 수 있는지"(`rank < limit_rank`)만 응답에 넣는다. `limit_rank` 값 자체는 보내지 않는다 (D-02).
- 일반 영입과 경매의 등급별 한계 랭크 분포는 [경제 설계 D-33](../02-game-design/economy.md)에 따른다.
- `artist.potential_grade`는 아티스트를 만들 때 한계 랭크 분포로 한 번 정해 저장한다.

### ENT-06 recruit_candidate

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | 후보를 받은 기획사 |
| artist_id | BIGINT | FK, UNIQUE | 후보 아티스트 (소유자 NULL 상태) |
| cost | BIGINT | NOT NULL | 영입 비용 |
| required_level | INT | NOT NULL | 필요 기획사 레벨. 미충족이면 카드 잠금 |
| status | VARCHAR(16) | NOT NULL | `FIRST_OPEN`, `OPEN`, `RECRUITED`, `EXPIRED` |
| selected_roll | SMALLINT UNSIGNED | NULL | 일반 후보는 NULL, 첫 무료 후보는 선택 전 0, 확정 후 선택한 회차 |
| first_agency_id | BIGINT | GENERATED, UNIQUE | 첫 영입 후보일 때만 기획사 번호를 저장해 중복 지급 방지 |
| board_id | BIGINT | NULL | 일반 후보 3명이 공유하는 번호. 첫 무료 영입에는 쓰지 않는다 |
| expires_at | TIMESTAMP | NULL | 일반 후보 묶음의 교체 시각. 발급 시 서버 시각에서 30분 뒤 |

- 같은 기획사의 후보 조회·즉시 교체·계약은 `agency` 행을 잠근 뒤 처리한다. 일반 후보 묶음은 첫 번째로 생성한 아티스트 번호를 식별값으로 사용한다. 기획사별로 가장 큰 묶음 번호의 유효 기간만 인정한다.
- 후보 목록을 열 때 만료됐다면 무료로 새로 발급한다. 유효 기간 중 즉시 교체는 재화 50을 받는다. 교체할 때 미계약·미소유 후보와 해당 아티스트·숙련도만 정리하고, 계약한 후보와 그때의 가격을 보존한다.
- 계약 직전에 서버가 기획사 레벨, 정원과 실제 보유 인원에 따른 가격을 다시 확인한다. 정원에서 보유 인원과 경매 예약 수를 뺀 자리가 있어야 한다. 확인한 가격과 다르면 차감하지 않는다. 재화 차감과 소유권 부여는 한 트랜잭션에서 처리한다.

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
| unlock_order | TINYINT | NOT NULL, 1~3 | 장르 안 해금 순서. 뒤의 곡일수록 해금 기준이 높다 (D-41) |
| is_flagship | BOOLEAN | NOT NULL | 대표곡 (완성 길이). 나머지 두 곡은 짧은 곡 |
| title | VARCHAR(150) | NOT NULL | 발매 이름으로도 그대로 쓴다 (D-43) |
| required_score | INT | NOT NULL | 해금 기준 평점 (가안 66 · 78 · 90) |
| required_revenue | BIGINT | NOT NULL | 해금 기준 매출, 발매 1건 기준 (가안 650 · 900 · 1,050) |
| full_mix_key | VARCHAR(100) | NOT NULL | 완성 음원 (전체 세션 믹스) |
| reward_video_key | VARCHAR(255) | NULL | 해금 보상 영상. 지금은 「불 꺼진 방」만, 나머지는 NULL이고 간단한 픽셀 연출 (D-46) |
| bpm | DECIMAL(5,2) | NOT NULL, 기본 90, 30~300 | 4/4 템포. 세션을 마디에 맞춰 켜고 끈다 (NFR-007) |
| first_beat_ms | SMALLINT | NOT NULL, 기본 0 | 스템에서 첫 마디가 시작하는 위치 (ms) |

- `UNIQUE (genre_id, unlock_order)`
- 제작 대상 곡은 "그 장르에서 아직 해금하지 않은 가장 앞 순서의 곡"이다. 해금은 순서대로만 일어난다. 모두 해금했으면 대표곡을 다시 쓴다.
- 대표곡: 발라드 「그대 눈에 눈이 와요」, R&B 「불 꺼진 방」.

### ENT-11 song_stem (마스터)

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| song_id | BIGINT | PK, FK | |
| session_id | BIGINT | PK, FK | 해당 장르의 4세션만 |
| sound_level | TINYINT | PK, 1~2 | 1 서툰 연주 (입문 · 실무), 2 능숙한 연주 (숙련 · 전문) (D-42). 12/18부터 2만 쓴다 |
| audio_key | VARCHAR(100) | NOT NULL | 세션별 OGG 스템 |

- 곡마다 4세션 × 2단계 = 8행. 6곡이면 48행.
- 슬롯 보드는 담당자 랭크에 맞는 단계의 스템 4개를 동시에 반복 재생하고, 빈 슬롯의 스템만 음소거한다.

### ENT-12 production

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| genre_id | BIGINT | FK | |
| target_song_id | BIGINT | FK → song | 제작 중 BGM으로 깔리는 해금 대상 곡 |
| status | VARCHAR(20) | NOT NULL | `IN_PROGRESS` → `DONE` → `RELEASED`. 진행 중 취소는 `CANCELLED` (제작비 50% 환불, D-11) |
| cost | BIGINT | NOT NULL | 제작 비용 (시작 시 차감) |
| started_at | TIMESTAMP | NOT NULL | |
| ends_at | TIMESTAMP | NOT NULL | 녹음실 레벨을 반영한 종료 시각 |

- **동시 제작 1건:** `status IN ('IN_PROGRESS', 'DONE')`인 행은 기획사당 1개만 허용한다 (부분 유니크 인덱스, 6장 참고).
- 서버 작업이 15초마다 `ends_at ≤ 현재 시각`인 제작을 `DONE`으로 바꾸고 알림을 남긴다 (부스가 풀린다). 발매 API가 호출될 때 `RELEASED`로 바꾼다.

### ENT-13 production_slot

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| production_id | BIGINT | PK, FK | |
| session_id | BIGINT | PK, FK | 해당 장르의 세션만 허용 |
| artist_id | BIGINT | FK | |
| rank_snapshot | TINYINT | NOT NULL, 0~3 | 제작을 시작할 때 담당자 랭크. 평점 보정과 스템 단계에 쓴다 |

- **1발매 1세션:** `UNIQUE (production_id, artist_id)`로 같은 아티스트가 두 슬롯에 들어가는 것을 막는다.
- 빈 슬롯은 행이 없는 것으로 표현한다. 채운 세션 수 = 행 개수.

### ENT-14 release

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| production_id | BIGINT | FK, UNIQUE | 제작 1건당 발매 1건 |
| agency_id | BIGINT | FK | |
| genre_id | BIGINT | FK | 연속 발매 감소 계산, (보류 중인) 차트 장르 탭 |
| cover_key | VARCHAR(100) | NOT NULL | 앨범 커버 에셋 키 (장르별 커버 프리셋 중 하나) |
| filled_sessions | INT | NOT NULL, 0~4 | |
| score | INT | NOT NULL | 평점 = 채운 파트마다 기본 점수 + 담당자 랭크 보정 (D-12) |
| revenue | BIGINT | NOT NULL | 매출 = 평점 × 기획사 레벨 배율 × 연속 발매 감소 (D-13). 이 발매 1건의 값 |
| streak_penalty_percent | TINYINT UNSIGNED | NOT NULL, 기본 0 | 발매 당시 적용된 연속 발매 감소율 (0 · 10 · 20 · 30). AI 매니저가 "왜 매출이 적어?"를 다시 계산하지 않고 이 값으로 설명한다 (FR-021) |
| unlock_passed | BOOLEAN | NOT NULL | 4세션 충족 + 평점 기준 + 매출 기준을 모두 통과했는지 |
| released_at | TIMESTAMP | NOT NULL | 차트 주간 집계 기준 |

- 해금 판정에 쓴 기준값은 `song`에서 읽고, 판정 결과만 저장한다.
- 발매 이름은 따로 저장하지 않는다. `production.target_song_id`의 곡 제목을 그대로 쓴다 (D-43).
- 연속 발매 감소: 최근 일정 시간 안의 같은 기획사 · 같은 장르 발매 수를 `released_at`으로 센다.
- 이 테이블이 "유저 발매 로그"다. (보류 중인) 차트와 트렌드 집계도 여기서 출발한다.

### ENT-15 unlocked_song

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| agency_id | BIGINT | PK, FK | |
| song_id | BIGINT | PK, FK | |
| release_id | BIGINT | FK, UNIQUE | 해금을 일으킨 발매 |
| unlocked_at | TIMESTAMP | NOT NULL | |

- **보상 씬 최초 1회:** PK가 (기획사, 곡)이라 같은 곡은 두 번 해금되지 않는다. INSERT가 중복으로 실패하면 결과 카드에 "해금 완료" 배지만 보여준다.
- 진엔딩 판정: 출시 장르의 곡 3개를 모두 해금하면 `agency.true_ending_at`을 채운다 (D-45). 진엔딩 내용은 아직 '커밍순'.

### ENT-16 training

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| artist_id | BIGINT | FK | |
| session_id | BIGINT | FK | 훈련할 세션 |
| before_exp | INT | NOT NULL | 시작할 때 경험치 |
| exp_gain | INT | NOT NULL | 시작할 때 연습실 효율을 곱해 정한 경험치 (가안 +80) |
| after_exp | INT | NULL | 완료 처리 때 `min(before + exp_gain, 한계 랭크의 끝)`으로 채움 |
| cost | BIGINT | NOT NULL | |
| started_at | TIMESTAMP | NOT NULL | |
| ends_at | TIMESTAMP | NOT NULL | |
| status | VARCHAR(20) | NOT NULL | `IN_PROGRESS`, `COMPLETED` |

- 아티스트당 진행 중 훈련은 1건(부분 유니크). 기획사 동시 훈련 수는 연습실 레벨의 좌석 수를 넘지 않게 서버에서 검사한다(기획사는 아티스트 소유자로 찾는다).
- `idx_training_due(status, ends_at)`로 완료 시각이 지난 훈련을 찾는다. 기획사 단위로 잠그고 한 번만 정산한다.
- 완료 처리 시 `artist_skill.exp = after_exp`로 바꾸고, 랭크가 올랐으면 다음 랭크 가능 여부와 함께 알림을 만든다.

### ENT-17 auction_round

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| opens_at | TIMESTAMP | UNIQUE | 09:00 / 14:00 / 19:00 / 00:00 (한국 시간) |
| closes_at | TIMESTAMP | NOT NULL | `opens_at + 10분 + 30초 × extend_count` |
| extend_count | TINYINT | NOT NULL, 0~5 | 회차 전체를 30초씩 연장한 횟수 (D-38) |
| status | VARCHAR(16) | NOT NULL | `SCHEDULED` → `OPEN` → `SETTLING` → `CLOSED` |
| notice_sent_at | TIMESTAMP | NULL | 개장 5분 전부터 예고를 처음 발행한 시각 |

- 기본 3초 주기의 배치와 경매 API가 회차를 갱신한다. 개장 중 서버가 시작되면 현재 회차를 만들고 다음 회차도 준비한다. 닫힌 화면에서 미리 본 `SCHEDULED` 출품이 그대로 개장한다.
- `idx_auction_round_status_open(status, opens_at)`으로 처리할 회차를 조회한다. 예고와 개장 시 회차를 잠그고 상태를 다시 확인해 중복 발행을 막는다.

### ENT-18 auction_lot

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| round_id | BIGINT | FK | |
| artist_id | BIGINT | FK, UNIQUE | 출품 아티스트 (`origin = AUCTION`, 낙찰 전 소유자 NULL) |
| main_session_id | BIGINT | FK → session, NOT NULL | 출품 시점의 주력 세션. 낙찰 후 다른 세션을 훈련해도 유지한다. |
| start_price | BIGINT | NOT NULL | 최초 입찰 최저가 S 1,500 · A 900 · B 500 |
| current_price | BIGINT | NOT NULL | 현재 최고가. 입찰이 없으면 시작가 |
| top_bid_id | BIGINT | FK → bid, NULL | 현재 최고 입찰 |
| winner_agency_id | BIGINT | FK, NULL | 낙찰 기획사 |
| status | VARCHAR(16) | NOT NULL | `OPEN`, `SOLD`, `UNSOLD` |
| version | INT | NOT NULL | 동시 입찰 충돌 감지 |

- 회차마다 주력 세션이 겹치지 않도록 3명을 만든다. S 20%·A 50%·B 30%이며 주력 랭크는 S 숙련, A·B 실무다. 비공개 성장 한계는 `artist_skill`에만 보관한다.
- 입찰이 없으면 `UNSOLD`로 끝나고 아티스트는 `DISCARDED`로 폐기한다 (D-36).
- `UNIQUE (round_id, winner_agency_id)`: 회차당 1인 1명 낙찰을 DB에서도 보장한다 (NULL은 중복 허용).

### ENT-19 bid

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| lot_id | BIGINT | FK | |
| round_id | BIGINT | FK | 규칙 검사용으로 회차를 함께 저장 |
| agency_id | BIGINT | FK | |
| amount | BIGINT | NOT NULL | 입찰가 = 묶인 재화 합계 |
| raised_at | TIMESTAMP | | 같은 출품에 다시 입찰해 금액을 올린 마지막 시각 |
| status | VARCHAR(16) | NOT NULL | `TOP`(최고가·재화 묶임), `OUTBID`(상회됨·우편 반환), `WON`(낙찰·재화 소진) |
| outbid_at | TIMESTAMP | NULL | 다른 입찰자가 상회해 최고 입찰에서 내려온 시각 |
| top_slot | TINYINT | GENERATED | `TOP`이면 1, 아니면 NULL |

- `UNIQUE(round_id, agency_id, top_slot)`과 `UNIQUE(lot_id, top_slot)`이 회차·기획사별 및 출품별 최고 입찰을 한 건으로 제한한다.
- **재입찰은 차액만 (D-35):** 내가 최고가인 출품에 다시 입찰하면 새 행을 만들지 않고 같은 `TOP` 행의 `amount`를 올리며, 차액만 재화에서 더 묶는다.
- 다른 기획사가 상회하면 기존 `TOP`이 `OUTBID`로 바뀌어 정원 예약도 즉시 해제된다.

### ENT-20 mail

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| type | VARCHAR(32) | NOT NULL | `AUCTION_REFUND`, `ADMIN_GRANT`, `REWARD` |
| title | VARCHAR(200) | NOT NULL | 경매 반환 우편의 제목은 “경매 입찰금 반환” |
| currency_amount | BIGINT | NOT NULL | |
| item_id | BIGINT | FK, NULL | 아이템 지급 시 |
| item_qty | INT | NOT NULL | 재화만 지급할 때 0 |
| source_type | VARCHAR(40) | NOT NULL | `BID`, `ADMIN_AUDIT` 등 |
| source_id | BIGINT | NOT NULL | 원인 행 id |
| expires_at | TIMESTAMP | NULL | 경매 반환은 NULL(기한 없음), 그 외 30일 |
| claimed_at | TIMESTAMP | NULL | 받은 시각 |

- `UNIQUE (source_type, source_id)`: 같은 입찰에 대해 반환 우편이 두 번 만들어지지 않는다.
- 경매 반환금은 `claimed_at`이 비어 있을 때만 수령할 수 있다. 수령 시각과 원장 기록을 같은 트랜잭션에 남긴다 (NFR-002).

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
| `RECRUIT_COST` | 일반 영입 계약금. 참조값은 `recruit_candidate`와 후보 번호 |
| `RECRUIT_REFRESH` | 후보 즉시 교체. 참조값은 `recruit_board`와 교체 전 묶음 번호 |
| `BID_HOLD` | 입찰 (재화 묶음) |
| `MAIL_CLAIM` | 우편 수령 (경매 반환, 운영자 지급 포함) |
| `ADMIN_REVOKE` | 운영자 회수 (즉시 차감) |
| `GIG_PAY` | 일감 보수 |

- 낙찰 시에는 이미 `BID_HOLD`로 빠진 재화가 소진되는 것이므로 추가 기록이 없다.

### ENT-24 notification

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| type | VARCHAR(64) | NOT NULL | `AUCTION_NOTICE`, `AUCTION_OPEN`, `AUCTION_OUTBID`, `AUCTION_WON`, `AUCTION_UNSOLD`, `PRODUCTION_DONE`, `TRAINING_DONE`, `GIG_DONE`, `RANK_UP`, `TREND_CHANGED`(⏸) |
| message | VARCHAR(500) | NOT NULL | |
| link_target | VARCHAR(255) | NULL | 이동할 화면. 경매 알림은 `Auction`이다. |
| read_at | TIMESTAMP | | |

- 복귀 요약(SCR-027)에는 마지막 접속 뒤의 상회·낙찰·유찰 알림과 지금 수령 가능한 우편 수를 표시한다. 개장 예고·개장은 요약에서 제외한다. 수령 기한이 없는 경매 반환 우편은 수령 전까지 계속 센다.
- 앱 밖 푸시는 다음 범위로 미뤘으므로(2026-11-30) 푸시 토큰 테이블은 두지 않는다.
- 개장 예고·개장·유찰은 각 이벤트가 발생할 때 회차당 기획사별 한 건을 만든다. 상회와 낙찰은 해당 입찰자의 기획사에만 알린다.

### ENT-25 chart_entry (⏸ 차트 보류, D-05)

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
| admin_user | id, login_id (UNIQUE), password_hash, role, enabled, last_login_at | 게임 계정과 분리된 운영자 계정 (NFR-003). `enabled`를 끄면 이미 발급한 토큰도 다음 요청부터 401이다. role: `VIEWER` 조회 전용, `OPERATOR` 지급 · 회수 · 제재 · 점검 · 패치 · 우편, `ADMIN` 운영자 계정 관리 (D-53) |
| admin_audit_log | id, admin_id, target_agency_id, action(`GRANT`, `REVOKE`), currency_delta, item_id, item_qty, reason(필수), before_value, after_value | 지급·회수 이력. 지급은 이 행을 원인으로 우편을 만든다 |

### ENT-29 game_config (🟡)

| 컬럼 | 타입 | 설명 |
| --- | --- | --- |
| key | VARCHAR(100) PK | `artist.rank.exp`, `auction.duration.seconds`, `auction.extend.seconds`, `mail.expire.days` 등 |
| value | VARCHAR(1024) | 설정별 숫자·문자열·쉼표로 구분한 목록 등 |

- 밸런스 수치를 코드에 넣지 않고 여기서 읽는다. 실제 값은 [밸런스 문서](../02-game-design/economy.md)에서 정한다.

경매 기본값은 `V20261213_2210__auction.sql`에서 등록한다. 시간과 연장 횟수를 바꿀 때는 `auction_round`의 `CHECK` 제약과 함께 검토한다. `V20261213_2220__auction_session.sql`은 기존 출품의 최고 경험치 세션(동률이면 세션 번호가 작은 쪽)을 `main_session_id`에 채운 뒤 필수 외래키로 지정한다.

| 경매 설정 | 기본값 |
| --- | --- |
| `auction.hours` · `auction.duration.seconds` · `auction.notice.seconds` | 한국 시간 `0,9,14,19` · 진행 600초 · 예고 300초 전 |
| `auction.grade.weights` · `auction.start.S` · `auction.start.A` · `auction.start.B` | S·A·B 비율 `20,50,30` · 시작가 1,500 · 900 · 500 |
| `auction.bid.min` · `auction.bid.percent` | 최소 인상액 50 · 인상률 5% |
| `auction.extend.window.seconds` · `auction.extend.seconds` · `auction.extend.max` | 마지막 30초 · 30초 연장 · 최대 5번 |

### ENT-30 login_history

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| user_id | BIGINT | FK | |
| login_date | DATE | NOT NULL | 서버 기준(한국 시간) 날짜 |
| first_login_at | TIMESTAMP | NOT NULL | 그날 첫 로그인 시각 |

- `UNIQUE (user_id, login_date)`: 하루에 한 행만 남긴다. 그날 첫 로그인 때 INSERT하고, 이미 있으면 무시한다.
- 일일 활성 유저(DAU) = 해당 날짜의 행 수. 신규 가입 수는 `user_account.created_at`으로 센다.

### ENT-31 gig (마스터)

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| code | VARCHAR(40) | UNIQUE | |
| kind | VARCHAR(16) | NOT NULL | `PART_TIME` 알바, `EVENT` 행사 대타, `DELIVERY` 파트 납품 |
| name | VARCHAR(100) | NOT NULL | 화면 표시 이름 |
| session_id | BIGINT | FK, NULL | 요구 세션. 알바만 NULL |
| required_rank | TINYINT | NOT NULL, 0~3 | 그 세션의 최소 랭크. 자격은 그 세션의 랭크로만 판단한다 |
| minutes | INT | NOT NULL | 걸리는 시간 |
| pay | BIGINT | NOT NULL | 보수 |
| exp_gain | INT | NOT NULL | 그 세션에 주는 경험치 |
| uses_booth | BOOLEAN | NOT NULL | 파트 납품은 녹음 부스를 쓴다 |

- 가안: 알바 10분 · 80, 행사 대타 (실무) 20분 · 260, 파트 납품 (입문) 15분 · 150, 상위 납품 (숙련) 25분 · 480.

### ENT-32 gig_assignment

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| agency_id | BIGINT | FK | |
| artist_id | BIGINT | FK | 맡은 아티스트 |
| gig_id | BIGINT | FK | |
| pay | BIGINT | NOT NULL | 배정할 때의 보수 (나중에 마스터 값이 바뀌어도 그대로) |
| exp_gain · agency_exp | INT | NOT NULL | 배정 시 확정된 세션·기획사 경험치 |
| awarded_exp | INT | NULL | 정산 시 성장 한도를 반영한 실제 세션 경험치 증가량 |
| before_rank · after_rank | TINYINT | NULL | 정산 전후의 세션 랭크. 세션이 없는 알바는 모두 0 |
| started_at · ends_at | TIMESTAMP | NOT NULL | |
| status | VARCHAR(16) | NOT NULL | `IN_PROGRESS` → `DONE` |
| paid_at | TIMESTAMP | NULL | 보수를 준 시각. 완료 처리에서 한 번만 채운다 |
| active_artist_id | BIGINT | 생성 컬럼, UNIQUE | 진행 중이면 artist_id, 아니면 NULL. 아티스트당 진행 중 일감 1건 |

- 보수 지급은 `UPDATE ... SET status = 'DONE', paid_at = now() WHERE id = ? AND paid_at IS NULL`로 한 번만 하고, 영향받은 행이 1일 때만 재화를 더한다.
- 부스를 쓰는 일감은 진행 중인 제작 · 납품 수가 부스 수보다 적을 때만 시작한다 (먼저 시작한 쪽이 쓴다, D-22).

### ENT-33 account_sanction

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| id | BIGINT | PK | |
| user_id | BIGINT | FK | 제재 대상 계정 |
| admin_id | BIGINT | FK | 처리한 운영자 (`OPERATOR` 이상) |
| kind | VARCHAR(16) | NOT NULL | `WARNING` 경고, `SUSPEND` 기간 정지, `BAN` 영구 정지, `LIFT` 해제 |
| reason | VARCHAR(500) | NOT NULL | 사유 (빈 값 불가) |
| starts_at | TIMESTAMP | NOT NULL | |
| ends_at | TIMESTAMP | NULL | 기간 정지만 값이 있다 |

- 제재를 기록하면서 `user_account.status`를 함께 바꾼다 (`SUSPEND` → `SUSPENDED`, `BAN` → `BANNED`, `LIFT` → `ACTIVE`). 기간 정지가 끝나면 로그인할 때 `ACTIVE`로 되돌린다.
- 탈퇴 기능은 없다 (D-52).

### ENT-34 recruit_roll

| 컬럼 | 타입 | 제약 | 설명 |
| --- | --- | --- | --- |
| candidate_id | BIGINT | PK, FK | 첫 영입 후보 |
| roll_number | SMALLINT UNSIGNED | PK | 처음은 1번, 재굴림마다 1씩 증가 |
| session_id | BIGINT | PK, FK | 한 회차에 세션 6개 |
| exp | INT | NOT NULL | 해당 회차와 세션의 초기 경험치 |
| created_at | TIMESTAMP | NOT NULL | 결과 생성 시각 |

첫 영입을 확정하면 선택한 회차의 경험치를 `artist_skill`에 적용하고 소유 기획사를 기록한다. 영입 시점의 결과는 보존한다. 재굴림 중 `artist_skill.limit_rank`는 그대로 유지하며 응답에는 포함하지 않는다.

### ENT-35 ~ 49 운영 콘솔

설계 이유와 화면은 [운영 콘솔 설계](../07-tech/ops-console.md), 요청 형식은 [운영자 API](../06-api/admin-api.md)에 있다. 게임 기능의 코드는 이 테이블을 읽거나 쓰지 않는다. 다만 `ops` 패키지의 요청 관문이 `ops_setting`을 5초마다 읽어 점검과 잠금을 적용한다.

| 테이블 | 주요 컬럼 | 설명 |
| --- | --- | --- |
| ops_setting | key (PK), value (JSON), updated_by | `maintenance`와 `locks` 두 행 |
| ops_minute | (minute_at, instance) PK, 요청 · 오류 수, p50 · p95 · p99, sql_count, online, heap_mb, cpu, db_active | 긴 기간의 그래프. 지난달과 비교하려고 60일 동안 둔다 |
| ops_alert_rule | metric, comparator(`GT`, `LT`), threshold, for_seconds, severity(`INFO`, `WARN`, `CRIT`), enabled | 기본 규칙 12개는 마이그레이션이 넣는다 |
| ops_incident | rule_id, status(`OPEN`, `ACK`, `RESOLVED`), opened_value, peak_value, open_rule_id (생성 컬럼, UNIQUE) | 규칙 하나에 열린 인시던트는 하나뿐이다 |
| ops_incident_note | incident_id, admin_id (NULL = 자동), body | 발생 · 확인 · 종료와 사람이 남긴 기록 |
| balance_patch | status(`DRAFT`, `REVIEW`, `REJECTED`, `SCHEDULED`, `APPLIED`, `ROLLED_BACK`, `FAILED`, `CANCELLED`), author_id, reviewer_id, apply_at, rollback_of, forecast (JSON), failure | `forecast`는 검토 요청 때 본 시뮬레이션 결과 |
| balance_patch_change | (patch_id, target) PK, old_value, new_value | `target`은 `config:<key>`, `song:<id>:<column>`, `gig:<id>:<column>`. 적용할 때 `old_value`가 지금 값과 다르면 패치 전체를 멈춘다 |
| ops_campaign | kind(`MAIL`, `NOTICE`), currency_amount, item_id, item_qty, segment (JSON), reason, status, send_at, target_count, sent_count | 발송을 시작할 때 대상 명단을 확정한다 |
| ops_campaign_target | (campaign_id, agency_id) UNIQUE, sent | 이 행의 번호가 우편의 `source_id`라서 서버가 중간에 꺼져도 두 번 보내지 않는다 |
| ops_risk_case | user_id, kind, score, evidence (JSON), hits, status(`OPEN`, `DISMISSED`, `SANCTIONED`), open_user_id (생성 컬럼) | 같은 유저 · 같은 종류의 열린 건은 하나이고 다시 걸리면 `hits`가 늘어난다 |
| ops_audit | id, at, admin_id (NULL = 예약 작업), action, target_type, target_id, summary, detail, prev_hash, hash | `hash = SHA-256(앞 행의 hash + 이 행)`. 옛 행을 고치거나 지우면 검증에서 드러난다 |
| ops_audit_head | one = 1 (PK), last_id, last_hash | 이 행을 잠그고 기록하므로 번호가 비지 않고 순서가 하나다 |
| play_session | client_key (UNIQUE), user_id, platform, app_version, device, os, started_at, last_at, play_ms, foreground, screen, last_seq, crashed | `last_seq`보다 작은 번호로 다시 온 사건은 버린다. `crashed`는 앞에 떠 있다가 종료 신호 없이 끊긴 세션이다 |
| play_event | (session_id, seq) PK, at, kind, name, prev, ms, value, extra, detail | 숫자 칸의 뜻은 `kind`마다 다르다. 아래 스키마의 주석에 있다 |
| ops_traffic | (dim, minute_at, instance, name) PK, requests, client_errors, server_errors, p95_ms, bytes_in, bytes_out | `dim`은 `CHANNEL`, `CLIENT`, `STATUS`. 같은 요청을 세 방향으로 한 번씩 센다 |

재화 지급 · 회수는 지금도 ENT-28 `admin_audit_log`에 전 · 후 잔액을 남기고, 같은 트랜잭션에서 `ops_audit`에도 한 줄을 쓴다. 시간 범위 조회를 위해 `currency_ledger(created_at)`, `release(released_at)`, `production(status, ends_at)` 인덱스를 더했다.

### ENT-50 ai_usage, ENT-51 ai_feedback (AI 매니저)

설계는 [AI 매니저 기획](../07-tech/ai-manager.md). 질문 글자는 게임 DB에 두지 않는다.

| 테이블 | 주요 컬럼 | 설명 |
| --- | --- | --- |
| ai_usage | (agency_id, day) PK, questions, input_tokens, output_tokens, cache_read_tokens, cost_micros | 하루 한도(`ai.daily.questions`)는 `questions < 한도` 조건의 갱신으로 막는다. AI가 실패한 질문은 돌려준다. 하루 전체 `cost_micros` 합이 `ai.daily.cost.usd`를 넘으면 AI 채널을 잠근다 |
| ai_feedback | id PK, (agency_id, trace_id) UNIQUE, score (-1 · 1), reason | 같은 답에 두 번째 평가는 무시한다 |

## 5. 핵심 처리별 데이터 변화

### 5.1 제작 → 발매 → 해금

1. **제작 시작:** 녹음 부스가 비었는지 확인 → `agency.currency` 차감(조건부 UPDATE) → `production` INSERT (동시 제작 1건 인덱스가 중복을 막음) → `production_slot` INSERT (담당자 랭크를 `rank_snapshot`에) → 투입 아티스트 `status = 'PRODUCING'` → `currency_ledger(PRODUCTION_COST)`.
2. **발매하기:** `ends_at ≤ 현재 시각` 확인 → 평점 · 매출 계산 (최근 같은 장르 발매 수로 감소 적용) → `release` INSERT → `agency.currency` 증가 + `currency_ledger(RELEASE_REVENUE)` → 참여자 `artist_skill.exp` 증가, `agency.exp` 증가 → `production.status = 'RELEASED'` → 아티스트 `status = 'IDLE'` (대기실로 복귀).
3. **해금 판정:** 대상은 그 장르에서 아직 해금하지 않은 가장 앞 순서의 곡. 4세션 충족, 평점 ≥ 기준, 매출 ≥ 기준이면 `unlocked_song` INSERT 시도. 성공하면 보상 씬을 재생하고, 중복으로 실패하면 "해금 완료" 배지만 표시한다.
4. **진엔딩:** 출시 장르의 곡을 모두 해금했고 `true_ending_at`이 비어 있으면 채운다.

### 5.2 경매 입찰

회차 갱신을 먼저 커밋한 뒤 아래 작업을 한 트랜잭션으로 처리한다. 입찰이 실패하면 해당 요청에서 바꾼 입찰·우편·알림·원장·연장 내역이 모두 취소된다.

1. `OPEN` 회차와 입찰 기획사를 순서대로 잠근다. 잠금 후 서버 시각이 `closes_at`에 도달했으면 거절한다.
2. 출품의 회차·상태·`version`을 확인한다. 신규 기획사는 하람을 영입한 뒤부터 입찰한다. 정원이 가득 찼거나 다른 출품에서 최고가를 유지 중이면 거절한다.
3. 첫 입찰은 `start_price`부터 허용한다. 이후 최저가는 `current_price + max(50, ceil(current_price × 0.05))`다. 본인 최고가를 올릴 때는 기존 `TOP`의 금액과 `raised_at`을 갱신한다.
4. 새 입찰자가 상회하면 기존 `TOP`을 `OUTBID`로 바꾸고 `outbid_at`을 기록한다. 이전 최고 입찰자에게 `AUCTION_REFUND` 우편(출처 `BID`, 기존 입찰 번호)과 `AUCTION_OUTBID` 알림을 한 건씩 만든다. 새 최고 입찰에 `TOP` 행을 만든다.
5. 지갑에서 전체 금액 또는 본인 인상분만 차감해 `BID_HOLD` 원장을 남긴다. `auction_lot`의 `current_price`와 `top_bid_id`를 갱신하고 `version`을 1 올린다.
6. 마감까지 30초 이하가 남았고 연장이 5회 미만이면 기존 `closes_at`에 30초를 더하고 `extend_count`를 1 올린다.

### 5.3 경매 마감 정산

배치와 경매 API 모두 회차를 잠근 뒤 연장된 마감 시각을 다시 확인한다. 서버 시각이 `closes_at`에 도달하면 회차를 `SETTLING`으로 바꾸고 아직 `OPEN`인 출품만 처리한다.

1. 최고 입찰이 있으면 낙찰 기획사를 잠근다. 입찰은 `WON`, 출품은 `SOLD`로 바꾸고 `winner_agency_id`와 `artist.owner_agency_id`를 기록한다. 예약 자리가 실제 보유 인원으로 전환된다. 추가 차감 없이 `AUCTION_WON`을 알린다.
2. 입찰이 없으면 출품은 `UNSOLD`, 아티스트는 `DISCARDED`로 바꾼다. 유찰이 한 건 이상이면 해당 회차의 유찰 인원을 기획사별 `AUCTION_UNSOLD` 한 건으로 알린다.
3. 모든 출품을 처리하면 회차를 `CLOSED`로 바꾼다. 재실행 시 마감된 회차와 처리한 출품은 건너뛴다 (NFR-004).

### 5.4 우편 수령

경매 반환금은 기획사와 해당 기획사의 `AUCTION_REFUND` 우편을 순서대로 잠근다. 출처는 `BID`여야 하고 아이템이 없어야 한다. 미수령이면 `claimed_at`을 기록하고 지갑 잔액을 올려 `MAIL_CLAIM` 원장을 남긴다. 일반 우편과 아이템은 별도 수령 기능에서 처리한다.

### 5.5 일감 (FR-016)

1. **맡기기:** 아티스트 `status`를 `IDLE` → `ON_GIG`로 조건부 갱신 (실패하면 거절) → 그 세션 랭크가 `required_rank` 이상인지, 부스를 쓰면 부스가 비었는지 확인 → `gig_assignment` INSERT (진행 중 1건 유니크).
2. **끝나면:** `ends_at ≤ 현재 시각`인 배정을 `DONE` + `paid_at` 조건부 갱신 → 성공했을 때만 `agency.currency` 증가 + `currency_ledger(GIG_PAY)`, 그 세션 `artist_skill.exp` 증가, `agency.exp` +10 → 아티스트 `status = 'IDLE'` → `notification(GIG_DONE)`.

## 6. 제약·인덱스 요약

| 규칙 | 구현 | 관련 결정 |
| --- | --- | --- |
| 계정당 기획사 1개 | `agency.user_id` UNIQUE | FR-001 |
| 기획사 이름 중복 불가 | `agency.name` UNIQUE | 정책 POL-ACC-002 |
| 하루 로그인 기록 1행 | `login_history(user_id, login_date)` UNIQUE | FR-015 |
| 동시 제작 1건 | `production(agency_id)` 부분 유니크, `status IN ('IN_PROGRESS','DONE')` | 화면정의서 7.2 #13 |
| 1발매 1세션 | `production_slot(production_id, artist_id)` UNIQUE | 7.1 #5 |
| 해금 보상 1회 | `unlocked_song` PK (agency_id, song_id) | 7.2 #9 |
| 기획사별 한 명, 출품별 최고 입찰 한 건 | `bid(round_id, agency_id, top_slot)`과 `bid(lot_id, top_slot)` UNIQUE | FR-012 |
| 회차당 1인 1명 낙찰 | `auction_lot(round_id, winner_agency_id)` UNIQUE | 7.2 #3 |
| 반환 우편 중복 방지 | `mail(source_type, source_id)` UNIQUE | FR-012 |
| 재화 음수 방지 | `agency.currency` CHECK ≥ 0 + 조건부 UPDATE | FR-007 |
| 아티스트 진행 중 훈련 1건 | `training(artist_id)` 부분 유니크, `status = 'IN_PROGRESS'` | FR-004 |
| 아티스트 진행 중 일감 1건 | `gig_assignment(active_artist_id)` UNIQUE (생성 컬럼) | FR-016 |
| 일감 보수 1회 | `gig_assignment.paid_at` 조건부 갱신 | FR-016 |
| 장르 안 곡 순서 | `song(genre_id, unlock_order)` UNIQUE | D-41 |
| 마감 연장 최대 5번 | `auction_round.extend_count` CHECK 0~5, 마감 시각 = 10분 + 30초 × 횟수 | D-38 |
| 제재 기록 사유 필수 | `account_sanction.reason` CHECK, 기간 정지만 `ends_at` | D-53 |
| 규칙마다 열린 인시던트 1건 | `ops_incident(open_rule_id)` UNIQUE (생성 컬럼) | FR-015 |
| 유저 · 종류마다 열린 검토 건 1건 | `ops_risk_case(open_user_id, kind)` UNIQUE (생성 컬럼) | FR-015 |
| 전체 우편 한 곳에 한 번 | `ops_campaign_target(campaign_id, agency_id)` UNIQUE + `mail(source_type, source_id)` | FR-015 |

- MySQL 8.4에는 부분 유니크 인덱스가 없어서 "조건을 만족할 때만 값이 들어가는 생성 컬럼 + 일반 유니크 인덱스"로 같은 효과를 낸다 (training · production · bid · gig_assignment).

## 7. 미결정 사항

12/11에 DB 제품 (MySQL 8.4, D-72), 최고가 재입찰 시 차액만 추가 차감 (D-35), 유찰 (폐기, D-36), 발매 곡명 (원곡 제목, D-43)이 정해졌다. 남은 것은 요구사항정의서 4장과 같다.

| 항목 | 상태 |
| --- | --- |
| 랭크 기준 · 훈련 · 일감 · 시설 · 해금 기준값 | 🟡 가안 (docs/02-game-design/economy.md) |
| 일반 영입 후보 갱신 주기, 성장 한계 분포 | ✅ 12월 13일 확정 (D-32 · D-33) |
| 경매 시작가·최소 인상액, 출품 구성, 연장 기준과 정원 예약 | ✅ 12월 13일 확정 (D-34 · D-37 · D-38 · FR-012) |
| 아이템 종류 (D-44) | ⬜ |
| 차트 "전체" 탭의 genre_id 표현 방식 | ⏸ 차트 보류 |

<a id="usage"></a>

## 8. 사용처: 어느 화면에서 어떻게 쓰이나

> 경매는 12월 13일에 정한 2층 4실 허브의 바로가기를 기준으로 한다. 다른 화면 묶음에는 12월 11일 이전의 6개 방 구조가 일부 남아 있다 (D-75).

**표기** · 화면 ID는 [화면정의서](../../화면정의서.md), FR은 [기능 요구사항](../../요구사항정의서.md#fr), FLOW는 [사용자 흐름](../../사용자워크플로우.md)과 같다 · ● 쓰기(만들거나 바꿈) · ○ 읽기(보여 주거나 계산에 씀) · 🔸 지금은 쓰는 곳이 없는 예비 컬럼 · ⏸ 보류 기능용

모든 테이블에 있는 `created_at`(만든 시각)은 표에서 생략했다. 정렬, 통계, 돌아온 사이 요약(SCR-027)의 "마지막 접속 이후" 판단에 쓴다.

### 1. 테이블 × 화면 사용 지도

| 열 | 화면 묶음 |
| --- | --- |
| 시작·허브 | SCR-001 로그인 · 이름 입력, SCR-002 허브 · HUD, SCR-019 설정, SCR-020 튜토리얼, SCR-027 자리 비운 사이 |
| 사무실 | SCR-003 시설, SCR-004 일반 영입, SCR-007 아티스트 상세 (방 SCR-021) |
| 연습실 | SCR-008 훈련 (방 SCR-023) |
| 녹음실 | SCR-009 장르 선택, SCR-010 슬롯 보드, SCR-011 제작 진행, SCR-012 발매 결과, SCR-013 해금 보상 씬 (방 SCR-022) |
| 진열장 | SCR-014 음반 진열장, SCR-015 진엔딩 (방 SCR-025) |
| 경매 | 허브에서 FA 시장 바로가기로 SCR-005 경매에 진입한다. 입찰은 SCR-006에서 확인하며 반환금은 경매 화면에서 받는다. |
| 우편·알림 | SCR-017 알림함, SCR-018 우편함 |
| 차트 | SCR-016 빌보드 차트 (방 SCR-026) |
| 어드민 | SCR-101 유저 검색, SCR-102 지급·회수, SCR-103 통계 |
| 서버 배치 | 사람이 누르지 않아도 서버가 처리: 경매 회차 생성·정산, 후보 생성, 훈련 완료, 차트 주간 집계 |

| 테이블 | 시작·허브 | 사무실 | 연습실 | 녹음실 | 진열장 | 경매 | 우편·알림 | 차트 | 어드민 | 서버 배치 |
| --- | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: | :-: |
| user_account | ● | | | | | ○ | | | ○ | |
| agency | ● | ● | ● | ● | ● | ● | ● | ○ | ● | ● |
| facility | ● | ● | ○ | ○ | | ○ | | | | |
| login_history | ● | | | | | | | | ○ | |
| artist | | ● | ● | ● | | ○ | | | ○ | ● |
| artist_skill | | ○ | ● | ○ | | | | | | ● |
| recruit_candidate | | ● | | | | | | | | ● |
| recruit_roll | | ● | | | | | | | | |
| training | ○ | | ● | | | | | | | ● |
| session | | ○ | ○ | ○ | | ○ | | | | ○ |
| genre | | | | ○ | ○ | | | ○ | ○ | |
| genre_session | | | | ○ | | | | | | |
| song | ○ | | | ○ | ○ | | | | | |
| song_stem | | | | ○ | | | | | | |
| production | ○ | | | ● | | | | | | |
| production_slot | | | | ● | | | | | | |
| release | | | | ● | | | | ○ | ○ | ○ |
| unlocked_song | | | | ● | ○ | | | | ○ | |
| auction_round | | | | | | ● | | | ○ | ● |
| auction_lot | | | | | | ● | | | ○ | ● |
| bid | | ○ | | | | ● | | | ○ | ● |
| mail | ○ | | | | | ● | ● | | ● | |
| currency_ledger | | ● | ● | ● | | ● | ● | | ● | |
| item | | | | | | | ○ | | ○ | |
| item_inventory | | | | | | | ● | | ● | |
| notification | ○ | | | | | ● | ● | | | ● |
| chart_entry | | | | | | | | ○ ⏸ | | ● ⏸ |
| gig | | | ○ | ○ | | | | | ● | |
| gig_assignment | ○ | | ● | ● | | | ● | | ○ | ● |
| account_sanction | ○ | | | | | | | | ● | ● |
| admin_user | | | | | | | | | ● | |
| admin_audit_log | | | | | | | | | ● | |
| ops_setting | ○ | ○ | ○ | ○ | ○ | ○ | ○ | | ● | ○ |
| ops_* · balance_patch (나머지 11개) | | | | | | | | | ● | ● |
| game_config | ○ | ○ | ○ | ○ | | ○ | ○ | | ● | ● |

**한눈에 보는 특징**

- `agency`는 거의 모든 화면이 쓴다. 재화가 바뀌는 곳마다 `agency.currency`와 `currency_ledger`가 같이 바뀐다.
- 음악 마스터(`session` · `genre` · `genre_session` · `song` · `song_stem`)는 읽기만 한다. 운영자가 데이터로 넣고, 장르를 추가할 때도 이 다섯 테이블에 행만 늘린다.
- 경매 개장과 정산은 서버 배치와 경매 API가 동일한 갱신 절차를 사용한다. 입찰과 반환금 수령도 서버에서 검증한다.

### 2. 핵심 처리별 데이터 흐름

버튼 하나를 눌렀을 때 어떤 테이블이 바뀌는지 보여 준다. 원통 모양이 테이블이다.

#### 2.1 곡 만들고 발매하기 (FLOW-03 · 04, FR-005 ~ 010)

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

#### 2.2 경매 입찰과 정산 (FLOW-05, FR-012)

```mermaid
flowchart LR
    R["회차 개장 · 출품 3명"] --> A{"SCR-006 입찰 확인<br/>기존 최고 입찰자"}
    A -->|본인| B["TOP 금액 갱신 · 차액만 차감"]
    A -->|다른 기획사| OB["OUTBID · 예약 해제<br/>반환 우편과 알림 발행"]
    OB --> M["경매 반환금 수령<br/>MAIL_CLAIM"]
    OB --> N["TOP 생성 · 한 자리 예약<br/>입찰가 전액 차감"]
    A -->|없음| N
    B --> L["BID_HOLD · 현재가와 버전 갱신<br/>남은 30초 이내 최대 5회 연장"]
    N --> L
    R --> CL{"마감 시 최고 입찰"}
    L --> CL
    CL -->|있음| W["WON · SOLD<br/>명단 합류"]
    CL -->|없음| U["UNSOLD<br/>아티스트 폐기"]
```

#### 2.3 영입 · 훈련 · 시설 (FLOW-02, FR-002 ~ 004)

```mermaid
flowchart LR
    G["기획실 후보 첫 조회 · 만료 후 조회 · 즉시 교체"] --> RC[("recruit_candidate<br/>artist · artist_skill")]
    A["SCR-004 일반 영입<br/>[영입]"] --> A1[("recruit_candidate = RECRUITED<br/>artist.owner_agency_id")]
    B["SCR-008 훈련<br/>[훈련]"] --> B1[("training · artist.status = TRAINING")]
    TD["배치: 훈련 시간 끝"] --> B2[("artist_skill.exp<br/>training = COMPLETED<br/>notification TRAINING_DONE")]
    C["SCR-003 시설<br/>[업그레이드]"] --> C1[("facility.level")]
    A --> L[("agency.currency −<br/>currency_ledger")]
    B --> L
    C --> L
```

#### 2.4 접속 · 돌아온 사이 · 우편 (FLOW-01 · 07, FR-001)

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

#### 2.5 운영자 지급 · 회수와 통계 (FLOW-08, FR-015)

```mermaid
flowchart LR
    S["SCR-101 유저 검색"] -. 읽기 .-> R1[("user_account · agency<br/>artist · release<br/>currency_ledger")]
    G["SCR-102 [지급]"] --> AL[("admin_audit_log GRANT")] --> M[("mail ADMIN_GRANT")] --> U["유저가 우편함에서 받기"]
    V["SCR-102 [회수]"] --> AL2[("admin_audit_log REVOKE<br/>agency.currency − 또는 item_inventory −<br/>currency_ledger ADMIN_REVOKE")]
    T["SCR-103 통계"] -. 읽기 .-> R2[("login_history · user_account<br/>release · unlocked_song<br/>currency_ledger · auction_lot")]
```

### 3. 도메인별 상세

각 도메인 그림은 누르면 원본 SVG가 열려 확대해 볼 수 있다.

#### ① 계정 · 기획사

[![① 계정 · 기획사](erd/01-account.svg)](erd/01-account.svg)

##### user_account · 로그인 계정 (FR-001)

로그인 수단 하나당 1행. 게임 데이터는 갖지 않고 `agency`로 이어진다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 계정 번호 | agency · login_history가 가리킴, 어드민 검색의 유저 ID |
| provider | GOOGLE / GUEST | SCR-001 로그인 방식, SCR-019 "Google 연동" 버튼을 게스트에게만 표시 |
| provider_uid | Google 계정 식별자 또는 게스트 기기 토큰 | 로그인할 때 계정 찾기. (provider, provider_uid) 중복 불가 |
| status | ACTIVE / SUSPENDED | 🔸 계정 제재 기능이 정해지면 로그인 차단에 사용 |
| last_login_at | 마지막 접속 시각 | SCR-027 (갱신 전 값으로 "그사이 생긴 일"을 찾음), SCR-101 최근 접속 |
| linked_at | 게스트가 Google과 연동한 시각 | SCR-019 연동 상태, 연동 이력 확인 |

##### agency · 기획사 (FR-002, FR-007)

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
| game_started_at | 게임 시작 시각 | 통계. 게임 날짜는 없다 (D-20) |
| tutorial_done_at | 첫 발매 완료 시각 | 실제 발매 이력으로 복구한다. 두 시각이 모두 비어 있으면 SCR-020 안내를 이어간다. |
| tutorial_skipped_at | 튜토리얼을 건너뛴 시각 | 안내만 종료한다. 첫 무료 영입과 첫 무료 제작 혜택은 유지된다. |
| true_ending_at | 진엔딩 달성 시각 | SCR-015 1회 재생 판단, 허브 "진엔딩 달성" 배지, SCR-014 다시 보기 |
| best_chart_rank | 역대 최고 순위 (전체 차트) | 전광판 방 "내 최고 순위", 진엔딩 기록. 차트 배치가 갱신 |
| version | 수정 횟수 | 동시에 두 요청이 재화를 바꿀 때 충돌 감지 |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| user_account → agency (1 : 1) | 로그인 수단과 게임 데이터를 분리. 게스트가 Google로 연동해도 기획사는 그대로 |
| song → agency.current_bgm_song_id (1 : N) | BGM은 해금 곡 중 하나라서 곡 마스터를 가리킴 |

##### facility · 시설 (FR-002)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 시설 번호 | |
| agency_id | 기획사 | 기획사 생성 때 3행을 함께 만듦. (기획사, 종류) 중복 불가 |
| type | OFFICE / STUDIO / PRACTICE | SCR-003 시설 3종 |
| level | 시설 레벨 | 사무실 → 보유 한도(SCR-004), 녹음실 → 제작 시간(SCR-011), 연습실 → 훈련 슬롯 수(SCR-008), 허브 방 외형 |

##### login_history · 로그인 기록 (FR-015)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 기록 번호 | |
| user_id | 계정 | 계정 기준으로 하루 1행 |
| login_date | 날짜 (한국 시간) | SCR-103 일일 활성 유저(DAU) = 그날 행 수 |
| first_login_at | 그날 첫 로그인 시각 | 접속 시간대 분석 |

#### ② 아티스트

[![② 아티스트](erd/02-artist.svg)](erd/02-artist.svg)

##### artist · 아티스트 (FR-003, FR-012)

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

##### artist_skill · 세션별 숙련도 (FR-004)

아티스트 1명당 6행(세션 6개).

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| artist_id · session_id | 어느 아티스트의 어느 세션 | |
| exp | 누적 경험치 (공개, 경험치로 표시) | 랭크 계산, 카드 상위 2세션(SCR-004 · 005), 상세(SCR-007), 트레이 정렬 · 예상 평점(SCR-010), 일감 자격, 훈련 결과 |
| limit_rank | 성장 한계 랭크 (**비공개**) | 경험치 상한, "성장 멈춤" 표시(SCR-008), 랭크가 오를 때 다음 랭크 가능 여부. 값은 응답에 넣지 않음 |

##### recruit_candidate · 영입 후보 (FR-003)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 후보 번호 | |
| agency_id | 후보를 받은 기획사 | 기획사마다 다른 후보 목록 (SCR-004) |
| artist_id | 후보 아티스트 (소유자 비어 있음) | 카드 내용. 아티스트 1명은 후보 1번만 |
| cost | 영입 비용 | SCR-004 카드 가격, 영입 때 차감 |
| required_level | 필요 기획사 레벨 | 미달이면 카드 잠금 "Lv.3 필요" |
| status | FIRST_OPEN / OPEN / RECRUITED / EXPIRED | 첫 무료 영입은 일반 후보 목록에서 제외 |
| selected_roll · first_agency_id | 확정한 회차 · 첫 영입 기획사 | 첫 영입 중복 방지와 재접속 복원 |
| board_id | 함께 교체되는 일반 영입 후보 3명의 묶음 번호 | 즉시 교체 중복 차감 방지, 최신 목록 조회 |
| expires_at | 후보 만료 시각 | 30분 타이머, 만료 후 무료 교체와 이전 목록의 계약 차단 |

##### training · 훈련 (FR-004)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 훈련 번호 | |
| artist_id · session_id | 누가 어느 세션을 훈련 | SCR-008, 연습실 방(SCR-023) 아티스트 자리 |
| before_exp · exp_gain | 시작 때 경험치 · 오를 경험치 | 완료 토스트 "보컬 경험치 +80" |
| after_exp | 끝난 뒤 경험치 (한계 랭크 이하) | 완료 처리 때 채움, 랭크가 오르면 승급 알림, SCR-027 훈련 결과 |
| cost | 훈련 비용 | 시작 때 차감 |
| started_at · ends_at | 시작 · 종료 시각 | HUD 작업 타이머, 진행 막대 |
| status | IN_PROGRESS / COMPLETED | 아티스트당 진행 중 훈련 1건 (계산 컬럼 + UNIQUE) |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| agency → artist (1 : N) | 보유 아티스트. 비어 있으면 아직 누구의 것도 아님 |
| artist → artist_skill (1 : 6) · session → artist_skill | 세션마다 숙련도와 한계가 따로 있음 |
| artist → recruit_candidate (1 : 0..1) · agency → recruit_candidate | 어느 기획사에 어떤 아티스트를 후보로 보여 줬는지 |
| recruit_candidate → recruit_roll · session → recruit_roll | 후보별 회차를 비교하고 선택한 초기 경험치를 적용한다. |
| artist → training · session → training | 어느 아티스트가 어느 세션을 훈련 중인지. 기획사는 아티스트 소유자로 알 수 있음 |

#### ③ 음악 마스터

[![③ 음악 마스터](erd/03-music.svg)](erd/03-music.svg)

운영자가 넣는 고정 데이터. 게임 중에는 읽기만 한다. 장르를 추가하면 이 다섯 테이블에 행만 늘린다 (NFR-005).

##### session · 세션 (FR-005)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 세션 번호 | 숙련도 · 장르 구성 · 스템 · 훈련 · 제작 슬롯이 가리킴 |
| code | VOCAL · PIANO · STRINGS · DRUM · SYNTH_PAD · BASS | 서버·클라이언트가 세션을 구분하는 고정 값 |
| name | 화면 이름 (보컬 등) | 모든 세션 라벨 |
| icon_key | 아이콘 에셋 키 (mic · piano 등) | 세션 아이콘 (에셋 F01) |

##### genre · 장르 (FR-005, FR-010)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 장르 번호 | |
| code | BALLAD · RNB … | 고정 구분 값 |
| name | 화면 이름 | SCR-009 장르 카드, SCR-016 장르 탭 |
| released | 출시 여부 | false면 "커밍순" 잠금. 진엔딩 조건 "출시된 모든 장르"의 기준 |
| sort_order | 표시 순서 | SCR-009 카드 순서, 차트 탭 순서 |

##### genre_session · 장르별 세션 (FR-005)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| genre_id · session_id | 이 장르에 쓰이는 세션 | 발라드: 보컬 · 피아노 · 스트링 · 드럼, R&B: 보컬 · 신스패드 · 베이스 · 드럼 |
| slot_order | 1 ~ 4 슬롯 순서 | SCR-010 슬롯 배치, SCR-009 카드의 세션 아이콘 순서 |

##### song · 해금 곡 (FR-009)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 곡 번호 | 제작 대상 · 해금 기록 · BGM이 가리킴 |
| genre_id | 장르 | 장르별 해금 곡 |
| unlock_order · is_flagship | 장르 안 해금 순서 1~3 · 대표곡 여부 | 제작 대상 곡, 해금 순서, 대표곡은 완성 길이. (장르, 순서) 중복 불가 |
| title | 곡 제목 (발매 이름으로도 씀) | SCR-012, SCR-013, SCR-014, HUD 미니 BGM |
| required_score · required_revenue | 해금 기준 평점 · 매출 | SCR-009 "해금 조건", SCR-012 기준선 비교, 해금 판정 |
| full_mix_key | 완성 음원 파일 | SCR-013 · SCR-014 재생, BGM (에셋 D09 · D10) |
| reward_video_key | 해금 보상 영상 파일 | SCR-013 영상 (에셋 E01 · E02) |
| bpm · first_beat_ms | 곡의 템포와 첫 마디 위치 | SCR-010 · SCR-011에서 슬롯을 채우면 다음 마디에 세션을 켠다 |

##### song_stem · 곡 스템 (FR-008)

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

#### ④ 제작 · 발매 · 해금

[![④ 제작 · 발매 · 해금](erd/04-production.svg)](erd/04-production.svg)

##### production · 제작 (FR-006)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 제작 번호 | |
| agency_id | 기획사 | 기획사당 동시 제작 1건 (계산 컬럼 + UNIQUE) |
| genre_id | 장르 | 발매 기록으로 이어짐 |
| target_song_id | 해금 대상 곡 | 슬롯 보드 · 제작 중 재생되는 스템의 곡, 해금 판정 대상 |
| status | IN_PROGRESS → DONE → RELEASED, 진행 중 취소는 CANCELLED (제작비 50% 환불) | 녹음실 방 "제작 중 · 발매 대기", HUD 타이머 |
| cost | 제작 비용 | 시작 때 차감 |
| started_at · ends_at | 시작 · 종료 시각 | SCR-011 로딩바, 끝나야 [발매] 활성 |

##### production_slot · 제작 슬롯 (FR-005)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| production_id · session_id | 어느 제작의 어느 슬롯 | 빈 슬롯은 행이 없음 → 행 수 = 채운 세션 수 |
| artist_id | 투입 아티스트 | 한 제작에 같은 아티스트 두 번 불가 |
| rank_snapshot | 투입할 때 담당자 랭크 | 평점 보정, 스템 단계, SCR-010 예상 평점 |

##### release · 발매 (FR-006, FR-013)

이 테이블이 "유저 발매 로그"다. 차트와 (보류 중인) 트렌드가 모두 여기서 출발한다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 발매 번호 | 해금 기록 · 차트가 가리킴 |
| production_id | 어느 제작의 발매인지 | 제작 1건당 발매 1건 |
| agency_id · genre_id | 누가 · 어느 장르 | 차트 장르 탭, SCR-101 발매 이력, SCR-103 장르별 발매 수 |
| cover_key | 앨범 커버 에셋 | SCR-012, SCR-016 (에셋 C04) |
| filled_sessions | 채운 세션 수 0 ~ 4 | SCR-012 "세션 충족", 해금 조건 |
| score | 전문가 평점 | SCR-012, 차트 인기도 50% |
| revenue | 이 발매 1건의 매출 (연속 발매 감소 적용) | SCR-012, 해금 조건, 수익 반영, (보류 중인) 차트 인기도 50% |
| unlock_passed | 해금 조건 통과 여부 | SCR-012 "해금 조건 달성" 도장, SCR-103 해금 달성률 |
| released_at | 발매 시각 | 차트 주간 집계 기준, SCR-103 오늘 발매 수 |

##### unlocked_song · 해금 기록 (FR-009, FR-010)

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

#### ⑤ 경매

[![⑤ 경매](erd/05-auction.svg)](erd/05-auction.svg)

##### auction_round · 경매 회차 (FR-012)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 회차 번호 | |
| opens_at | 한국 시간 00 · 09 · 14 · 19시 | SCR-005 다음 개장 시각 |
| notice_sent_at | 예고 발행 시각 | 개장 5분 전부터 한 번만 예고 |
| closes_at | 개장 후 10분에 연장분을 더한 시각 | SCR-005 남은 시간, 마감 시각부터 입찰 거절 |
| extend_count | 회차 전체의 연장 횟수 | 30초씩 최대 5회, 최장 12분 30초 |
| status | SCHEDULED → OPEN → SETTLING → CLOSED | 열림 / 닫힘 화면 전환, 정산 배치 재실행 |

##### auction_lot · 출품 (FR-012)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 출품 번호 | |
| round_id | 회차 | 회차당 3명 |
| artist_id | 출품 아티스트 | 카드 이름과 잠재력 등급, 낙찰 시 소유권 부여 |
| main_session_id | 출품 당시 주력 세션 | 미리보기·입찰·마감 결과 카드에 동일하게 표시 |
| start_price | 시작가 | SCR-005 카드 |
| current_price | 현재 최고가 또는 첫 입찰 전 시작가 | 개장 중 2초마다 조회, 확인했던 가격의 버전 검증 |
| top_bid_id | 현재 최고 입찰 | [내 입찰 중] 표시, 마감 때 낙찰자 결정 |
| winner_agency_id | 낙찰 기획사 | 회차당 1인 1명 낙찰 (UNIQUE), SCR-103 낙찰가 |
| status | OPEN / SOLD / UNSOLD | 카드 상태 |
| version | 수정 횟수 | 동시 입찰 충돌 감지 |

##### bid · 입찰 (FR-012)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 입찰 번호 | 반환 우편의 원인(`mail.source_id`) |
| lot_id · round_id | 어느 출품 · 회차 | 회차가 같이 있어야 "회차당 최고 입찰 1명"을 DB가 막음 |
| agency_id | 입찰한 기획사 | 내 입찰 상태 |
| amount | 입찰 총액 | 최고 입찰에 묶인 금액, 상회된 입찰의 반환금 |
| status | TOP / OUTBID / WON | [내 입찰 중] · [상회됨] 표시 |
| raised_at · outbid_at | 본인 인상 시각과 타 기획사의 상회 시각 | 차액 결제와 반환 우편 이력 확인 |

**연결 이유**

| 연결 | 이유 |
| --- | --- |
| auction_round → auction_lot (1 : 3) | 회차마다 출품 3명 |
| artist → auction_lot (1 : 0..1) | 서버가 만든 경매 아티스트를 출품 |
| session → auction_lot (1 : N) | 출품 당시의 주력 세션을 유지 |
| auction_lot → bid (1 : N) · agency → bid | 누가 어느 출품에 얼마를 걸었는지 |
| bid → auction_lot.top_bid_id (0..1) | 현재 최고 입찰을 바로 찾기 위함. 같은 출품의 입찰만 가리킬 수 있음 |
| agency → auction_lot.winner_agency_id | 낙찰자 기록 + 회차당 1인 1명 제약 |

#### ⑥ 우편 · 재화 · 아이템

[![⑥ 우편 · 재화 · 아이템](erd/06-mail.svg)](erd/06-mail.svg)

##### mail · 우편 (FR-007, FR-012, FR-015)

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

##### currency_ledger · 재화 이력 (FR-007, NFR-002 · 006)

재화가 바뀔 때마다 1행. 잔액이 왜 이렇게 됐는지 거꾸로 추적할 수 있다.

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 이력 번호 | |
| agency_id | 기획사 | SCR-101 상세 "재화 변동 이력" |
| delta | 증감 (음수 가능) | SCR-103 재화 발행 · 소모량 |
| balance_after | 처리 후 잔액 | 오류 추적 |
| reason | RELEASE_REVENUE · PRODUCTION_COST · TRAINING_COST · FACILITY_UPGRADE · RECRUIT · BID_HOLD · MAIL_CLAIM · ADMIN_REVOKE | 이력 라벨, 통계 분류 |
| ref_type · ref_id | 원인 테이블 · 행 | 이력에서 원인(발매 · 입찰 · 우편 …)으로 이동 |

##### item · 아이템, item_inventory · 아이템 보유 (FR-007)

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

#### ⑦ 공통 · 운영

[![⑦ 공통 · 운영](erd/07-ops.svg)](erd/07-ops.svg)

##### notification · 알림 (공통)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| id | 알림 번호 | |
| agency_id | 받는 기획사 | |
| type | 경매 개장 예고 · 개장 · 상회 · 낙찰 · 유찰, 제작 완료, 훈련 완료, 트렌드(⏸) | SCR-017 아이콘 · 문구, 토스트 |
| message | 알림 문구 | SCR-017, 토스트 |
| link_target | 이동할 화면 (예: SCR-018) | SCR-017 [이동], 토스트 터치 |
| read_at | 읽은 시각 | HUD 알림 배지 (안 읽은 수), [모두 읽음] |

SCR-027 돌아온 사이 요약은 `created_at > 마지막 접속`인 알림을 모아 보여 준다.

##### chart_entry · 주간 차트 (FR-013)

| 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| week_start | 주간 시작 | SCR-016 "이번 주" |
| genre_id | 0 = 전체, 그 외 장르 | SCR-016 탭 (0을 쓰려고 장르 외래키는 걸지 않음) |
| rank | 순위 | SCR-016 상위 50위, 전광판 방 Top 3 |
| release_id | 순위에 오른 발매 | 곡명 · 기획사 · 커버 표시 |
| popularity | 인기도 = 평점 50% + 매출 50% | SCR-016 점수 |

##### admin_user · 운영자, admin_audit_log · 운영 이력 (FR-015, NFR-003)

| 테이블 · 컬럼 | 뜻 | 쓰이는 곳 |
| --- | --- | --- |
| admin_user.login_id · password_hash | 어드민 로그인 | 게임 계정과 분리된 운영자 계정 |
| admin_user.role · enabled | 권한 · 사용 여부 | 운영자 계정 화면 |
| admin_user.last_login_at | 최근 로그인 | 운영자 관리 |
| admin_audit_log.admin_id · target_agency_id | 누가 누구에게 | SCR-102 이력 표 "운영자 · 대상" |
| admin_audit_log.action | GRANT / REVOKE | 지급 · 회수 구분 |
| admin_audit_log.currency_delta · item_id · item_qty | 얼마나 · 무엇을 | 이력 표 |
| admin_audit_log.reason | 사유 (필수) | 이력 표 "사유" |
| admin_audit_log.before_value · after_value | 처리 전 · 후 값 | 이력 표 "변경 전 · 후" |

##### game_config · 밸런스 설정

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

### 4. 열린 항목

ERD는 지금 구조로 진행하고, 아래는 구현하면서 정한다.

| 구분 | 항목 | 관련 |
| --- | --- | --- |
| 🔸 예비 컬럼 | `user_account.status`(계정 제재), `admin_user.role`(권한), `item.type` | 기능이 정해지면 사용 |
| 쓰임새 미정 | 아이템은 지급 · 회수만 있고 게임 안에서 쓸 곳이 없음 | C3 시간 단축 아이템 결정 |
| 규칙 필요 | 경험치 획득량 · 레벨 기준 · 레벨 보상 | `agency.exp`, 밸런스 문서 |
| 처리 주체 | 제작 · 훈련 완료 알림을 언제 만들지 (배치 / 접속 시) | `notification`, SCR-027 |
| 기록 의미 | 지급(GRANT)은 우편으로 가므로 `before_value · after_value`를 언제 기준으로 적을지 | `admin_audit_log`, SCR-102 |
| 화면과 차이 | SCR-101 "닉네임" 검색 (닉네임 컬럼 없음 → 기획사명으로 검색) | `agency.name` |
| 화면과 차이 | 전광판 방 "장르별 최고 순위" (전체 최고 순위만 저장) | `agency.best_chart_rank` |
| 서버 검증 | BGM은 해금한 곡만, 제작 대상 곡 · 슬롯 세션은 그 장르의 것만, 슬롯 아티스트는 내 소유만 | 외래키만으로는 막히지 않음 |

## 9. 부록: schema.sql 전문

실행 가능한 원본 파일은 `docs/05-data/schema.sql`이고, 그림은 이 파일에서 `tools/erd`의 `npm run build`로 만든다.

<details>
<summary>schema.sql 펼치기</summary>

```sql
-- 음악 타이쿤 DB 스키마 | MySQL 8.4 / InnoDB
-- 기준 문서: docs/05-data/erd.md (테이블·컬럼 설명, 처리 흐름, 사용처). 대표 산출물: 저장소 맨 앞의 ERD.mwb (MySQL Workbench 모델)
-- 그림: docs/05-data/erd/ (ERD-workbench.png = Workbench 화면, ERD.png · ERD.svg = 굵은 선 전체 ERD, 도메인별 그림)
-- 다시 만들기: tools/erd 에서 npm run build (그림), npm run mwb (ERD.mwb, Workbench 8.0 필요)
-- 테이블 48개(운영 콘솔 15개 포함). 보류 중인 trend_daily(ENT-26)는 만들지 않는다. 요구사항정의서 12/13 결정 (D-xx)을 반영했다.
-- 모든 테이블에 created_at이 있다. 시각은 서버 기준(한국 시간)으로 저장한다.
-- Workbench에서는 ERD.mwb를 연다. Workbench 8.0의 Reverse Engineer MySQL Create Script는 생성 컬럼(GENERATED)이 있는
-- recruit_candidate · training · production · bid를 읽지 못하므로, ERD.mwb는 tools/erd/workbench_build.py가 생성 컬럼을 따로 넣어 만든다.
-- CHECK 제약은 Workbench 모델에 담기지 않는다. 실제 DB는 이 파일로 만든다 (실행 전 새 스키마를 한 번 생성).
-- ERD.mwb를 Workbench에서 고쳤다면 이 파일에도 같은 변경을 반영한다.
CREATE SCHEMA `music_agency_erd` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
USE `music_agency_erd`;

-- 음악 마스터
CREATE TABLE `session` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(32) NOT NULL,
    `name` VARCHAR(100) NOT NULL,
    `icon_key` VARCHAR(255) DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_session_code` (`code`)
) ENGINE=InnoDB;

CREATE TABLE `genre` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(32) NOT NULL,
    `name` VARCHAR(100) NOT NULL,
    `released` BOOLEAN NOT NULL DEFAULT FALSE,
    `sort_order` INT NOT NULL DEFAULT 0,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_genre_code` (`code`),
    CONSTRAINT `ck_genre_released` CHECK (`released` IN (0, 1))
) ENGINE=InnoDB;

CREATE TABLE `genre_session` (
    `genre_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `slot_order` INT NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`genre_id`, `session_id`),
    UNIQUE KEY `uq_genre_slot_order` (`genre_id`, `slot_order`),
    CONSTRAINT `fk_genre_session_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `fk_genre_session_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_genre_slot_order` CHECK (`slot_order` BETWEEN 1 AND 4)
) ENGINE=InnoDB;

CREATE TABLE `song` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `genre_id` BIGINT NOT NULL,
    `unlock_order` TINYINT NOT NULL COMMENT '장르 안 해금 순서 1~3. 뒤의 곡일수록 기준이 높다 (D-41)',
    `is_flagship` BOOLEAN NOT NULL DEFAULT FALSE COMMENT '대표곡은 완성 길이, 나머지는 짧은 곡',
    `title` VARCHAR(150) NOT NULL,
    `required_score` INT NOT NULL,
    `required_revenue` BIGINT NOT NULL,
    `full_mix_key` VARCHAR(255) NOT NULL,
    `reward_video_key` VARCHAR(255) DEFAULT NULL COMMENT '보상 영상. 지금은 「불 꺼진 방」만, 나머지는 간단한 픽셀 연출 (D-46)',
    `bpm` DECIMAL(5, 2) NOT NULL DEFAULT 90.00 COMMENT '4/4 템포. 마디마다 세션을 켜고 끈다',
    `first_beat_ms` SMALLINT NOT NULL DEFAULT 0 COMMENT '스템에서 첫 마디가 시작하는 위치 (ms)',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_song_genre_order` (`genre_id`, `unlock_order`),
    CONSTRAINT `fk_song_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `ck_song_order` CHECK (`unlock_order` BETWEEN 1 AND 3),
    CONSTRAINT `ck_song_unlock_thresholds` CHECK (`required_score` >= 0 AND `required_revenue` >= 0),
    CONSTRAINT `ck_song_tempo` CHECK (`bpm` BETWEEN 30 AND 300 AND `first_beat_ms` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `song_stem` (
    `song_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `sound_level` TINYINT NOT NULL COMMENT '1 서툰 연주 (입문 · 실무), 2 능숙한 연주 (숙련 · 전문) (D-42)',
    `audio_key` VARCHAR(255) NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`song_id`, `session_id`, `sound_level`),
    CONSTRAINT `fk_song_stem_song` FOREIGN KEY (`song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `fk_song_stem_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_song_stem_level` CHECK (`sound_level` IN (1, 2))
) ENGINE=InnoDB;

-- 계정 및 기획사
CREATE TABLE `user_account` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `provider` VARCHAR(16) NOT NULL,
    `provider_uid` VARCHAR(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'ACTIVE',
    `last_login_at` TIMESTAMP NULL DEFAULT NULL COMMENT '세션 시작 때 갱신 전 값을 마지막 접속으로 읽는다 (SCR-027)',
    `linked_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_user_account_provider_uid` (`provider`, `provider_uid`),
    CONSTRAINT `ck_account_provider` CHECK (`provider` IN ('GOOGLE', 'GUEST')),
    CONSTRAINT `ck_account_status` CHECK (`status` IN ('ACTIVE', 'SUSPENDED', 'BANNED'))
) ENGINE=InnoDB;

CREATE TABLE `agency` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `name` VARCHAR(12) NOT NULL,
    `level` INT NOT NULL DEFAULT 1,
    `exp` INT NOT NULL DEFAULT 0,
    `currency` BIGINT NOT NULL DEFAULT 0,
    `current_bgm_song_id` BIGINT DEFAULT NULL,
    `game_started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `tutorial_done_at` TIMESTAMP NULL DEFAULT NULL,
    `tutorial_skipped_at` TIMESTAMP NULL DEFAULT NULL COMMENT '첫 발매 안내를 건너뛴 시각',
    `true_ending_at` TIMESTAMP NULL DEFAULT NULL,
    `best_chart_rank` INT DEFAULT NULL,
    `version` INT NOT NULL DEFAULT 0,
    `sfx_volume` TINYINT NOT NULL DEFAULT 80 COMMENT '설정: 효과음 볼륨 0~100 (FR-020)',
    `bgm_volume` TINYINT NOT NULL DEFAULT 80 COMMENT '설정: BGM 볼륨 0~100',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_agency_user` (`user_id`),
    UNIQUE KEY `uq_agency_name` (`name`),
    CONSTRAINT `fk_agency_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`),
    CONSTRAINT `fk_agency_bgm` FOREIGN KEY (`current_bgm_song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `ck_agency_name_length` CHECK (CHAR_LENGTH(`name`) BETWEEN 2 AND 12),
    CONSTRAINT `ck_agency_currency` CHECK (`currency` >= 0),
    CONSTRAINT `ck_agency_volume` CHECK (`sfx_volume` BETWEEN 0 AND 100 AND `bgm_volume` BETWEEN 0 AND 100)
) ENGINE=InnoDB;

CREATE TABLE `facility` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `type` VARCHAR(16) NOT NULL COMMENT 'OFFICE 기획실 (정원), STUDIO 녹음실 (제작 시간 · 부스), PRACTICE 연습실 (훈련 효율 · 좌석)',
    `level` INT NOT NULL DEFAULT 1,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_facility_agency_type` (`agency_id`, `type`),
    CONSTRAINT `fk_facility_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_facility_type` CHECK (`type` IN ('OFFICE', 'STUDIO', 'PRACTICE'))
) ENGINE=InnoDB;

-- 아티스트 및 훈련
CREATE TABLE `artist` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `owner_agency_id` BIGINT DEFAULT NULL COMMENT '영입 후보 또는 경매 출품 중이면 NULL',
    `name` VARCHAR(100) NOT NULL,
    `illustration_key` VARCHAR(255) DEFAULT NULL,
    `origin` VARCHAR(16) NOT NULL,
    `potential_grade` CHAR(1) NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IDLE',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_artist_owner` FOREIGN KEY (`owner_agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_artist_origin` CHECK (`origin` IN ('RECRUIT', 'AUCTION')),
    CONSTRAINT `ck_artist_grade` CHECK (`potential_grade` IN ('S', 'A', 'B', 'C')),
    CONSTRAINT `ck_artist_status` CHECK (`status` IN ('IDLE', 'TRAINING', 'PRODUCING', 'ON_GIG', 'DISCARDED'))
) ENGINE=InnoDB;

CREATE TABLE `artist_skill` (
    `artist_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `exp` INT NOT NULL DEFAULT 0 COMMENT '누적 경험치. 랭크 (입문 · 실무 · 숙련 · 전문)는 game_config의 기준으로 계산 (D-02)',
    `limit_rank` TINYINT NOT NULL COMMENT '성장 한계 랭크 0 입문 ~ 3 전문. 비공개, 랭크가 오를 때 다음 랭크 가능 여부만 공개',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`artist_id`, `session_id`),
    CONSTRAINT `fk_artist_skill_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_artist_skill_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_artist_skill_exp` CHECK (`exp` >= 0),
    CONSTRAINT `ck_artist_skill_limit` CHECK (`limit_rank` BETWEEN 0 AND 3)
) ENGINE=InnoDB;

CREATE TABLE `recruit_candidate` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `cost` BIGINT NOT NULL,
    `required_level` INT NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'OPEN',
    `selected_roll` SMALLINT UNSIGNED DEFAULT NULL COMMENT '일반 영입 NULL, 첫 무료 영입 선택 전 0, 선택 후 회차 번호',
    `first_agency_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `selected_roll` IS NOT NULL THEN `agency_id` ELSE NULL END) STORED,
    `board_id` BIGINT DEFAULT NULL COMMENT '같이 교체되는 일반 후보 묶음 번호',
    `expires_at` TIMESTAMP NULL DEFAULT NULL COMMENT '일반 영입 후보의 교체 시각',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_recruit_candidate_artist` (`artist_id`),
    UNIQUE KEY `uq_recruit_first_agency` (`first_agency_id`),
    KEY `ix_recruit_board` (`agency_id`, `board_id`),
    CONSTRAINT `fk_recruit_candidate_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_recruit_candidate_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_recruit_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_recruit_status` CHECK (`status` IN ('OPEN', 'FIRST_OPEN', 'RECRUITED', 'EXPIRED')),
    CONSTRAINT `ck_recruit_board` CHECK (
        `board_id` IS NULL OR
        (`selected_roll` IS NULL AND `expires_at` IS NOT NULL AND `cost` > 0)
    ),
    CONSTRAINT `ck_recruit_first` CHECK (
        (`selected_roll` IS NULL AND `status` <> 'FIRST_OPEN') OR
        (`selected_roll` IS NOT NULL AND `cost` = 0 AND
            ((`selected_roll` = 0 AND `status` = 'FIRST_OPEN') OR (`selected_roll` > 0 AND `status` = 'RECRUITED')))
    )
) ENGINE=InnoDB;

CREATE TABLE `recruit_roll` (
    `candidate_id` BIGINT NOT NULL,
    `roll_number` SMALLINT UNSIGNED NOT NULL COMMENT '초기 결과는 1, 재굴림마다 1 증가',
    `session_id` BIGINT NOT NULL,
    `exp` INT NOT NULL COMMENT '선택 가능한 초기 경험치 스냅샷. 성장 한계는 artist_skill에만 저장',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`candidate_id`, `roll_number`, `session_id`),
    CONSTRAINT `fk_recruit_roll_candidate` FOREIGN KEY (`candidate_id`) REFERENCES `recruit_candidate` (`id`),
    CONSTRAINT `fk_recruit_roll_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_recruit_roll_number` CHECK (`roll_number` >= 1),
    CONSTRAINT `ck_recruit_roll_exp` CHECK (`exp` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `training` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `artist_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `before_exp` INT NOT NULL,
    `exp_gain` INT NOT NULL COMMENT '시작할 때 연습실 효율을 곱해 정한 경험치',
    `after_exp` INT DEFAULT NULL COMMENT '완료 처리 때 기록. 한계 랭크의 끝을 넘지 않는다',
    `cost` BIGINT NOT NULL,
    `started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IN_PROGRESS',
    `active_artist_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `status` = 'IN_PROGRESS' THEN `artist_id` ELSE NULL END) STORED,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_training_active_artist` (`active_artist_id`),
    KEY `idx_training_due` (`status`, `ends_at`),
    CONSTRAINT `fk_training_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_training_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_training_status` CHECK (`status` IN ('IN_PROGRESS', 'COMPLETED')),
    CONSTRAINT `ck_training_values` CHECK (`before_exp` >= 0 AND `exp_gain` > 0 AND (`after_exp` IS NULL OR `after_exp` >= `before_exp`)),
    CONSTRAINT `ck_training_result` CHECK (`status` <> 'COMPLETED' OR `after_exp` IS NOT NULL),
    CONSTRAINT `ck_training_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_training_time` CHECK (`ends_at` >= `started_at`)
) ENGINE=InnoDB;

-- 일감 (FR-016)
CREATE TABLE `gig` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(40) NOT NULL,
    `kind` VARCHAR(16) NOT NULL COMMENT 'PART_TIME 알바, EVENT 행사 대타, DELIVERY 파트 납품',
    `name` VARCHAR(100) NOT NULL,
    `session_id` BIGINT DEFAULT NULL COMMENT '요구 세션. 알바는 NULL',
    `required_rank` TINYINT NOT NULL DEFAULT 0 COMMENT '그 세션의 최소 랭크 0~3',
    `minutes` INT NOT NULL,
    `pay` BIGINT NOT NULL,
    `exp_gain` INT NOT NULL DEFAULT 0 COMMENT '그 세션에 주는 경험치',
    `uses_booth` BOOLEAN NOT NULL DEFAULT FALSE COMMENT '파트 납품은 녹음 부스를 쓴다',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_gig_code` (`code`),
    CONSTRAINT `fk_gig_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_gig_kind` CHECK (`kind` IN ('PART_TIME', 'EVENT', 'DELIVERY')),
    CONSTRAINT `ck_gig_session` CHECK ((`kind` = 'PART_TIME' AND `session_id` IS NULL) OR (`kind` <> 'PART_TIME' AND `session_id` IS NOT NULL)),
    CONSTRAINT `ck_gig_values` CHECK (`required_rank` BETWEEN 0 AND 3 AND `minutes` > 0 AND `pay` >= 0 AND `exp_gain` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `gig_assignment` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `gig_id` BIGINT NOT NULL,
    `pay` BIGINT NOT NULL COMMENT '배정할 때의 보수',
    `exp_gain` INT NOT NULL DEFAULT 0 COMMENT '배정 시 세션 경험치',
    `agency_exp` INT NOT NULL DEFAULT 0 COMMENT '배정 시 기획사 경험치',
    `awarded_exp` INT DEFAULT NULL COMMENT '성장 한계 적용 후 실제 증가량',
    `before_rank` TINYINT DEFAULT NULL COMMENT '정산 직전 세션 랭크',
    `after_rank` TINYINT DEFAULT NULL COMMENT '정산 직후 세션 랭크',
    `started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IN_PROGRESS',
    `paid_at` TIMESTAMP NULL DEFAULT NULL COMMENT '보수를 준 시각. 한 번만',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `active_artist_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `status` = 'IN_PROGRESS' THEN `artist_id` ELSE NULL END) STORED,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_gig_assignment_active_artist` (`active_artist_id`),
    KEY `idx_gig_assignment_agency` (`agency_id`, `status`),
    KEY `idx_gig_due` (`status`, `ends_at`),
    CONSTRAINT `fk_gig_assignment_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_gig_assignment_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_gig_assignment_gig` FOREIGN KEY (`gig_id`) REFERENCES `gig` (`id`),
    CONSTRAINT `ck_gig_assignment_status` CHECK (`status` IN ('IN_PROGRESS', 'DONE')),
    CONSTRAINT `ck_gig_assignment_time` CHECK (`ends_at` > `started_at`),
    CONSTRAINT `ck_gig_assignment_exp` CHECK (exp_gain >= 0 AND agency_exp >= 0 AND awarded_exp BETWEEN 0 AND exp_gain),
    CONSTRAINT `ck_gig_assignment_paid` CHECK (`status` = 'DONE' OR `paid_at` IS NULL)
) ENGINE=InnoDB;

-- 제작 · 발매 · 해금
CREATE TABLE `production` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `genre_id` BIGINT NOT NULL,
    `target_song_id` BIGINT NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IN_PROGRESS',
    `cost` BIGINT NOT NULL,
    `started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NOT NULL,
    `active_slot` TINYINT GENERATED ALWAYS AS
        (CASE WHEN `status` IN ('IN_PROGRESS', 'DONE') THEN 1 ELSE NULL END) VIRTUAL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_production_active` (`agency_id`, `active_slot`),
    UNIQUE KEY `uq_production_context` (`id`, `agency_id`, `genre_id`),
    CONSTRAINT `fk_production_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_production_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `fk_production_song` FOREIGN KEY (`target_song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `ck_production_status` CHECK (`status` IN ('IN_PROGRESS', 'DONE', 'RELEASED', 'CANCELLED')),
    CONSTRAINT `ck_production_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_production_time` CHECK (`ends_at` >= `started_at`)
) ENGINE=InnoDB;

CREATE TABLE `production_slot` (
    `production_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `rank_snapshot` TINYINT NOT NULL COMMENT '제작 시작 때 담당자 랭크 0~3. 평점 보정과 스템 단계에 쓴다',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`production_id`, `session_id`),
    UNIQUE KEY `uq_production_slot_artist` (`production_id`, `artist_id`),
    CONSTRAINT `fk_production_slot_production` FOREIGN KEY (`production_id`) REFERENCES `production` (`id`),
    CONSTRAINT `fk_production_slot_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `fk_production_slot_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `ck_production_slot_rank` CHECK (`rank_snapshot` BETWEEN 0 AND 3)
) ENGINE=InnoDB;

CREATE TABLE `release` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `production_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `genre_id` BIGINT NOT NULL,
    `cover_key` VARCHAR(255) NOT NULL COMMENT '장르별 커버 프리셋 중 하나',
    `filled_sessions` INT NOT NULL,
    `score` INT NOT NULL,
    `revenue` BIGINT NOT NULL COMMENT '최근 같은 장르 발매에 따른 감소 (D-13) 적용 뒤 값',
    `streak_penalty_percent` TINYINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '발매 당시 같은 장르 연속 발매 감소율(%)',
    `unlock_passed` BOOLEAN NOT NULL,
    `released_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_release_production` (`production_id`),
    UNIQUE KEY `uq_release_agency` (`id`, `agency_id`),
    CONSTRAINT `fk_release_production` FOREIGN KEY (`production_id`, `agency_id`, `genre_id`)
        REFERENCES `production` (`id`, `agency_id`, `genre_id`),
    CONSTRAINT `fk_release_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_release_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `ck_release_sessions` CHECK (`filled_sessions` BETWEEN 0 AND 4),
    CONSTRAINT `ck_release_revenue` CHECK (`revenue` >= 0),
    CONSTRAINT `ck_release_unlock` CHECK (
        `unlock_passed` IN (0, 1) AND (`unlock_passed` = 0 OR `filled_sessions` = 4)
    )
) ENGINE=InnoDB;

CREATE TABLE `unlocked_song` (
    `agency_id` BIGINT NOT NULL,
    `song_id` BIGINT NOT NULL,
    `release_id` BIGINT NOT NULL,
    `unlocked_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`agency_id`, `song_id`),
    UNIQUE KEY `uq_unlocked_song_release` (`release_id`),
    CONSTRAINT `fk_unlocked_song_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_unlocked_song_song` FOREIGN KEY (`song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `fk_unlocked_song_release` FOREIGN KEY (`release_id`, `agency_id`)
        REFERENCES `release` (`id`, `agency_id`)
) ENGINE=InnoDB;

-- 경매
CREATE TABLE `auction_round` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `opens_at` TIMESTAMP NOT NULL,
    `closes_at` TIMESTAMP NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'SCHEDULED',
    `extend_count` TINYINT NOT NULL DEFAULT 0 COMMENT '마감 직전 입찰로 연장한 횟수 (D-38)',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `notice_sent_at` TIMESTAMP NULL DEFAULT NULL COMMENT '개장 예고를 발행한 시각',
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_auction_round_opens` (`opens_at`),
    KEY `idx_auction_round_status_open` (`status`, `opens_at`),
    CONSTRAINT `ck_auction_round_status` CHECK (`status` IN ('SCHEDULED', 'OPEN', 'SETTLING', 'CLOSED')),
    CONSTRAINT `ck_auction_round_extend` CHECK (`extend_count` BETWEEN 0 AND 5),
    CONSTRAINT `ck_auction_round_duration` CHECK (TIMESTAMPDIFF(SECOND, `opens_at`, `closes_at`) = 600 + 30 * `extend_count`)
) ENGINE=InnoDB;

CREATE TABLE `auction_lot` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `round_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `main_session_id` BIGINT NOT NULL COMMENT '출품 시 주력 세션',
    `start_price` BIGINT NOT NULL,
    `current_price` BIGINT NOT NULL,
    `top_bid_id` BIGINT NULL,
    `winner_agency_id` BIGINT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'OPEN',
    `version` INT NOT NULL DEFAULT 0,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_auction_lot_artist` (`artist_id`),
    UNIQUE KEY `uq_auction_lot_round_winner` (`round_id`, `winner_agency_id`),
    UNIQUE KEY `uq_auction_lot_round` (`id`, `round_id`),
    CONSTRAINT `fk_auction_lot_round` FOREIGN KEY (`round_id`) REFERENCES `auction_round` (`id`),
    CONSTRAINT `fk_auction_lot_winner` FOREIGN KEY (`winner_agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_auction_lot_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_auction_lot_main_session` FOREIGN KEY (`main_session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_auction_lot_prices` CHECK (`start_price` >= 0 AND `current_price` >= 0),
    CONSTRAINT `ck_auction_lot_status` CHECK (`status` IN ('OPEN', 'SOLD', 'UNSOLD'))
) ENGINE=InnoDB;

CREATE TABLE `bid` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `lot_id` BIGINT NOT NULL,
    `round_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `amount` BIGINT NOT NULL COMMENT '묶인 금액 합계. 최고가인 출품에 다시 입찰하면 차액만 더 묶고 이 값을 올린다 (D-35)',
    `status` VARCHAR(16) NOT NULL,
    `raised_at` TIMESTAMP NULL DEFAULT NULL COMMENT '마지막으로 금액을 올린 시각',
    `outbid_at` TIMESTAMP NULL DEFAULT NULL,
    `top_slot` TINYINT GENERATED ALWAYS AS
        (CASE WHEN `status` = 'TOP' THEN 1 ELSE NULL END) VIRTUAL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_bid_round_agency_top` (`round_id`, `agency_id`, `top_slot`),
    UNIQUE KEY `uq_bid_lot_top` (`lot_id`, `top_slot`),
    UNIQUE KEY `uq_bid_id_lot` (`id`, `lot_id`),
    CONSTRAINT `fk_bid_lot` FOREIGN KEY (`lot_id`, `round_id`) REFERENCES `auction_lot` (`id`, `round_id`),
    CONSTRAINT `fk_bid_round` FOREIGN KEY (`round_id`) REFERENCES `auction_round` (`id`),
    CONSTRAINT `fk_bid_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_bid_amount` CHECK (`amount` >= 0),
    CONSTRAINT `ck_bid_status` CHECK (`status` IN ('TOP', 'OUTBID', 'WON'))
) ENGINE=InnoDB;

-- 출품 등록 시에는 최고 입찰이 없다. 입찰을 생성한 후 같은 출품의 입찰만 연결할 수 있다.
ALTER TABLE `auction_lot`
    ADD CONSTRAINT `fk_auction_lot_top_bid` FOREIGN KEY (`top_bid_id`, `id`)
        REFERENCES `bid` (`id`, `lot_id`);

-- 우편 · 재화 · 아이템

CREATE TABLE `item` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(64) NOT NULL,
    `name` VARCHAR(100) NOT NULL,
    `type` VARCHAR(40) NULL COMMENT '아이템 분류가 정해지면 설정',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_item_code` (`code`)
) ENGINE=InnoDB;

CREATE TABLE `mail` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `type` VARCHAR(32) NOT NULL,
    `title` VARCHAR(200) NOT NULL,
    `currency_amount` BIGINT NOT NULL DEFAULT 0,
    `item_id` BIGINT NULL,
    `item_qty` INT NOT NULL DEFAULT 0,
    `source_type` VARCHAR(40) NOT NULL,
    `source_id` BIGINT NOT NULL,
    `expires_at` TIMESTAMP NULL DEFAULT NULL,
    `claimed_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_mail_source` (`source_type`, `source_id`),
    KEY `idx_mail_agency_claimed` (`agency_id`, `claimed_at`),
    CONSTRAINT `fk_mail_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_mail_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_mail_type` CHECK (`type` IN ('AUCTION_REFUND', 'ADMIN_GRANT', 'REWARD')),
    CONSTRAINT `ck_mail_currency` CHECK (`currency_amount` >= 0),
    CONSTRAINT `ck_mail_item_qty` CHECK ((`item_id` IS NULL AND `item_qty` = 0)
                                         OR (`item_id` IS NOT NULL AND `item_qty` > 0)),
    CONSTRAINT `ck_mail_refund_expiry` CHECK (`type` <> 'AUCTION_REFUND' OR `expires_at` IS NULL)
) ENGINE=InnoDB;

CREATE TABLE `currency_ledger` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `delta` BIGINT NOT NULL COMMENT '획득은 양수, 지출은 음수',
    `balance_after` BIGINT NOT NULL,
    `reason` VARCHAR(64) NOT NULL,
    `ref_type` VARCHAR(40) NULL,
    `ref_id` BIGINT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_currency_ledger_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_currency_ledger_balance` CHECK (`balance_after` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `item_inventory` (
    `agency_id` BIGINT NOT NULL,
    `item_id` BIGINT NOT NULL,
    `quantity` INT NOT NULL DEFAULT 0,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`agency_id`, `item_id`),
    CONSTRAINT `fk_item_inventory_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_item_inventory_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_item_inventory_quantity` CHECK (`quantity` >= 0)
) ENGINE=InnoDB;

-- 공통 · 운영

CREATE TABLE `notification` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `type` VARCHAR(64) NOT NULL,
    `message` VARCHAR(500) NOT NULL,
    `link_target` VARCHAR(255) NULL,
    `read_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_notification_agency_created` (`agency_id`, `created_at`),
    CONSTRAINT `fk_notification_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`)
) ENGINE=InnoDB;

CREATE TABLE `chart_entry` (
    `week_start` TIMESTAMP NOT NULL,
    `genre_id` BIGINT NOT NULL COMMENT '0은 전체 차트, 그 외에는 장르 ID',
    `rank` INT NOT NULL,
    `release_id` BIGINT NOT NULL,
    `popularity` INT NOT NULL COMMENT '평점 50%와 매출 50%를 반영한 값',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`week_start`, `genre_id`, `rank`),
    CONSTRAINT `fk_chart_entry_release` FOREIGN KEY (`release_id`) REFERENCES `release` (`id`),
    CONSTRAINT `ck_chart_entry_genre` CHECK (`genre_id` >= 0),
    CONSTRAINT `ck_chart_entry_rank` CHECK (`rank` >= 1)
) ENGINE=InnoDB;

CREATE TABLE `admin_user` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `login_id` VARCHAR(100) NOT NULL,
    `password_hash` VARCHAR(255) NOT NULL,
    `role` VARCHAR(16) NOT NULL COMMENT 'VIEWER 조회 전용, OPERATOR 지급 · 회수 · 제재, ADMIN 운영자 계정 관리 (D-53)',
    `enabled` BOOLEAN NOT NULL DEFAULT TRUE COMMENT '끄면 발급된 토큰도 바로 막힌다',
    `last_login_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_admin_user_login_id` (`login_id`),
    CONSTRAINT `ck_admin_user_role` CHECK (`role` IN ('VIEWER', 'OPERATOR', 'ADMIN'))
) ENGINE=InnoDB;

CREATE TABLE `admin_audit_log` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `admin_id` BIGINT NOT NULL,
    `target_agency_id` BIGINT NOT NULL,
    `action` VARCHAR(16) NOT NULL,
    `currency_delta` BIGINT NOT NULL DEFAULT 0,
    `item_id` BIGINT NULL,
    `item_qty` INT NOT NULL DEFAULT 0,
    `reason` VARCHAR(500) NOT NULL,
    `before_value` BIGINT NOT NULL,
    `after_value` BIGINT NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_admin_audit_log_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_admin_audit_log_agency` FOREIGN KEY (`target_agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_admin_audit_log_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_admin_audit_log_action` CHECK (`action` IN ('GRANT', 'REVOKE')),
    CONSTRAINT `ck_admin_audit_log_reason` CHECK (CHAR_LENGTH(TRIM(`reason`)) > 0),
    CONSTRAINT `ck_admin_audit_log_item_qty` CHECK ((`item_id` IS NULL AND `item_qty` = 0) OR (`item_id` IS NOT NULL AND `item_qty` > 0))
) ENGINE=InnoDB;

CREATE TABLE `account_sanction` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `admin_id` BIGINT NOT NULL,
    `kind` VARCHAR(16) NOT NULL COMMENT 'WARNING 경고, SUSPEND 기간 정지, BAN 영구 정지, LIFT 해제 (D-53)',
    `reason` VARCHAR(500) NOT NULL,
    `starts_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NULL DEFAULT NULL COMMENT '기간 정지만',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_account_sanction_user` (`user_id`, `created_at`),
    CONSTRAINT `fk_account_sanction_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`),
    CONSTRAINT `fk_account_sanction_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `ck_account_sanction_kind` CHECK (`kind` IN ('WARNING', 'SUSPEND', 'BAN', 'LIFT')),
    CONSTRAINT `ck_account_sanction_reason` CHECK (CHAR_LENGTH(TRIM(`reason`)) > 0),
    CONSTRAINT `ck_account_sanction_period` CHECK ((`kind` = 'SUSPEND' AND `ends_at` > `starts_at`) OR (`kind` <> 'SUSPEND' AND `ends_at` IS NULL))
) ENGINE=InnoDB;

CREATE TABLE `game_config` (
    `key` VARCHAR(100) NOT NULL,
    `value` VARCHAR(1024) NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`key`)
) ENGINE=InnoDB;

CREATE TABLE `login_history` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `login_date` DATE NOT NULL,
    `first_login_at` TIMESTAMP NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_login_history_user_date` (`user_id`, `login_date`),
    CONSTRAINT `fk_login_history_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`)
) ENGINE=InnoDB;

-- 운영 콘솔 (FR-015, V20261216_1000__ops_console.sql). 경보 규칙 9개의 기본값은 마이그레이션에만 있다.
CREATE INDEX `idx_currency_ledger_created` ON `currency_ledger` (`created_at`);
CREATE INDEX `idx_release_released` ON `release` (`released_at`);
CREATE INDEX `idx_production_due` ON `production` (`status`, `ends_at`);

-- Switches read on every player request (cached a few seconds): maintenance window and per-feature locks.
CREATE TABLE `ops_setting` (
    `key` VARCHAR(40) NOT NULL,
    `value` TEXT NOT NULL COMMENT 'JSON',
    `updated_by` BIGINT DEFAULT NULL,
    `updated_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (`key`),
    CONSTRAINT `fk_ops_setting_admin` FOREIGN KEY (`updated_by`) REFERENCES `admin_user` (`id`)
) ENGINE=InnoDB;

-- One row per minute and server: the history behind the live charts. Deleted after 60 days.
CREATE TABLE `ops_minute` (
    `minute_at` TIMESTAMP NOT NULL,
    `instance` VARCHAR(64) NOT NULL,
    `requests` INT NOT NULL,
    `client_errors` INT NOT NULL,
    `server_errors` INT NOT NULL,
    `p50_ms` DOUBLE NOT NULL,
    `p95_ms` DOUBLE NOT NULL,
    `p99_ms` DOUBLE NOT NULL,
    `sql_count` INT NOT NULL,
    `online` INT NOT NULL COMMENT '최근 5분 안에 요청한 유저 수',
    `heap_mb` INT NOT NULL,
    `cpu` DOUBLE NOT NULL COMMENT '0~1',
    `db_active` INT NOT NULL,
    PRIMARY KEY (`minute_at`, `instance`)
) ENGINE=InnoDB;

CREATE TABLE `ops_alert_rule` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `name` VARCHAR(80) NOT NULL,
    `metric` VARCHAR(40) NOT NULL,
    `comparator` VARCHAR(2) NOT NULL,
    `threshold` DOUBLE NOT NULL,
    `for_seconds` INT NOT NULL DEFAULT 0 COMMENT '이 시간 동안 계속 넘어야 인시던트를 연다',
    `severity` VARCHAR(8) NOT NULL,
    `enabled` BOOLEAN NOT NULL DEFAULT TRUE,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_ops_rule_comparator` CHECK (`comparator` IN ('GT', 'LT')),
    CONSTRAINT `ck_ops_rule_severity` CHECK (`severity` IN ('INFO', 'WARN', 'CRIT')),
    CONSTRAINT `ck_ops_rule_for` CHECK (`for_seconds` BETWEEN 0 AND 86400)
) ENGINE=InnoDB;

CREATE TABLE `ops_incident` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `rule_id` BIGINT NOT NULL,
    `title` VARCHAR(160) NOT NULL,
    `metric` VARCHAR(40) NOT NULL,
    `severity` VARCHAR(8) NOT NULL,
    `status` VARCHAR(8) NOT NULL DEFAULT 'OPEN',
    `threshold` DOUBLE NOT NULL,
    `opened_value` DOUBLE NOT NULL,
    `peak_value` DOUBLE NOT NULL,
    `opened_at` TIMESTAMP NOT NULL,
    `acked_at` TIMESTAMP NULL DEFAULT NULL,
    `acked_by` BIGINT DEFAULT NULL,
    `resolved_at` TIMESTAMP NULL DEFAULT NULL,
    `open_rule_id` BIGINT GENERATED ALWAYS AS (CASE WHEN `status` <> 'RESOLVED' THEN `rule_id` ELSE NULL END) STORED,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_ops_incident_open` (`open_rule_id`) COMMENT '규칙 하나에 열린 인시던트는 하나',
    KEY `idx_ops_incident_opened` (`opened_at`),
    CONSTRAINT `fk_ops_incident_rule` FOREIGN KEY (`rule_id`) REFERENCES `ops_alert_rule` (`id`),
    CONSTRAINT `fk_ops_incident_admin` FOREIGN KEY (`acked_by`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `ck_ops_incident_status` CHECK (`status` IN ('OPEN', 'ACK', 'RESOLVED'))
) ENGINE=InnoDB;

CREATE TABLE `ops_incident_note` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `incident_id` BIGINT NOT NULL,
    `admin_id` BIGINT DEFAULT NULL COMMENT 'NULL이면 시스템',
    `body` VARCHAR(1000) NOT NULL,
    `created_at` TIMESTAMP(3) NOT NULL,
    PRIMARY KEY (`id`),
    KEY `idx_ops_incident_note` (`incident_id`, `id`),
    CONSTRAINT `fk_ops_note_incident` FOREIGN KEY (`incident_id`) REFERENCES `ops_incident` (`id`),
    CONSTRAINT `fk_ops_note_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`)
) ENGINE=InnoDB;

-- Balance patches: draft, review by a second operator, apply now or at a time, roll back.
CREATE TABLE `balance_patch` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `title` VARCHAR(120) NOT NULL,
    `note` VARCHAR(2000) NOT NULL DEFAULT '',
    `status` VARCHAR(12) NOT NULL DEFAULT 'DRAFT',
    `author_id` BIGINT NOT NULL,
    `reviewer_id` BIGINT DEFAULT NULL,
    `review_note` VARCHAR(500) DEFAULT NULL,
    `reviewed_at` TIMESTAMP NULL DEFAULT NULL,
    `apply_at` TIMESTAMP NULL DEFAULT NULL COMMENT '예약 시각. 비어 있으면 바로 적용',
    `applied_at` TIMESTAMP NULL DEFAULT NULL,
    `applied_by` BIGINT DEFAULT NULL,
    `rollback_of` BIGINT DEFAULT NULL,
    `forecast` MEDIUMTEXT DEFAULT NULL COMMENT '검토 요청 때의 시뮬레이션 요약 (JSON)',
    `failure` VARCHAR(500) DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_balance_patch_due` (`status`, `apply_at`),
    CONSTRAINT `fk_patch_author` FOREIGN KEY (`author_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_patch_reviewer` FOREIGN KEY (`reviewer_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_patch_applied_by` FOREIGN KEY (`applied_by`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_patch_rollback` FOREIGN KEY (`rollback_of`) REFERENCES `balance_patch` (`id`),
    CONSTRAINT `ck_patch_status` CHECK (`status` IN ('DRAFT', 'REVIEW', 'REJECTED', 'SCHEDULED', 'APPLIED', 'ROLLED_BACK', 'FAILED', 'CANCELLED'))
) ENGINE=InnoDB;

CREATE TABLE `balance_patch_change` (
    `patch_id` BIGINT NOT NULL,
    `target` VARCHAR(140) NOT NULL COMMENT 'config:<key>, song:<id>:<column>, gig:<id>:<column>',
    `old_value` VARCHAR(1024) NOT NULL COMMENT '초안을 만들 때의 값. 적용할 때 다르면 멈춘다',
    `new_value` VARCHAR(1024) NOT NULL,
    PRIMARY KEY (`patch_id`, `target`),
    CONSTRAINT `fk_patch_change` FOREIGN KEY (`patch_id`) REFERENCES `balance_patch` (`id`)
) ENGINE=InnoDB;

-- Mail or notice to many agencies at once.
CREATE TABLE `ops_campaign` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `kind` VARCHAR(8) NOT NULL,
    `title` VARCHAR(100) NOT NULL COMMENT '우편 제목 또는 공지 첫 문장',
    `body` VARCHAR(380) NOT NULL DEFAULT '' COMMENT '공지 본문. 우편에는 쓰지 않는다',
    `currency_amount` BIGINT NOT NULL DEFAULT 0,
    `item_id` BIGINT DEFAULT NULL,
    `item_qty` INT NOT NULL DEFAULT 0,
    `segment` VARCHAR(1000) NOT NULL COMMENT '대상 조건 (JSON)',
    `reason` VARCHAR(500) NOT NULL,
    `status` VARCHAR(10) NOT NULL DEFAULT 'SCHEDULED',
    `send_at` TIMESTAMP NOT NULL,
    `target_count` INT NOT NULL DEFAULT 0,
    `sent_count` INT NOT NULL DEFAULT 0,
    `author_id` BIGINT NOT NULL,
    `finished_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_ops_campaign_due` (`status`, `send_at`),
    CONSTRAINT `fk_campaign_author` FOREIGN KEY (`author_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_campaign_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_campaign_kind` CHECK (`kind` IN ('MAIL', 'NOTICE')),
    CONSTRAINT `ck_campaign_status` CHECK (`status` IN ('SCHEDULED', 'SENDING', 'DONE', 'CANCELLED')),
    CONSTRAINT `ck_campaign_gift` CHECK (`kind` = 'NOTICE' OR `currency_amount` > 0 OR `item_qty` > 0)
) ENGINE=InnoDB;

-- The recipient list is fixed when sending starts. Its id is the mail source, so a retry never sends twice.
CREATE TABLE `ops_campaign_target` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `campaign_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `sent` BOOLEAN NOT NULL DEFAULT FALSE,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_campaign_target` (`campaign_id`, `agency_id`),
    KEY `idx_campaign_unsent` (`campaign_id`, `sent`, `id`),
    CONSTRAINT `fk_campaign_target` FOREIGN KEY (`campaign_id`) REFERENCES `ops_campaign` (`id`),
    CONSTRAINT `fk_campaign_target_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`)
) ENGINE=InnoDB;

-- Suspicious behaviour found by the detector. A person decides; nothing is sanctioned automatically.
CREATE TABLE `ops_risk_case` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `kind` VARCHAR(24) NOT NULL,
    `score` INT NOT NULL COMMENT '0~100',
    `evidence` VARCHAR(1000) NOT NULL COMMENT 'JSON',
    `status` VARCHAR(10) NOT NULL DEFAULT 'OPEN',
    `hits` INT NOT NULL DEFAULT 1,
    `first_seen_at` TIMESTAMP NOT NULL,
    `last_seen_at` TIMESTAMP NOT NULL,
    `closed_at` TIMESTAMP NULL DEFAULT NULL,
    `closed_by` BIGINT DEFAULT NULL,
    `close_note` VARCHAR(500) DEFAULT NULL,
    `open_user_id` BIGINT GENERATED ALWAYS AS (CASE WHEN `status` = 'OPEN' THEN `user_id` ELSE NULL END) STORED,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_risk_open` (`open_user_id`, `kind`),
    KEY `idx_risk_user` (`user_id`, `last_seen_at`),
    CONSTRAINT `fk_risk_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`),
    CONSTRAINT `fk_risk_admin` FOREIGN KEY (`closed_by`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `ck_risk_status` CHECK (`status` IN ('OPEN', 'DISMISSED', 'SANCTIONED'))
) ENGINE=InnoDB;

-- Everything an operator changes, in one chain: hash = SHA-256(previous hash + this row). Editing or deleting an old
-- row breaks every hash after it, and the console can check the whole chain.
CREATE TABLE `ops_audit` (
    `id` BIGINT NOT NULL,
    `at` TIMESTAMP(3) NOT NULL,
    `admin_id` BIGINT DEFAULT NULL COMMENT 'NULL이면 예약 작업',
    `action` VARCHAR(40) NOT NULL,
    `target_type` VARCHAR(24) NOT NULL,
    `target_id` VARCHAR(64) NOT NULL,
    `summary` VARCHAR(300) NOT NULL,
    `detail` TEXT NOT NULL COMMENT 'JSON',
    `prev_hash` CHAR(64) NOT NULL,
    `hash` CHAR(64) NOT NULL,
    PRIMARY KEY (`id`),
    KEY `idx_ops_audit_target` (`target_type`, `target_id`),
    KEY `idx_ops_audit_admin` (`admin_id`, `id`),
    CONSTRAINT `fk_ops_audit_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`)
) ENGINE=InnoDB;

-- The end of the chain. Locking this row keeps ids gapless and the order single.
CREATE TABLE `ops_audit_head` (
    `one` TINYINT NOT NULL DEFAULT 1,
    `last_id` BIGINT NOT NULL,
    `last_hash` CHAR(64) NOT NULL,
    PRIMARY KEY (`one`),
    CONSTRAINT `ck_ops_audit_head` CHECK (`one` = 1)
) ENGINE=InnoDB;
INSERT INTO `ops_audit_head` (`last_id`, `last_hash`) VALUES (0, REPEAT('0', 64));

-- 앱 사용 기록과 트래픽. 유저가 입력한 글자는 저장하지 않는다.
CREATE TABLE `play_session` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `client_key` CHAR(32) NOT NULL COMMENT '앱이 만든 세션 번호(UUID)',
    `user_id` BIGINT NOT NULL,
    `platform` VARCHAR(12) NOT NULL,
    `app_version` VARCHAR(16) NOT NULL,
    `device` VARCHAR(60) NOT NULL DEFAULT '',
    `os` VARCHAR(60) NOT NULL DEFAULT '',
    `started_at` TIMESTAMP(3) NOT NULL,
    `last_at` TIMESTAMP(3) NOT NULL COMMENT '마지막으로 소식이 온 시각',
    `play_ms` BIGINT NOT NULL DEFAULT 0 COMMENT '앱이 앞에 떠 있던 시간',
    `foreground` BOOLEAN NOT NULL DEFAULT TRUE,
    `screen` VARCHAR(40) NOT NULL DEFAULT '' COMMENT '지금(끝났다면 마지막) 화면',
    `last_seq` INT NOT NULL DEFAULT 0 COMMENT '저장한 마지막 사건 번호. 다시 온 묶음을 거른다',
    `screens` INT NOT NULL DEFAULT 0,
    `taps` INT NOT NULL DEFAULT 0,
    `api_errors` INT NOT NULL DEFAULT 0,
    `exceptions` INT NOT NULL DEFAULT 0,
    `crashed` BOOLEAN NOT NULL DEFAULT FALSE COMMENT '앱이 앞에 떠 있다가 종료 신호 없이 끊겼다',
    `start_ms` INT DEFAULT NULL COMMENT '앱을 켜서 첫 화면까지 걸린 시간',
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_play_session_key` (`client_key`),
    KEY `idx_play_session_user` (`user_id`, `started_at`),
    KEY `idx_play_session_started` (`started_at`),
    KEY `idx_play_session_last` (`last_at`),
    CONSTRAINT `fk_play_session_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`)
) ENGINE=InnoDB;

-- Raw events, deleted after 30 days. The meaning of ms, value and extra depends on the kind:
--   SCREEN     name = screen opened, prev = screen left, ms = time spent on the screen left
--   TAP        name = button, prev = screen, detail = its caption
--   API_ERROR  name = method and path, prev = screen, value = status (0: no connection), ms = waited, detail = code
--   EXCEPTION  name = type and message, prev = screen, detail = stack
--   PERF       name = screen, value = frames per second, ms = longest frame, extra = memory in MB
--   NET        name = 'api', value = calls, ms = average time the player waited for an answer
--   GUIDE      name = tutorial step reached, prev = step before, ms = time spent on the step before
--   START, PAUSE, RESUME, END, CRASH   the app itself; START ms = time from launch to the first screen
CREATE TABLE `play_event` (
    `session_id` BIGINT NOT NULL,
    `seq` INT NOT NULL,
    `at` TIMESTAMP(3) NOT NULL,
    `kind` VARCHAR(10) NOT NULL,
    `name` VARCHAR(120) NOT NULL,
    `prev` VARCHAR(40) NOT NULL DEFAULT '',
    `ms` INT DEFAULT NULL,
    `value` DOUBLE DEFAULT NULL,
    `extra` INT DEFAULT NULL,
    `detail` VARCHAR(2000) DEFAULT NULL,
    PRIMARY KEY (`session_id`, `seq`),
    KEY `idx_play_event_kind` (`kind`, `at`),
    KEY `idx_play_event_at` (`at`),
    CONSTRAINT `fk_play_event_session` FOREIGN KEY (`session_id`) REFERENCES `play_session` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

-- ops_minute split three ways. One row per minute, server, dimension and name that had requests. Deleted after 60 days.
CREATE TABLE `ops_traffic` (
    `minute_at` TIMESTAMP NOT NULL,
    `instance` VARCHAR(64) NOT NULL,
    `dim` VARCHAR(8) NOT NULL COMMENT 'CHANNEL, CLIENT, STATUS',
    `name` VARCHAR(40) NOT NULL,
    `requests` INT NOT NULL,
    `client_errors` INT NOT NULL,
    `server_errors` INT NOT NULL,
    `p95_ms` DOUBLE NOT NULL,
    `bytes_in` BIGINT NOT NULL,
    `bytes_out` BIGINT NOT NULL,
    PRIMARY KEY (`dim`, `minute_at`, `instance`, `name`),
    KEY `idx_ops_traffic_minute` (`minute_at`),
    CONSTRAINT `ck_ops_traffic_dim` CHECK (`dim` IN ('CHANNEL', 'CLIENT', 'STATUS'))
) ENGINE=InnoDB;

-- AI 매니저 (FR-021). 기획사 · 한국 날짜별 질문 수와 토큰 · 비용. 질문을 AI에 보내기 전에 1을 예약하고, AI가 실패하면 돌려준다.
CREATE TABLE `ai_usage` (
    `agency_id` BIGINT NOT NULL,
    `day` DATE NOT NULL,
    `questions` INT NOT NULL DEFAULT 0,
    `input_tokens` BIGINT NOT NULL DEFAULT 0,
    `output_tokens` BIGINT NOT NULL DEFAULT 0,
    `cache_read_tokens` BIGINT NOT NULL DEFAULT 0,
    `cost_micros` BIGINT NOT NULL DEFAULT 0 COMMENT 'USD × 1,000,000',
    PRIMARY KEY (`agency_id`, `day`),
    KEY `idx_ai_usage_day` (`day`),
    CONSTRAINT `fk_ai_usage_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

-- AI 답변 평가 (좋아요 1 · 아쉬워요 -1). 질문 글자는 AI 서비스의 추적 저장소에만 30일 둔다.
CREATE TABLE `ai_feedback` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `trace_id` VARCHAR(64) NOT NULL,
    `score` TINYINT NOT NULL,
    `reason` VARCHAR(200) DEFAULT NULL,
    `created_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_ai_feedback_trace` (`agency_id`, `trace_id`),
    KEY `idx_ai_feedback_created` (`created_at`),
    CONSTRAINT `fk_ai_feedback_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`) ON DELETE CASCADE,
    CONSTRAINT `ck_ai_feedback_score` CHECK (`score` IN (-1, 1))
) ENGINE=InnoDB;

-- 여러 행에 걸친 게임 규칙
-- 계정/기획사와 기본 시설 3종, 아티스트와 세션별 경험치 6행은 각각 생성 트랜잭션에서 함께 등록한다.
-- 장르의 세션 4개, 곡별 스템 8개(4세션 × 소리 2단계), 경매 회차별 출품 3개는 마스터 등록·회차 개설 시 검증한다.
-- 훈련 완료 시 artist_skill.limit_rank의 끝을 넘지 않게 exp와 훈련 결과(after_exp)를 함께 갱신한다.
-- 발매 시 4세션과 곡별 평점·매출 기준을 검사해 release와 unlocked_song을 함께 기록한다.
-- 우편 수령은 claimed_at IS NULL 조건으로 1행을 갱신한 경우에만 같은 트랜잭션에서 지급한다.
-- 재화 차감은 currency >= 차감액 조건으로 갱신하고 같은 트랜잭션에서 원장에 기록한다.
-- trend_daily는 보류 상태이며, chart_entry.genre_id = 0은 전체 차트를 뜻한다. 빌보드 차트(FR-013)도 보류라 chart_entry는 다음 범위에서 채운다.
-- 아티스트 한 명은 훈련 · 제작 · 일감 중 하나만 한다: artist.status를 IDLE에서만 바꾸는 조건부 갱신으로 막는다.
-- 연습석 · 녹음 부스 수는 시설 레벨(game_config)로 정하고, 진행 중인 training · production · 부스를 쓰는 gig_assignment 수로 검사한다.
-- 같은 장르 연속 발매 감소(D-13)는 release.released_at · genre_id로 최근 발매 수를 세어 계산한다.
-- 돌아온 사이 요약(SCR-027): notification.created_at > 갱신 전 last_login_at 인 알림과 claimed_at IS NULL 인 우편을 읽은 뒤 last_login_at을 갱신한다.
-- release, rank, key는 MySQL 예약어라 역따옴표로 감쌌다. 서버 코드(JPA 등)에서도 따옴표 처리가 필요하다.
```

</details>
