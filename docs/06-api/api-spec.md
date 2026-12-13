# API 명세서 상세

## 허브 조회

세 엔드포인트는 인증된 현재 계정의 기획사를 기준으로 조회한다. 요청 헤더는 `Authorization: Bearer <access-token>`이다. 클라이언트가 기획사 ID를 지정하지 않는다. 인증되지 않은 요청은 401, 접근 가능한 기획사가 없는 경우는 403을 반환한다.

| 메서드·경로 | 응답 예시 | 조회 기준 |
| --- | --- | --- |
| `GET /api/v1/hub/hud` | `{"balance":4200,"unclaimedMail":2,"notifications":3}` | 지갑 잔액, 지금 수령 가능한 우편 수, 읽지 않은 알림 수를 반환한다. 우편은 `claimed_at IS NULL AND (expires_at IS NULL OR expires_at > 서버 시각)`, 알림은 `read_at IS NULL`로 집계한다. |
| `GET /api/v1/hub/recruit-candidates` | `{"items":[{"id":1,"name":"윤하람","cost":0,"requiredLevel":1}]}` | 자기 기획사에 열려 있고 만료되지 않은 미소유 후보를 반환한다. |
| `GET /api/v1/hub/production-genres` | `{"items":[{"id":1,"name":"발라드","sessions":["보컬","피아노","스트링","드럼"]}]}` | 공개 장르만 반환하며 장르별 세션은 편성 슬롯 순서로 정렬한다. |

목록 조회 결과가 비어 있으면 `{"items":[]}`를 반환한다. 금액과 건수는 정수이며, 실제 0과 조회 실패는 구분한다.

공용 서버에서 HUD는 `CurrentAgency`로 기획사를 확인하고 `WalletService`와 `MailQuery`로 잔액과 우편 수를 읽는다. 나머지 두 목록은 `HubAccountIdentity`로 인증된 사용자를 확인한다. [로컬 시연 서버](../../tools/hub-preview/)는 더미 계정과 테스트 재화를 사용한다.

## 일반 유료 영입

기본 경로는 `/api/v1/artists/recruit`이다. 인증된 기획사가 하람을 영입했거나 기존 밴드를 보유한 뒤 사용할 수 있다. 세 요청 모두 현재 후보와 보유 명단을 반환한다.

| 메서드·경로 | 요청 본문 | 처리 |
| --- | --- | --- |
| `POST /open` | 없음 | 최초 조회 또는 30분 만료 시 무료로 다음 후보를 만든다. 나머지는 기존 목록을 유지한다. |
| `POST /confirm` | `{"candidateId":12,"expectedCost":250}` | 현재 목록의 후보를 한 번만 영입한다. 같은 목록에서 같은 금액으로 재요청하면 계약된 상태를 반환한다. |
| `POST /refresh` | `{"boardId":8,"expectedCost":50}` | 현재 목록과 교체 비용이 일치할 때 미계약 후보를 교체한다. 같은 목록 번호로 두 번 결제할 수 없다. |

- `boardId`는 교체 전까지 고정된 목록 번호다. `remainingSeconds`, `refreshCost`는 무료 교체까지 남은 초와 즉시 교체 비용이다. `balance`, `agencyLevel`, `ownedCount`, `capacity`로 현재 잔액, 기획사 레벨, 보유 인원과 정원을 확인한다.
- `roster[]`는 소속 아티스트의 `artistId`, `name`, `potentialGrade`를 담는다. `items[]`는 이 세 필드에 후보 번호 `id`, `cost`, `requiredLevel`, `recruited`, 여섯 세션의 `skills[]`를 추가한다. 각 세션은 `code`, `name`, `exp`, `rank`를 제공한다. 성장 한계는 비공개다.
- `expectedCost`는 사용자가 확인한 금액이다. 서버는 실제 가격과 레벨·정원·잔액을 다시 확인한다. `RECRUIT_BOARD_CHANGED`, `RECRUIT_PRICE_CHANGED`가 오거나 응답을 놓치면 `open`으로 다시 조회한다. 이전 계약을 자동으로 재전송하지 않는다.

## 계정 · 로그인

로그인 없이 부른다. 응답의 `accessToken`을 다른 모든 요청의 `Authorization: Bearer <access-token>`에 넣는다. 토큰은 서버 시각으로 60분 뒤 만료되며, 만료되면 게스트 키로 다시 로그인한다. 오류 본문은 모두 `{"code":"...","message":"..."}`이고 `message`는 화면에 그대로 띄울 수 있다.

| 메서드·경로 | 요청 | 응답 |
| --- | --- | --- |
| `POST /api/v1/auth/guest` | 없음 | 201 `{"userId":1,"accessToken":"…","expiresAt":"2026-12-13T03:00:00Z","guestKey":"…","hasAgency":false}` |
| `POST /api/v1/auth/guest/session` | `{"guestKey":"…"}` | 200 `{"userId":1,"accessToken":"…","expiresAt":"…","previousLoginAt":"2026-12-12T09:00:00Z","hasAgency":true}` |

- 로그인 API는 헤더에 남은 옛 토큰을 무시한다. 만료된 토큰이 있어도 게스트 키로 새 토큰을 받을 수 있다
- `guestKey`는 생성할 때 한 번만 내려준다. 기기에 저장하고, 앱을 다시 열 때 이 키로 로그인한다. 서버는 해시만 보관한다
- `previousLoginAt`은 이번 로그인 직전의 마지막 접속 시각이다. 자리 비운 사이 요약(FR-019)에 쓴다
- `hasAgency`가 false면 기획사 만들기(`POST /api/v1/agency`)로 보낸다

| 오류 | 코드 | 상황 |
| --- | --- | --- |
| 400 | `INVALID_REQUEST` | 본문 형식 오류 |
| 401 | `GUEST_KEY_INVALID` | 없는 게스트 키 |
| 403 | `ACCOUNT_BANNED` | 영구 정지 |
| 403 | `ACCOUNT_SUSPENDED` | 기간 정지. 메시지에 끝나는 시각이 들어 있다. 기간이 지나면 다음 로그인에서 자동으로 풀린다 |
| 403 | `ACCOUNT_RESTRICTED` | (로그인한 뒤의 모든 기획사 API) 토큰을 받은 뒤 운영자가 정지 · 영구 정지했다. 클라이언트는 다시 로그인하고, 그 응답이 사유를 알려 준다 |
| 403 | `NO_AGENCY` | (기획사 API) 아직 기획사를 만들지 않았다 |
| 409 | `INSUFFICIENT_CURRENCY` | (재화를 쓰는 모든 API) 재화 부족 |
| 503 | `GOOGLE_NOT_CONFIGURED` | 서버에 Google 클라이언트 ID가 설정되지 않음 |

### Google 로그인 · 연동

| 메서드·경로 | 요청 | 응답 |
| --- | --- | --- |
| `POST /api/v1/auth/google` | `{"idToken":"…"}` | 게스트 로그인과 같은 형식. 처음이면 계정을 만든다 |
| `POST /api/v1/auth/google/link` | `{"idToken":"…"}` + 게스트의 토큰 | `{"linked":true}`. 이후 게스트 키는 쓸 수 없고 Google로 로그인한다 |

서버가 Google 공개키로 서명 · 만료 · 발급자 · 대상(우리 클라이언트 ID)을 검사한다. 이미 다른 계정에 연결된 Google 계정은 409 `GOOGLE_ALREADY_USED`, 이미 연동한 계정은 409 `ALREADY_LINKED`.

## 기획사 만들기 (준수, SCR-020)

로그인 응답의 `hasAgency`가 false면 이름을 받아 기획사를 만든다. 이름은 바꿀 수 없다.

| 메서드·경로 | 요청 | 응답 |
| --- | --- | --- |
| `GET /api/v1/agency/name-check?name=` | 이름 | `{"name":"별빛 기획","available":true,"message":"사용할 수 있는 이름이에요."}` |
| `POST /api/v1/agency` | `{"name":"별빛 기획"}` | 201 `{"agencyId":3,"name":"별빛 기획","currency":600}` |

- 앞뒤 공백은 지운다. 한글 · 영문 · 숫자, 단어 사이 띄어쓰기 한 칸만, 2~12자
- 시작 재화(`agency.start.currency`, 600)는 원장에 `START_FUNDS`로 남는다. 기획실 · 녹음실 · 연습실을 Lv.1로 만든다
- 금칙어는 `game_config`의 `agency.name.banned` (쉼표 목록, 대소문자 · 띄어쓰기 무시). D-54가 정해지면 바꾼다
- 첫 무료 아티스트는 튜토리얼 영입(세영)이 준다

| 오류 | 코드 |
| --- | --- |
| 400 | `NAME_LENGTH` · `NAME_CHARACTERS` · `NAME_BANNED` |
| 409 | `NAME_TAKEN` · `AGENCY_EXISTS` |
| 403 | `ACCOUNT_RESTRICTED` |

## 첫 발매 튜토리얼 (세영, FR-017 · SCR-020)

두 요청은 로그인한 계정의 기획사에 적용한다. 요청 본문은 비워 두거나 `{}`를 보낸다. 성공하면 200과 함께 `{"state":"RECRUIT"}` 형식으로 현재 상태를 반환한다.

| 메서드·경로 | 처리 |
| --- | --- |
| `POST /api/v1/tutorial/open` | 기획사 생성·재접속과 첫 발매 후에 호출한다. 서버의 영입·제작·발매 기록으로 다음 안내를 결정한다. |
| `POST /api/v1/tutorial/skip` | 안내를 종료하고 처음 건너뛴 시각을 `agency.tutorial_skipped_at`에 저장한다. 다시 요청해도 최초 기록을 유지한다. |

| `state` | 다음 동작 |
| --- | --- |
| `RECRUIT` | 기획실에서 첫 무료 영입을 확정한다. 후보만 열어 봤다면 이 상태를 유지한다. |
| `STUDIO` | 녹음실에서 장르와 슬롯을 선택하고 제작을 시작한다. 기존 밴드와 제작 취소 후에도 여기서 이어간다. |
| `PRODUCING` | 녹음실에서 현재 곡의 제작이 끝날 때까지 기다린다. |
| `READY` | 녹음실에서 직접 발매한다. 서버 시각이 제작 종료 시각에 도달하면 완료 배치 전에도 이 단계로 넘어간다. |
| `COMPLETED` | 첫 발매를 마쳐 안내를 종료했다. 이후 건너뛰기를 요청해도 완료 상태를 유지한다. |
| `SKIPPED` | 안내를 건너뛰었다. 이후 첫 발매를 해도 안내 상태는 그대로 유지한다. |

건너뛰어도 첫 무료 영입과 첫 제작의 무료·10초 혜택은 유지된다. 이미 진행 중인 제작도 계속된다. 두 요청 모두 첫 발매 이력이 있으면 실제 발매 시각을 `agency.tutorial_done_at`에 한 번만 기록한다. 발매 응답을 받기 전에 앱을 종료해도 다음 `open`에서 복구한다. 발매 수익은 기존 발매 API에서만 지급한다.

## 제작 · 발매 (준수)

| 메서드·경로 | 하는 일 |
| --- | --- |
| `GET /api/v1/productions/board` | 녹음실 한 번에: 장르별 세션 순서 · 이번 곡 · 해금 기준 · 스템 키 · 지금 연속 발매 감소율(`streakPenaltyPercent`), 내 아티스트와 세션별 랭크 · 상태, 파트 수별 제작비 · 시간, 예상 평점 · 매출 계산값(`scoring`: base · rankBonus · revenuePerPoint · agencyMultiplier), 진행 중 제작 (`hasCurrent`) |
| `GET /api/v1/productions/current` | 진행 중이거나 발매를 기다리는 제작. 없으면 404 `NO_PRODUCTION` |
| `POST /api/v1/productions` | `{"genreId":1,"slots":[{"sessionId":1,"artistId":5}]}` → 201 `{"productionId","current"}` |
| `POST /api/v1/productions/{id}/release` | 끝난 제작을 발매. 평점 · 매출 · 연속 발매 감소 · 잔액 · 해금 · 진엔딩 |
| `POST /api/v1/productions/{id}/cancel` | 진행 중인 제작 취소. 제작비 절반 환불 `{"refund","balance"}`, 아티스트는 대기실로. 끝난 제작은 409 `CANNOT_CANCEL` |

발매 응답 예시

```json
{"releaseId":3,"productionId":7,"genreName":"발라드","songTitle":"그대 눈에 눈이 와요","filledSessions":4,"score":92,
 "revenue":1334,"streakPenaltyPercent":0,"balance":2210,"requiredScore":90,"requiredRevenue":1300,"agencyExp":92,
 "unlockPassed":true,"alreadyUnlocked":false,
 "unlockedSong":{"id":3,"title":"그대 눈에 눈이 와요","unlockOrder":3,"flagship":true,"fullMixKey":"mix/ballad/3"},
 "trueEnding":false,"coverKey":"cover/ballad/1"}
```

| 오류 | 코드 | 상황 |
| --- | --- | --- |
| 400 | `SLOTS_INVALID` | 슬롯 0개 · 5개 이상, 같은 세션 두 명, 한 아티스트 두 세션, 장르에 없는 세션 |
| 400 | `ARTIST_NOT_OWNED` | 우리 기획사 아티스트가 아님 |
| 409 | `PRODUCTION_ACTIVE` | 진행 중이거나 발매를 기다리는 곡이 있음 (동시 제작 1건) |
| 409 | `BOOTH_BUSY` | 녹음 부스가 모두 사용 중 (파트 납품 일감 포함) |
| 409 | `ARTIST_BUSY` | 훈련 · 제작 · 일감 중인 아티스트 |
| 409 | `PRODUCTION_NOT_DONE` · `ALREADY_RELEASED` | 아직 제작 중 · 이미 발매 |

- 첫 제작(튜토리얼, 아직 `tutorial_done_at` 없음)은 무료 · 10초. 튜토리얼 곡을 취소해도 다음 제작이 다시 튜토리얼이다
- 제작 대상 곡은 그 장르에서 아직 해금하지 않은 가장 앞 곡. 모두 해금했으면 대표곡
- 스템 키 `stems/<장르>/<순서>/<세션>_<단계>`, 단계 1은 입문 · 실무, 2는 숙련 · 전문. 완성 믹스 `mix/<장르>/<순서>`, 보상 영상 `video/rnb/3`
- 제작이 끝나면 서버가 15초 안에 완료 처리하고 `PRODUCTION_DONE` 알림을 남긴다

## 진열장 · BGM · 진엔딩 (준수)

| 메서드·경로 | 하는 일 |
| --- | --- |
| `GET /api/v1/songs` | 모든 곡과 해금 여부 · 해금 날짜 · 기준(`requiredScore` · `requiredRevenue`), 장르마다 다음에 해금할 곡 표시(`next`, 힌트용), `currentBgmSongId`, `trueEnding`, `unlockedCount/totalCount` |
| `PUT /api/v1/songs/bgm` | `{"songId":3}` 해금한 곡만. `0`이면 BGM 끔. 잠긴 곡은 409 `SONG_LOCKED` |

## 자리 비운 사이 요약 · 설정 (준수)

| 메서드·경로 | 하는 일 |
| --- | --- |
| `GET /api/v1/summary?since=<previousLoginAt>` | `{"show":true,"awayMinutes":192,"items":[{"kind":"PRODUCTION","label":"제작 완료","detail":"R&B 곡 제작이 끝났어요","count":1,"linkTarget":"Production","action":"발매하기"}],"inProgress":"진행 중: 녹음실 제작 1건 · 0:45 남음"}`. 새 소식이 없으면 `show:false` |
| `GET /api/v1/settings` | `{"sfxVolume":80,"bgmVolume":80,"provider":"GUEST","googleLinked":false,"currentBgmTitle":""}` |
| `PUT /api/v1/settings` | `{"sfxVolume":30,"bgmVolume":55}` (0~100) |

요약 항목 `kind`: `PRODUCTION` (끝난 제작), `NEWS` (훈련 · 일감 · 경매 알림, 한 줄씩 최대 5개 + "그 밖의 소식"), `MAIL` (HUD와 동일한 수령 가능 우편 수). 일반 우편은 설정된 기한에 도달하는 순간부터 제외하고, 기한 없는 경매 반환금은 수령 전까지 포함한다. `linkTarget`은 Unity `UIRouter` 경로 이름, `action`은 버튼 글자다.

## 운영자 API (준수, 웹 어드민)

운영자 계정(admin_user)으로 `POST /admin/api/auth/login {"loginId","password"}` → 120분짜리 운영자 토큰. 플레이어 토큰과 섞어 쓸 수 없다 (서로 401). 같은 아이디로 5번 틀리면 5분간 429 `ADMIN_LOGIN_LOCKED`.

| 메서드·경로 | 역할 | 하는 일 |
| --- | --- | --- |
| `GET /admin/api/users?query=` | VIEWER | 숫자는 유저 · 기획사 번호, 글자는 기획사 이름. 비우면 최근 50명 |
| `GET /admin/api/users/{userId}` | VIEWER | 기획사 · 재화 · 아티스트 · 발매 · 해금 수, 재화 원장 30건, 제재 · 지급 이력 |
| `POST /admin/api/users/{userId}/grant` | OPERATOR | `{"amount","reason"}` 우편으로 지급 (수령 때 반영) |
| `POST /admin/api/users/{userId}/revoke` | OPERATOR | `{"amount","reason"}` 즉시 회수. 잔액보다 많으면 409 |
| `POST /admin/api/users/{userId}/sanctions` | OPERATOR | `{"kind":"WARNING · SUSPEND · BAN · LIFT","reason","days"}` (SUSPEND만 days 1~3650) |
| `POST /admin/api/users/{userId}/grant-item` · `revoke-item` | OPERATOR | `{"itemId","quantity","reason"}` 아이템 지급 (우편) · 회수 (즉시). 보유보다 많이 회수하면 409 `INSUFFICIENT_ITEM` |
| `GET · POST /admin/api/items` | VIEWER · OPERATOR | 아이템 목록 · 등록 `{"code","name","type"}` (이번 범위에서 아이템은 지급 · 회수용, D-44) |
| `GET /admin/api/stats?days=7` | VIEWER | 날짜(한국)별 DAU · 신규 · 발매 · 재화 발행 · 소모 · 낙찰 수 · 평균 · 최고 낙찰가 |
| `GET · POST /admin/api/admins`, `PUT /admin/api/admins/{id}/role` | ADMIN | 운영자 계정 목록 · 추가 · 역할 변경 |

지급 · 회수는 모두 `admin_audit_log`에 사유와 전 · 후 잔액을 남긴다. 사유는 필수다.
