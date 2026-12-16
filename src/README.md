# 개발 코드

> 게임 Unity 6 (Android) · 서버 Spring Boot 4 · Java 21 · DB MySQL 8.4 (AWS RDS) · 운영자 웹
>
> 🟦 김준수 · 🟩 안세영
>
> 기능 하나는 서버 API부터 Unity 화면까지 한 사람이 끝까지 맡는다. 남의 폴더는 고치지 않고, 4장에 정한 메서드만 불러 쓴다.

## 1. 폴더

```text
src/
├─ server/   Spring Boot API     뼈대 🟦
├─ game/     Unity 프로젝트       뼈대 🟩
└─ admin/    운영자 웹            🟦
```

## 2. 기능

### 🟦 김준수

- 계정 · Google 로그인 · 게스트 연동 (FR-001)
- 장르 · 세션 · 제작 · 발매 (FR-005, FR-006)
- 세션별 트랙 재생 (FR-008)
- 해금 · 진열장 · BGM (FR-009)
- 진엔딩 (FR-010)
- 재화 원장 (FR-007 중 재화)
- 어드민 · 통계 · 제재 (FR-015)
- 자리 비운 사이 요약 (FR-019)
- 설정 · 볼륨 (FR-020)
- 서버 뼈대 · DB · AWS 배포

### 🟩 안세영

- 허브 2층 4실 · 기획사 · 시설 (FR-002)
- 영입 (FR-003)
- 육성 · 훈련 (FR-004)
- 일감 (FR-016)
- 스토브리그 경매 (FR-012)
- 우편 · 아이템 (FR-007 중 우편 · 아이템)
- 앱 안 알림 · 알림함 (FR-018)
- 튜토리얼 (FR-017)
- Unity 뼈대 · HUD · 빌드

세로 화면(FR-020)은 각자 자기 화면을 세로에서도 맞춘다.

## 3. 테이블 주인

테이블을 만들고 고치는 사람이다. 다른 사람은 읽기만 하고, 값을 바꿀 때는 4장의 메서드를 부른다.

### 🟦 김준수 · 29개

- 계정 · 운영: user_account, login_history, admin_user, admin_audit_log, account_sanction, game_config, ops_*, balance_patch, balance_patch_change
- 음악 마스터: session, genre, genre_session, song, song_stem
- 제작 · 발매: production, production_slot, release, unlocked_song
- 재화: currency_ledger
- 보류: chart_entry

### 🟩 안세영 · 15개

- 기획사: agency, facility
- 아티스트: artist, artist_skill, recruit_candidate, training
- 일감: gig, gig_assignment
- 경매: auction_round, auction_lot, bid
- 우편 · 아이템: mail, item, item_inventory
- 알림: notification

`agency.currency`는 agency 테이블에 있지만 🟦 지갑 메서드로만 바꾼다.

## 4. 서로 부르는 메서드

기능 작업 전에 둘 다 빈 구현을 먼저 master에 올린다. 그다음부터는 서로 기다리지 않는다.

### 🟦 김준수가 만든다

| 메서드 | 하는 일 |
| --- | --- |
| `WalletService.spend(agencyId, amount, reason, ref)` | 조건부 차감 + 원장 한 줄. 부족하면 예외 |
| `WalletService.earn(agencyId, amount, reason, ref)` | 지급 + 원장 한 줄 |
| `CurrentAgency` | 로그인한 기획사 번호 |
| `GameClock.now()` | 서버 시각 |
| `GameConfig.get(key)` | 밸런스 값 |
| `ProductionQuery.countBoothUse(agencyId)` | 부스를 쓰는 진행 중 제작 수 |

### 🟩 안세영이 만든다

| 메서드 | 하는 일 |
| --- | --- |
| `ArtistLock.occupy(artistId, status)` | IDLE일 때만 훈련 · 제작 · 일감 상태로 바꿈 |
| `ArtistLock.free(artistId)` | 대기실로 돌려보냄 |
| `ArtistGrowth.rankOf(artistId, sessionId)` | 세션 랭크 0~3 |
| `ArtistGrowth.addExp(artistId, sessionId, exp)` | 경험치 증가 (한계 랭크까지) |
| `AgencyGrowth.addExp(agencyId, exp)` | 기획사 경험치 · 레벨 |
| `AgencyGrowth.revenueMultiplier(agencyId)` | 레벨별 매출 배율 |
| `FacilityQuery.studio(agencyId)` | 부스 수 · 제작 시간 배율 |
| `BoothService.hasFree(agencyId)` | 제작 + 일감을 합쳐 빈 부스가 있는지 |
| `MailService.send(agencyId, type, amount, sourceType, sourceId)` | 우편 보내기. 어드민 지급도 이것을 씀 |
| `MailQuery.countUnclaimed(agencyId)` | 아직 수령할 수 있는 우편 수. 만료 시각부터 제외하고 경매 반환금은 수령 전까지 포함 |
| `NotificationService.push(agencyId, type, linkTarget)` | 알림 만들기 |
| `NotificationQuery.countSince(agencyId, time)` | 지정한 시각 이후에 생긴 알림 수. 읽음 여부와 관계없이 경매 개장 예고와 개장은 제외 |

## 5. 서버 패키지

`src/server/src/main/java/com/musictycoon/`

### 🟦 김준수

- `common`: 설정 · 오류 · 인증 · 시각 · game_config
- `wallet`
- `account`
- `music`
- `production`: 제작 · 발매 · 해금 · 진엔딩
- `summary`
- `admin`: 운영자 API `/admin/api/**`. 🟩 테이블은 이 패키지 안의 읽기 전용 쿼리로만 본다
- `ops`: 운영 콘솔 API `/admin/api/ops/**`. 🟩 테이블은 읽기만 하되 두 가지가 예외다. 전체 우편과 공지는 제목 · 아이템 · 본문이 필요해 `MailService`와 `NotificationService` 대신 `mail`과 `notification`에 500건씩 직접 넣고, 밸런스 패치는 `gig`의 수치를 바꾼다

### 🟩 안세영

- `agency`: 기획사 · 시설 · 부스
- `artist`: 아티스트 · 영입 · 훈련
- `gig`
- `auction`: 입찰 · 마감 정산 배치
- `mail`: 우편 · 아이템
- `notification`
- `tutorial`

API 주소는 패키지 이름을 따른다. 예: `/api/v1/auctions/**`, `/api/v1/productions/**`

요청 · 응답 DTO는 각 기능 패키지 안에 둔다. 공용 DTO 폴더는 만들지 않는다.

## 6. Unity 폴더

`src/game/Assets/_Project/`

### 🟦 김준수

- `Core/Net`: API 호출 · 로그인 토큰
- `Features/Account`
- `Features/Production`
- `Features/Playback`: 스템 동시 재생
- `Features/Unlock`
- `Features/Ending`
- `Features/Settings`
- `Features/Summary`
- `Audio`
- `Video`
- 씬: `Boot`, `Login`

### 🟩 안세영

- `Core/UI`: 화면 열기 · 팝업 · 씬 이동
- `Features/Hub`: 2층 4실 · HUD
- `Features/Facility`
- `Features/Recruit`
- `Features/Artist`
- `Features/Gig`
- `Features/Auction`
- `Features/Mail`
- `Features/Notification`
- `Features/Tutorial`
- `Art`
- 씬: `Hub`
- `ProjectSettings`, `Packages`

### 겹치기 쉬운 곳

| 대상 | 나누는 방법 |
| --- | --- |
| 씬 파일 | 씬은 3개만 둔다. 다른 화면은 모두 프리팹으로 만들고 Hub에서 연다 |
| 녹음실 | 방 그림 · 배치는 🟩, 방 안의 제작 화면 프리팹은 🟦. Hub는 `UIRouter.Open("Production")`으로 연다 |
| HUD | 🟩. 재화 값은 🟦 API에서 받고, 버튼은 우편 · 알림(🟩), 설정(🟦) 화면을 연다 |
| 튜토리얼 | 🟩. 제작 · 발매 화면이 보내는 이벤트(`ProductionEvents`)를 듣기만 하고 그 화면은 고치지 않는다 |
| 패키지 추가 | 세영에게 요청한다 |

## 7. 같이 쓰는 파일

주인만 고친다. 다른 사람은 MR 설명에 적어서 요청한다.

| 파일 | 주인 |
| --- | --- |
| `build.gradle` · `application.yml` · `compose.yaml` · `Dockerfile` | 🟦 |
| `ProjectSettings/` · `Packages/manifest.json` · `.gitattributes` (Git LFS) | 🟩 |
| `docs/05-data/schema.sql` | 각자 자기 테이블 블록만 |
| Flyway 마이그레이션 | 각자 자기 테이블만 |

### Flyway 파일 이름

- 첫 파일 `V20261211_0000__baseline.sql`은 지금의 schema.sql이다 (🟦)
- 그다음은 날짜 · 시각을 버전으로 쓴다. 예: `V20261214_1030__auction_extend.sql`
- 로컬에서는 `spring.flyway.out-of-order=true`로 둬서 순서가 엇갈려도 적용되게 한다
- 마이그레이션을 추가한 MR에서 schema.sql도 같이 고친다

## 8. 브랜치 · MR

- 브랜치: `feat/junsu-<기능>`, `feat/seyoung-<기능>`
- master에 바로 push하지 않는다. MR로 합치고 상대가 훑어본다
- 남의 폴더를 고쳐야 하면 MR 설명에 적고 주인이 승인한다
- 하루 한 번 이상 master를 받아 충돌을 일찍 본다

## 9. 시작 순서

1. 🟦 서버 뼈대 + baseline 마이그레이션 + `common` · `wallet` 빈 구현
2. 🟩 Unity 프로젝트 + `Core/UI` + Hub 빈 씬
3. 둘 다 4장의 메서드를 빈 구현으로 master에 올림
4. 그 뒤 각자 기능 작업

## 10. WBS와 달라진 점

- 게스트 시작 · 진행 저장(WBS 3.5)을 🟩에서 🟦로 옮김. 로그인 · 제재 · 게스트 연동을 한 사람이 맡아야 인증 코드가 겹치지 않는다
- 새로 생긴 일: 어드민 · 요약 · 설정(🟦), 일감 · 튜토리얼 · 알림(🟩)
