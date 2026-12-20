# API 명세서 상세

## 허브 조회

세 엔드포인트는 인증된 현재 계정의 기획사를 기준으로 조회한다. 요청 헤더는 `Authorization: Bearer <access-token>`이다. 클라이언트가 기획사 ID를 지정하지 않는다. 인증되지 않은 요청은 401, 접근 가능한 기획사가 없는 경우는 403을 반환한다.

| 메서드·경로 | 응답 예시 | 조회 기준 |
| --- | --- | --- |
| `GET /api/v1/hub/hud` | `{"balance":4200,"unclaimedMail":2,"notifications":3}` | 지갑 잔액, 우편함과 같은 기준으로 지금 수령 가능한 우편 수, `read_at IS NULL`인 알림 수를 반환한다. 기획사 카드와 다음 목표는 [아래](#허브-hud의-기획사--진행-중--다음-목표)에 있다. |
| `GET /api/v1/hub/recruit-candidates` | `{"items":[{"id":1,"name":"윤하람","cost":0,"requiredLevel":1}]}` | 자기 기획사에 열려 있고 만료되지 않은 미소유 후보를 반환한다. |
| `GET /api/v1/hub/production-genres` | `{"items":[{"id":1,"name":"발라드","sessions":["보컬","피아노","스트링","드럼"]}]}` | 공개 장르만 반환하며 장르별 세션은 편성 슬롯 순서로 정렬한다. |

목록 조회 결과가 비어 있으면 `{"items":[]}`를 반환한다. 금액과 건수는 정수이며, 실제 0과 조회 실패는 구분한다.

공용 서버에서 HUD는 `CurrentAgency`로 기획사를 확인하고 `WalletService`와 `MailQuery`로 잔액과 우편 수를 읽는다. 나머지 두 목록은 `HubAccountIdentity`로 인증된 사용자를 확인한다. [로컬 시연 서버](../../tools/hub-preview/)는 더미 계정과 테스트 재화를 사용한다.

### 허브 HUD의 기획사 · 진행 중 · 다음 목표

`GET /api/v1/hub/hud`는 위 세 값에 아래를 더해 한 번에 준다. 끝난 일감을 먼저 정산하고 읽는다.

```json
{
  "balance": 527, "unclaimedMail": 2, "notifications": 3,
  "agencyName": "달빛기획", "agencyLevel": 1, "agencyExp": 84, "levelStartExp": 0, "nextLevelExp": 100,
  "artistCount": 3, "artistCapacity": 3,
  "activities": [
    {"kind": "PRODUCTION", "title": "발라드", "totalSeconds": 300, "remainingSeconds": 134, "done": false},
    {"kind": "GIG", "artistName": "루미", "title": "알바", "totalSeconds": 600, "remainingSeconds": 400, "done": false}
  ],
  "goal": {"code": "RECORDING", "have": 3, "need": 4, "cost": 0, "genreName": "발라드", "unlockOrder": 1}
}
```

**값이 없는 칸은 `null`이 아니라 아예 빠진다.** 최고 레벨의 `nextLevelExp`, 제작의 `artistName`, 목표가 없을 때의 `goal`이 그렇다. Unity `JsonUtility`로 읽으면 숫자는 0, 글자는 빈 값이 되므로 `goal.code`가 비었으면 카드를 숨긴다.

- `activities`: 제작 · 일감 · 훈련을 끝나는 시간이 가까운 순서로 준다. `kind`는 `PRODUCTION` `GIG` `TRAINING`이고 `title`은 각각 장르 · 일감 · 세션 이름이다. 녹음이 끝난 곡은 발매할 때까지 `done: true`로 남는다.
- `goal`: 첫 안내가 끝나기 전과 여섯 곡을 모두 해금한 뒤에는 없다. 위에서부터 처음 맞는 것 하나다.

| `code` | 조건 | `have` / `need` | `cost` |
| --- | --- | --- | --- |
| `FIRST_RECRUIT` | 아티스트 없음 | 0 / 4 | 0 |
| `RELEASE` · `RECORDING` | 녹음 끝남 · 녹음 중 | 참여한 파트 / 4 | 0 |
| `FIRST_SONG` | 발매한 적 없음 | 0 / 0 | 0 |
| `EARN` | `RECRUIT` `UPGRADE_OFFICE` `CHALLENGE`에 쓸 재화 부족 | 잔액 / 필요한 재화 | 필요한 재화 |
| `RECRUIT` | 4명 미만, 정원 남음(경매 예약 자리 포함) | 멤버 / 4 | 가장 싼 후보의 계약금 |
| `AGENCY_LEVEL` | 정원이 찼는데 기획실 개선에 레벨 부족, 또는 만점이어도 매출 기준에 못 미침 | 경험치 / 필요한 누적 경험치 | 0 |
| `UPGRADE_OFFICE` | 정원이 찼고 레벨은 충분 | 지금 정원 / 다음 정원 | 개선 비용 |
| `TRAIN` | 지금 멤버로 낼 수 있는 최고 평점이 기준보다 낮음 | 최고 평점 / 필요한 평점 | 0 |
| `CHALLENGE` | 기준을 넘길 수 있음 | 최고 평점 / 필요한 평점 | 4파트 제작비 |

`genreName`과 `unlockOrder`는 곡이 정해진 목표(`RELEASE` `RECORDING` `TRAIN` `CHALLENGE`, 곡 때문에 나온 `EARN` `AGENCY_LEVEL`)에만 있다. `unlockOrder`가 0이면 이미 해금한 곡을 다시 만드는 중이다. 필요한 평점은 매출 기준까지 함께 넘기는 값이라 곡의 평점 기준보다 높을 수 있다.

## 일반 유료 영입

기본 경로는 `/api/v1/artists/recruit`이다. 인증된 기획사가 하람을 영입했거나 기존 밴드를 보유한 뒤 사용할 수 있다. 세 요청 모두 현재 후보와 보유 명단을 반환한다.

| 메서드·경로 | 요청 본문 | 처리 |
| --- | --- | --- |
| `POST /open` | 없음 | 최초 조회 또는 30분 만료 시 무료로 다음 후보를 만든다. 나머지는 기존 목록을 유지한다. |
| `POST /confirm` | `{"candidateId":12,"expectedCost":250}` | 현재 목록의 후보를 한 번만 영입한다. 같은 목록에서 같은 금액으로 재요청하면 계약된 상태를 반환한다. |
| `POST /refresh` | `{"boardId":8,"expectedCost":50}` | 현재 목록과 교체 비용이 일치할 때 미계약 후보를 교체한다. 같은 목록 번호로 두 번 결제할 수 없다. |

- `boardId`는 교체 전까지 고정된 목록 번호다. `remainingSeconds`, `refreshCost`는 무료 교체까지 남은 초와 즉시 교체 비용이다. `balance`, `agencyLevel`, `ownedCount`, `capacity`로 현재 잔액, 기획사 레벨, 보유 인원과 정원을 확인한다.
- `reserved`는 경매 최고 입찰로 예약한 자리 수(0 또는 1)다. `ownedCount + reserved ≥ capacity`이면 일반 영입과 유료 교체를 `RECRUIT_CAPACITY_FULL`로 거절한다. 계약금 산정에는 `ownedCount`만 사용한다.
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

## 훈련 · 시설 개선 (세영, FR-004 · FR-002)

로그인한 기획사에만 적용한다. 네 요청 모두 성공하면 HTTP 200과 `Cache-Control: no-store`를 반환한다. POST 성공 응답에는 비용을 차감한 뒤의 최신 조회 결과가 담긴다.

| 메서드·경로 | 요청 본문 예시 | 처리 |
| --- | --- | --- |
| `GET /api/v1/trainings` | 없음 | 소속 멤버의 세션별 성장 상태, 진행 중인 훈련과 최근 결과를 조회한다. |
| `POST /api/v1/trainings` | `{"artistId":5,"sessionId":1,"expectedCost":50}` | 대기 중인 멤버 한 명을 선택한 세션에 배정하고 훈련비를 한 번 차감한다. |
| `GET /api/v1/facilities` | 없음 | 세 시설의 현재·다음 단계 효과, 개선 조건과 비용을 조회한다. |
| `POST /api/v1/facilities/upgrade` | `{"type":"PRACTICE","expectedLevel":1,"expectedCost":900}` | 선택한 시설을 한 단계 올리고 개선 비용을 한 번 차감한다. |

POST의 모든 필드는 필수이며 숫자는 양의 정수다. `expectedCost`는 사용자가 확인한 비용, `expectedLevel`은 개선 **전** 시설 레벨이다. 서버가 같은 기획사의 요청을 순서대로 처리하며 상태 변경과 재화 원장 기록을 한 트랜잭션에 반영한다. 원장 사유는 훈련 `TRAINING_COST`, 시설 `FACILITY_UPGRADE`다. 응답이 끊기거나 비용·단계가 바뀌면 해당 GET을 다시 호출해 결과를 확인한다.

### 훈련 조회 결과 (SCR-008 · SCR-023)

| 필드 | 의미 |
| --- | --- |
| `practiceLevel`, `seatCapacity`, `balance` | 연습실 레벨, 전체 좌석 수, 현재 잔액. 빈 좌석 수는 전체 좌석 수에서 `active` 건수를 뺀 값이다. |
| `cost`, `durationSeconds`, `expGain` | 새 훈련 1회의 비용, 소요 시간(초), 최대 획득 경험치. 기본 비용은 재화 50, 소요 시간은 300초다. 최대 획득 경험치는 기본 경험치 80에 연습실 배율을 곱한 뒤 소수점을 버린 값이다. |
| `artists[]` | 소속 멤버의 `id`, `name`, `status`, 잠재력 등급 `potentialGrade`, `remainingSeconds`, `skills[]`. 훈련·일감·녹음의 남은 초는 표시용이며 대기 중이거나 녹음이 끝난 경우 0이다. 배정은 `IDLE`일 때만 가능하다. |
| `artists[].skills[]` | 세션의 `id`, `name`, 누적 경험치 `exp`, 랭크 `rank`, 다음 랭크의 누적 기준 `nextRankExp`(전문은 0), 추가 경험치 획득이 불가능한지 나타내는 `capped`. |
| `active[]` | 종료가 빠른 순으로 훈련 `id`, `artistId`, `artistName`, `sessionName`, 남은 초 `remainingSeconds`, 시작 시 확정한 `expGain`을 반환한다. |
| `recent[]` | 현재 소속 멤버가 마친 훈련 중 종료 시각이 최신인 **최대 4건**. 같은 시각이면 훈련 번호가 큰 순이다. `id`, `artistName`, `sessionName`, `beforeExp`, `afterExp`, `beforeRank`, `afterRank`를 담고 승급했을 때만 `nextRankPossible`을 추가한다. |

- 랭크는 입문(0) → 실무(1) → 숙련(2) → 전문(3)이다. 기본 승급 기준은 누적 경험치 120·480·1,200이다. 비공개 성장 한계가 실무인 경우 479까지 쌓인다. 경험치 450에서 최대 +80 훈련을 마치면 실제 증가량은 29다.
- `nextRankPossible=false`는 마지막으로 도달할 수 있는 랭크에 올랐다는 뜻이다. 해당 랭크 안에서 경험치를 더 얻을 수 있는지는 `capped`로 확인한다. 한계 랭크 값은 응답에 포함하지 않는다.
- 서버 시각이 훈련 종료 시각과 같거나 늦으면 정산 대상이다. 서버 배치가 기본 15초 간격으로 정산한다. 배치 실행 전이라도 훈련 조회·시작, 시설 조회·개선, 제작 보드 조회(`GET /api/v1/productions/board`)와 제작 시작(`POST /api/v1/productions`) 요청이 오면 종료된 훈련을 먼저 정산한다.
- 정산 시 해당 세션에 경험치를 한 번 반영하고 좌석을 비운다. 멤버는 `IDLE`로 돌아와 바로 재배정할 수 있다. `TRAINING_DONE` 알림을 남기고 승급하면 `RANK_UP` 알림도 남긴다. 두 알림의 `linkTarget`은 `Training`이다.

### 시설 조회 결과 (SCR-003)

응답의 `agencyLevel`은 기획사 레벨, `balance`는 잔액이다. `facilities[]`에는 기획실·연습실·녹음실 순으로 각 시설의 `type`, `level`, `maxLevel`, `requiredLevel`, `cost`, `trainingBlocked`, `current`, `next`가 담긴다. `requiredLevel`과 `cost`는 다음 단계에 필요한 기획사 레벨과 비용이다. 최고 단계에서는 두 값이 0이고 `next`는 생략한다.

`current`와 `next`는 각각 현재·다음 단계의 `capacity`와 `multiplier`를 담는다. 아래 수치는 `game_config`의 기본값이다.

| 시설 `type` | `capacity` (Lv.1 → 2 → 3) | `multiplier` (Lv.1 → 2 → 3) | Lv.2 조건·비용 | Lv.3 조건·비용 |
| --- | --- | --- | --- | --- |
| 기획실 `OFFICE` | 보유 정원 3 → 4 → 6명 | 1 고정 | 기획사 Lv.2 · 600 | 기획사 Lv.3 · 1,800 |
| 연습실 `PRACTICE` | 좌석 2 → 3 → 4개 | 훈련 경험치 1 → 1.25 → 1.5배 | 기획사 Lv.3 · 900 | 기획사 Lv.4 · 2,200 |
| 녹음실 `STUDIO` | 부스 1 → 1 → 2개 | 제작 시간 1 → 0.8 → 0.6배 | 기획사 Lv.3 · 1,000 | 기획사 Lv.4 · 2,500 |

훈련이 한 건이라도 진행 중이면 **연습실만** `trainingBlocked=true`가 된다. 마지막 훈련이 끝나면 연습실도 개선할 수 있다. 기획실 정원과 녹음실 부스 수는 개선 직후 반영한다. 녹음실 시간 배율은 새로 시작하는 일반 제작에 적용하며 진행 중인 곡의 종료 시각과 첫 무료 제작 10초는 그대로 유지한다.

### 훈련·시설 오류

| HTTP | 코드 | 상황 |
| --- | --- | --- |
| 400 | `INVALID_REQUEST` | 필수 값 누락, 0 이하 숫자 또는 지원하지 않는 시설 종류 |
| 400 | `ARTIST_NOT_OWNED` · `TRAINING_SESSION_INVALID` | 소속 멤버가 아니거나 해당 멤버에게 없는 세션 |
| 401 · 403 | 공통 인증 오류 | 유효한 토큰이 없으면 401, 기획사가 없거나 계정 이용이 제한되면 403 |
| 409 | `TRAINING_PRICE_CHANGED` · `FACILITY_PRICE_CHANGED` | 확인한 비용과 서버의 현재 비용이 다름 |
| 409 | `ARTIST_BUSY` · `TRAINING_FULL` | 멤버가 다른 작업 중이거나 빈 훈련 좌석이 없음 |
| 409 | `TRAINING_CAPPED` | 선택한 세션이 더 이상 경험치를 얻을 수 없음 |
| 409 | `TRAINING_IN_PROGRESS` | 훈련 진행 중에 연습실 개선을 요청함 |
| 409 | `FACILITY_LEVEL_CHANGED` · `FACILITY_MAX_LEVEL` | 확인한 시설 단계가 바뀌었거나 이미 최고 단계임 |
| 409 | `FACILITY_LEVEL_REQUIRED` · `INSUFFICIENT_CURRENCY` | 기획사 레벨이 부족하거나 지갑 잔액이 부족함 |

## 대기실 일감 (세영 · FR-016)

인증된 플레이어의 기획사만 대상으로 한다. 두 요청 모두 성공 시 HTTP 200으로 최신 일감 화면 데이터를 돌려준다. 금액과 소요 시간은 서버가 결정하며, 요청의 예상값은 배정 직전 조건 변경을 확인하는 데만 사용한다.

| 메서드·경로 | 동작 |
| --- | --- |
| `GET /api/v1/gigs` | 만료된 작업을 반영한 뒤 일감 목록, 아티스트와 진행·정산 내역을 조회한다. |
| `POST /api/v1/gigs` | `{"artistId":7,"gigId":1,"expectedPay":80,"expectedMinutes":10}`처럼 조회 결과에서 선택한 값으로 배정한다. |

| 응답 | 의미 |
| --- | --- |
| `balance`, `agencyExp`, `occupiedBooths`, `boothCapacity` | 잔액, 새 일감의 기획사 경험치, 제작과 납품이 사용 중인 부스 수, 전체 부스 수 |
| `gigs[]` | `id`, `kind`, `name`, `sessionId`, `sessionName`, `requiredRank`, `minutes`, `pay`, `expGain`, `usesBooth`. 세션 무관 알바는 `sessionId=0`이다. |
| `artists[]` | `id`, `name`, `status`, 잠재력 등급 `potentialGrade`, 현재 작업의 남은 초 `remainingSeconds`(대기 또는 녹음 종료 시 0), 세션별 `skills[]`. 배정은 `IDLE`일 때만 가능하다. |
| `artists[].skills[]` | `id`, `name`, `rank`, `exp`, 다음 랭크에 필요한 누적 경험치 `nextRankExp`(전문은 0). 공개 랭크만 자격 판정에 사용하며 성장 한계는 반환하지 않는다. |
| `active[]` | 진행 중인 배정의 `id`, `artistId`, `artistName`, `gigId`, `gigName`, `remainingSeconds`, `pay`, `usesBooth`, `agencyExp` |
| `recent[]` | 최근 정산 6건의 `id`, `artistName`, `gigName`, `pay`, 실제 지급한 `expGain`과 `agencyExp`, 세션의 `beforeRank`와 `afterRank` |

알바는 세션이 없고 행사 대타는 해당 세션 실무 이상이다. 일반 납품은 입문, 상위 납품은 숙련부터 가능하다. 두 납품만 녹음 부스 한 개를 쓴다. 같은 일감도 멤버가 다르고 부스가 충분하면 여러 건을 맡길 수 있다. 배정 후 중도 취소와 수동 수령은 없다.

| HTTP | 코드 | 상황 |
| --- | --- | --- |
| 400 | `INVALID_REQUEST` · `GIG_INVALID` · `ARTIST_NOT_OWNED` | 입력 오류, 존재하지 않는 일감 또는 소속 외 멤버 |
| 401 · 403 | 공통 인증 오류 | 토큰이 없거나 기획사에 접근할 수 없음 |
| 409 | `GIG_CHANGED` | 배정 직전 보수 또는 시간이 변경됨 |
| 409 | `ARTIST_BUSY` · `GIG_RANK_REQUIRED` | 이미 다른 작업 중이거나 선택한 세션의 랭크가 부족함 |
| 409 | `BOOTH_BUSY` | 제작·납품이 녹음 부스를 모두 사용 중임. 다른 대기 멤버의 외부 일감은 가능함 |

## 스토브리그 경매 (세영 · FR-012)

허브의 **FA 시장 · 경매**에서 연다. 인증된 기획사의 게스트·Google 계정이 같은 회차를 조회한다. 하람을 영입하기 전인 신규 기획사는 조회만 가능하다. 세 요청 모두 성공하면 HTTP 200과 `Cache-Control: no-store`, 처리 후의 최신 경매 화면 데이터를 반환한다.

| 메서드·경로 | 요청 예시 | 처리 |
| --- | --- | --- |
| `GET /api/v1/auctions` | 본문 없음 | 진행 중인 회차 또는 직전 결과와 다음 출품, 내 미수령 반환 우편을 조회한다. |
| `POST /api/v1/auctions/bids` | `{"roundId":42,"lotId":126,"expectedVersion":1,"amount":950}` | 확인한 출품의 `version`과 총입찰가를 보낸다. 같은 출품에 최고가로 재입찰할 때도 총액을 보낸다. |
| `POST /api/v1/auctions/refunds/{mailId}/claim` | `{}` | 자신의 경매 반환 우편 한 건을 수령한다. 아이템·운영자 지급 우편은 대상에서 제외한다. |

### 응답과 갱신

| 필드 | 의미 |
| --- | --- |
| `status`, `roundId` | `OPEN`은 진행 중인 회차, `CLOSED`는 직전 마감 회차다. 첫 개장 전에는 `CLOSED`, `roundId=0`, `lots=[]`다. |
| `remainingSeconds`, `nextOpen`, `extendCount` | 개장 중에는 마감까지, 닫힌 동안에는 다음 개장까지 남은 초다. `nextOpen`은 한국 시간 `MM.dd HH:mm`, `extendCount`는 해당 회차의 연장 횟수다. |
| `currency`, `held` | 사용 가능한 잔액과 현재 최고 입찰에 묶인 총액이다. 반환 예정 금액은 수령 시 잔액에 더한다. |
| `ownedCount`, `capacity`, `firstWinGuest` | 실제 인원과 기획실 정원이다. 직전 회차에서 처음 낙찰받은 게스트에게만 계정 연동을 권하는 표시를 켠다. |
| `lots[]`, `preview[]` | 현재 출품 또는 직전 마감 결과와 다음 출품이다. `preview`는 닫힌 동안에만 채운다. |
| `refunds[]` | 내 미수령 경매 반환 우편을 최신 번호부터 보여 준다. 예시 `{"mailId":72,"name":"남도윤","amount":950}` |

다음은 A등급 출품에 내가 시작가로 입찰한 직후의 `lots` 원소다. 개별 세션의 성장 한계와 상대 입찰자 식별자는 공개하지 않는다.

```json
{
  "id": 126, "version": 1, "artistId": 731, "name": "남도윤",
  "potentialGrade": "A", "session": "피아노", "rank": 1,
  "startPrice": 900, "currentPrice": 900, "minimumBid": 950,
  "status": "OPEN", "mine": true, "outbid": false, "hasBid": true, "blockedReason": ""
}
```

- `rank`는 출품 주력 세션의 랭크다. S는 2(숙련), A·B는 1(실무)이다. 출품 상태는 `OPEN`, `SOLD`, `UNSOLD` 중 하나다. `hasBid`는 입찰 유무, `mine`은 내 최고가 또는 낙찰, `outbid`는 상회된 이력이 있고 현재 내 최고가가 아닌 상태다.
- `blockedReason`이 비어 있고 회차가 `OPEN`일 때 입찰을 확인한다. 미리보기와 마감 결과에는 `minimumBid=0`이 내려온다. 같은 출품이라도 `version`이 바뀌면 다시 확인한다.
- Unity는 기본적으로 개장 중 2초, 닫힌 동안 15초마다 조회한다. 개장·마감이 가까우면 남은 시간에 맞춰 앞당긴다. 서버는 기본 3초 주기와 각 요청 시작 시 회차를 갱신한다. 최종 마감 판정은 서버 시각을 따른다.

### 두 계정의 입찰과 정산

1. 첫 입찰은 시작가부터 허용한다. 이후 최소 가격은 `현재가 + max(50, ceil(현재가 × 0.05))`다. 현재가가 2,001이면 다음 입찰가는 2,102부터다.
2. 예시에서 A 기획사가 900을 950으로 올리면 추가로 묶이는 금액은 50이다. 최고 입찰 중 정원 한 자리를 예약하며, 다른 출품에는 동시에 최고가를 걸 수 없다.
3. B 기획사가 최신 가격을 확인하고 1,000을 입찰하면 A의 예약은 즉시 풀린다. A에게 반환금 950을 담은 기한 없는 우편과 상회 알림을 보낸다. A는 가용 잔액이 충분하면 즉시 재입찰할 수 있다.
4. 마감까지 30초 이하가 남은 동안 성공한 입찰은 회차 전체를 30초씩 최대 5회 연장한다. 마감 시각부터는 입찰을 거절한다. 마감 시 최고 입찰자가 추가 지출 없이 아티스트를 영입한다. 무입찰 출품은 유찰 처리하고 폐기한다.

| HTTP | 코드 | 대응 |
| --- | --- | --- |
| 400 | `INVALID_REQUEST` | 필수값과 형식을 확인한다. 회차·출품 번호와 금액은 양수, 버전은 0 이상이다. |
| 401 · 403 | 인증 오류 · `NO_AGENCY` · `ACCOUNT_RESTRICTED` | 토큰, 기획사 생성 여부와 계정 상태를 확인한다. |
| 404 | `REFUND_NOT_FOUND` | 반환 대상에 없는 번호, 타인 우편 또는 다른 종류의 우편이다. |
| 409 | `AUCTION_CLOSED` · `BID_CHANGED` | 회차·출품을 다시 조회한다. 마감된 회차나 유효하지 않은 출품, 변경된 가격에는 자동 재입찰하지 않는다. |
| 409 | `BID_BLOCKED` | 보유 아티스트 없음, 기획실 만석 또는 다른 출품에 최고 입찰 중이다. |
| 409 | `BID_TOO_LOW` · `INSUFFICIENT_CURRENCY` | 최소 입찰가 또는 추가로 필요한 재화를 확인한다. |
| 409 | `REFUND_CLAIMED` | 이미 수령한 우편이다. 다시 지급하지 않고 잔액과 반환 목록을 갱신한다. |

**12월 13일 검증** · MySQL 8.4 기반 서버 테스트 121건이 모두 통과했다. 경매 21건에는 마감 직후의 복귀 요약과 낙찰 후 다른 세션을 훈련해도 출품 기록이 유지되는지 확인하는 검사가 포함된다. 두 게스트로 같은 출품에 동시 입찰하고, 일반 영입과 마지막 한 자리를 두고 경합했다. 5회 연장 경계, 31일 뒤 반환 우편 수령, 중복 수령 차단과 정산 재시도를 확인했다.

## 일반 우편과 아이템 수령 (세영 · FR-007 · SCR-018)

인증된 플레이어의 기획사만 조회한다. 성공하면 HTTP 200과 `Cache-Control: no-store`로 최신 우편 목록, 보유 아이템과 잔액을 반환한다. 지급 대상, 기한, 수량은 서버가 판단한다.

| 요청 | 본문 | 동작 |
| --- | --- | --- |
| `GET /api/v1/mail` | 없음 | 미수령 우편 전체와 기한이 남은 최근 수령 내역 최대 30건을 조회한다. |
| `POST /api/v1/mail/{mailId}/claim` | `{}` | 운영자 지급, 일반 보상 또는 경매 반환금 한 건을 받는다. |
| `POST /api/v1/mail/claim-all` | `{}` | 수령 가능한 전체 우편을 한 트랜잭션으로 받는다. 남은 우편이 없으면 `claimedCount=0`이다. |

### 수령 응답 예시

```json
{
  "currency": 600, "unclaimedCount": 0, "claimedCount": 1,
  "mails": [
    {"mailId": 12, "type": "ADMIN_GRANT", "title": "운영자 지급 · 첫 공연 기념 배지",
     "currencyAmount": 0, "itemId": 4, "itemName": "첫 공연 기념 배지", "itemQty": 2,
     "createdAt": "12.13 23:13", "expiresAt": "01.12 23:13", "remainingSeconds": 2591940, "claimed": true}
  ],
  "inventory": [{"itemId": 4, "name": "첫 공연 기념 배지", "quantity": 2}]
}
```

- `unclaimedCount`는 아직 받을 수 있는 우편 수, `claimedCount`는 이번 요청에서 받은 건수다. 조회 시 후자는 0이다. 미수령은 발송 시각, 받은 우편은 수령 시각 내림차순이며 같은 시각에는 큰 우편 번호가 먼저 온다.
- `ADMIN_GRANT`와 `REWARD`는 발송 당시 설정한 기한(기본 30일) 정각부터 목록·집계·수령에서 제외한다. 기한이 비어 있는 구형 일반 우편은 발송 후 30일로 계산한다. 표시는 한국 시각이며 만료 갱신에는 서버가 보낸 `remainingSeconds`를 쓴다.
- `AUCTION_REFUND`는 `BID`에서 발생한 재화 반환금이다. `expiresAt=""`, `remainingSeconds=-1`로 표시한다. 경매 화면의 반환 API와 우편함은 같은 지급 상태를 쓴다. 아이템이 없으면 `itemId=0`, `itemName=""`, `itemQty=0`이다.
- 보유량이 양수인 아이템만 `inventory`에 표시한다. 운영자가 회수하면 즉시 차감된다. 과거에 이름이 비어 있는 상태로 등록한 아이템은 코드로 표시한다.

| HTTP | 코드 | 처리 |
| --- | --- | --- |
| 404 | `MAIL_NOT_FOUND` | 없는 번호, 다른 기획사의 우편 또는 유효하지 않은 지급품이다. |
| 409 | `MAIL_CLAIMED` · `MAIL_EXPIRED` | 각각 이미 받은 우편과 기한이 지난 우편이다. 목록을 다시 조회한다. |
| 409 | `MAIL_OVERFLOW` | 보유 한도를 초과한다. 모두 받기 중 발생하면 해당 요청의 모든 지급과 수령 표시를 되돌린다. |

경매 전용 경로는 기존 `REFUND_NOT_FOUND`와 `REFUND_CLAIMED`를 유지한다. 수령 응답을 받지 못하면 먼저 목록과 HUD를 조회한다. 재시도해도 이미 받은 우편의 잔액·보유량은 늘지 않는다.

## 알림함 (안세영 · FR-018 · SCR-017)

플레이어 토큰으로 현재 기획사를 결정한다. 조회는 읽음 상태를 바꾸지 않는다. 읽음 요청은 본문 없이 보낸다.

| 요청 | 결과 |
| --- | --- |
| `GET /api/v1/notifications?limit=30` | 생성 시각과 알림 번호가 큰 순으로 반환한다. `limit`은 기본 30건이며 1부터 100까지 지정할 수 있다. |
| `GET /api/v1/notifications?beforeId=42&limit=30` | 앞선 응답의 `nextBeforeId`를 전달하면 해당 알림을 제외하고 그보다 오래된 알림을 조회한다. 같은 초에 생성된 알림도 번호로 구분한다. |
| `POST /api/v1/notifications/{notificationId}/read` | 알림 한 건을 읽음 처리한다. 이미 읽었다면 최초 읽은 시각을 유지한다. |
| `POST /api/v1/notifications/read-all` | 현재 기획사의 모든 미읽음 알림을 읽음 처리한다. 화면에 표시하지 않은 페이지도 포함한다. |

조회 응답 예시 (`limit=1`)

```json
{
  "notifications": [
    {
      "notificationId": 42,
      "type": "AUCTION_OUTBID",
      "message": "더 높은 입찰가가 나왔어요. 경매 화면의 반환 우편에서 받아 주세요.",
      "linkTarget": "Auction",
      "createdAt": "2026-12-14T00:15:00Z",
      "read": false
    }
  ],
  "unreadCount": 2,
  "nextBeforeId": 42
}
```

- `notifications`는 빈 목록일 때 `[]`이다. 다음 페이지가 없으면 `nextBeforeId`가 생략된다. `createdAt`과 읽은 시각 `readAt`은 UTC 시각이다. 읽기 전에는 `readAt`이 없다.
- `linkTarget`은 기존 이벤트의 화면 경로다. `PRODUCTION_DONE`은 `Production`, `TRAINING_DONE`은 `Training`, `GIG_DONE`은 `Gig`로 연결된다. `RANK_UP`은 승급을 만든 활동을 따른다. 경로가 없을 때는 이동하지 않는다.
- `AUCTION_NOTICE`, `AUCTION_OPEN`, `AUCTION_OUTBID`, `AUCTION_WON`, `AUCTION_UNSOLD`는 `Auction`으로 연결된다. 읽음 처리는 경매 반환 우편의 수령 상태와 복귀 요약의 집계 기준에 영향을 주지 않는다.
- 두 읽음 API 모두 `{"updatedCount":1,"unreadCount":1}` 형식으로 이번에 변경한 건수와 남은 미읽음 수를 반환한다. 이미 읽은 알림은 `updatedCount`에서 제외한다. `unreadCount`는 모든 페이지를 합친 값이며 HUD의 `notifications`와 같은 기준이다.
- 인증 실패는 401, 기획사 없음·계정 이용 제한은 403이다. 잘못된 수 형식이나 조회 범위는 400 `INVALID_REQUEST`, 존재하지 않거나 다른 기획사의 알림 번호로 읽기·다음 페이지를 요청하면 404 `NOTIFICATION_NOT_FOUND`를 반환한다.

## 제작 · 발매 (준수)

| 메서드·경로 | 하는 일 |
| --- | --- |
| `GET /api/v1/productions/board` | 녹음실 한 번에: 장르별 세션 순서 · 이번 곡 · 해금 기준 · 곡 템포(`target.bpm` · `target.firstBeatMs`) · 스템 키 · 지금 연속 발매 감소율(`streakPenaltyPercent`), 내 아티스트와 세션별 랭크 · 상태, 파트 수별 제작비 · 시간, 예상 평점 · 매출 계산값(`scoring`: base · rankBonus · revenuePerPoint · agencyMultiplier), 진행 중 제작 (`hasCurrent`) |
| `GET /api/v1/productions/current` | 진행 중이거나 발매를 기다리는 제작과 그 곡의 스템 · 템포(`bpm` · `firstBeatMs`). 없으면 404 `NO_PRODUCTION` |
| `POST /api/v1/productions` | `{"genreId":1,"slots":[{"sessionId":1,"artistId":5}]}` → 201 `{"productionId","current"}` |
| `POST /api/v1/productions/{id}/release` | 끝난 제작을 발매. 평점 · 매출 · 연속 발매 감소 · 잔액 · 해금 · 진엔딩 |
| `POST /api/v1/productions/{id}/cancel` | 진행 중인 제작 취소. 제작비 절반 환불 `{"refund","balance"}`, 아티스트는 대기실로. 끝난 제작은 409 `CANNOT_CANCEL` |
| `GET /api/v1/productions/advice?genreId=1` | 읽기 전용 편성 추천 (FR-021, AI 매니저 도구). 지금 쉬는 멤버로 만든 최고 편성 `now`(평점 · 매출 · 연속 발매 감소 · 제작비 · `passes` · 모자란 만큼 `shortBy`)과 모두 쉬고 있다면의 편성 `ifAllFree`(`busyArtists`). 실제 발매와 같은 계산이다. 없는 장르는 404 `GENRE_UNAVAILABLE` |
| `GET /api/v1/productions/releases?limit=5` | 최근 발매 (1~10건): 곡 · 평점 · 매출 · 발매 당시 연속 발매 감소율(`streakPenaltyPercent`) · 해금 여부 · 시각 |

발매 응답 예시

```json
{"releaseId":3,"productionId":7,"genreName":"발라드","songTitle":"그대 눈에 눈이 와요","filledSessions":4,"score":92,
 "revenue":1104,"streakPenaltyPercent":0,"balance":2210,"requiredScore":90,"requiredRevenue":1050,"agencyExp":92,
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
- 기기 타이머가 0초가 되면 `GET /api/v1/productions/current`로 같은 제작 ID를 확인한다. `IN_PROGRESS`이면 서버의 `secondsLeft`로 시간을 다시 맞춘다. `DONE`이고 `secondsLeft`가 0일 때 발매 버튼을 연다.
- `current`와 `board`는 마감된 제작의 완료를 저장한 뒤 응답한다. 완료를 저장한 제작은 서버 시각이 뒤로 조정돼도 0초를 유지하며 취소할 수 없다. 조회하지 않으면 기존 15초 주기 작업이 완료 처리한다. 직접 발매와 조회가 겹쳐도 `PRODUCTION_DONE` 알림은 한 번만 생성한다.
- `NO_PRODUCTION`이거나 제작 ID가 바뀌면 제작판을 새로 읽는다. 발매 요청이 `PRODUCTION_NOT_DONE`으로 거절되면 최신 상태를 조회한다. 발매 요청은 자동으로 다시 보내지 않는다.

## AI 매니저 (준수, FR-021 · SCR-030)

게임 규칙과 내 기획사 상태를 묻는 도우미. 앱은 이 서버만 부르고, 서버가 AI 서비스(`src/ai`)를 내부 토큰으로 부른다. Claude 키는 AI 서비스에만 있다. 설계는 [AI 매니저 기획](../07-tech/ai-manager.md).

| 메서드·경로 | 하는 일 |
| --- | --- |
| `GET /api/v1/ai/suggestions` | 지금 다음 목표에 맞춘 추천 질문 3개, 오늘 남은 질문 수, 하루 한도, 보관 안내 `{"questions":[...],"remaining":20,"dailyLimit":20,"notice":"..."}`. LLM을 부르지 않는다 |
| `POST /api/v1/ai/chat` | `{"conversationId":"","message":"다음 곡 해금하려면 뭐가 모자라?","entry":"Hub"}` → 200 `{"conversationId","answer","outcome","action":{"label","target"},"evidence":[{"id","section"}],"traceId","remaining"}`. 처음 질문은 `conversationId`를 비워 보내고 응답의 값을 다음 질문에 쓴다 |
| `POST /api/v1/ai/feedback` | `{"traceId":"...","score":1,"reason":""}` (1 · -1) → 204. 같은 답에 두 번째 평가는 무시 |

- `outcome`: `answered` · `refused`(게임과 상관없는 질문) · `no_evidence`(문서에 근거가 없음) · `fallback`(검증 실패 · 시간 초과로 정해진 문구) · `unavailable`. `unavailable`은 남은 질문 수를 돌려준다
- `action.target`은 Unity `UIRouter` 경로 이름이다 (`Production` · `Training` · `Facilities` · `Recruit` · `Gig` · `Auction` · `Showcase` · `Mail`). 화면만 열고 행동은 하지 않는다
- 질문마다 서버가 2분짜리 읽기 전용 토큰(`scope=ai-read`)을 만들어 AI 서비스에 넘긴다. 이 토큰은 도구가 쓰는 GET 9개만 부를 수 있고 나머지는 403 `AI_SCOPE_DENIED`
- 하루 질문 수(`ai.daily.questions`, 기본 20)는 기획사마다 한국 날짜로 센다. 하루 전체 비용이 `ai.daily.cost.usd`를 넘으면 운영 콘솔의 AI 채널을 잠그고 경보를 보낸다
- 질문 글자는 30일 보관한다 (Langfuse 추적, 사용자는 해시로만)

| 오류 | 코드 | 상황 |
| --- | --- | --- |
| 400 | `AI_MESSAGE_INVALID` | 비었거나 200자 초과, 금칙어 |
| 429 | `AI_DAILY_LIMIT` | 오늘 질문을 모두 씀 |
| 503 | `AI_UNAVAILABLE` | AI 서비스 주소가 없음, 연결 실패 · 시간 초과 · 회로 차단 (5번 실패하면 30초) |
| 503 | `FEATURE_LOCKED` | 운영 콘솔에서 AI 채널을 잠금 (비용 한도 포함) |

## 진열장 · BGM · 진엔딩 (준수)

| 메서드·경로 | 하는 일 |
| --- | --- |
| `GET /api/v1/songs` | 모든 곡과 해금 여부 · 해금 날짜 · 기준(`requiredScore` · `requiredRevenue`), 장르마다 다음에 해금할 곡 표시(`next`, 힌트용), `currentBgmSongId`, `trueEnding`, `unlockedCount/totalCount` |
| `PUT /api/v1/songs/bgm` | `{"songId":3}` 해금한 곡만. `0`이면 기본 테마. 잠긴 곡은 409 `SONG_LOCKED` |

## 자리 비운 사이 요약 · 설정 (준수)

| 메서드·경로 | 하는 일 |
| --- | --- |
| `GET /api/v1/summary?since=<previousLoginAt>` | `{"show":true,"awayMinutes":192,"items":[{"kind":"PRODUCTION","label":"제작 완료","detail":"R&B 곡 제작이 끝났어요","count":1,"linkTarget":"Production","action":"발매하기"}],"inProgress":"진행 중: 녹음실 제작 1건 · 0:45 남음"}`. 새 소식이 없으면 `show:false` |
| `GET /api/v1/settings` | `{"sfxVolume":80,"bgmVolume":80,"provider":"GUEST","googleLinked":false,"currentBgmTitle":""}` |
| `PUT /api/v1/settings` | `{"sfxVolume":30,"bgmVolume":55}` (0~100) |

요약 항목 `kind`: `PRODUCTION` (끝난 제작), `NEWS` (훈련 · 일감 · 경매 알림, 한 줄씩 최대 5개 + "그 밖의 소식"), `MAIL` (HUD와 동일한 수령 가능 우편 수). 일반 우편은 설정된 기한에 도달하는 순간부터 제외하고, 기한 없는 경매 반환금은 수령 전까지 포함한다. `linkTarget`은 Unity `UIRouter` 경로 이름, `action`은 버튼 글자다.

## 앱 사용 기록 (준수)

`POST /api/v1/telemetry`는 앱이 자기 상태를 알리는 요청이다. 앱은 보내고 잊는다. 실패해도 게임에 아무것도 띄우지 않고, 점검 중에도 받는다. 앱 쪽 코드는 `Core/Telemetry/PlayTracker.cs` 하나이고 화면 코드에서 따로 부를 것이 없다.

```json
{
  "session": "0f8c…32자리", "playMs": 301215, "foreground": true, "screen": "Auction",
  "device": "samsung SM-S916N", "os": "Android OS 16",
  "events": [
    {"seq": 12, "ago": 4200, "kind": "SCREEN", "name": "Auction", "prev": "Hub", "ms": 12900},
    {"seq": 13, "ago": 1100, "kind": "TAP", "name": "Bid", "prev": "Auction", "detail": "입찰하기"}
  ]
}
```

응답은 `{"stored": 2}`다.

| 칸 | 뜻 |
| --- | --- |
| `session` | 앱을 켤 때마다 만드는 번호. 30분 넘게 나갔다 오면 새로 만든다 |
| `seq` | 세션 안에서 1씩 늘어난다. 같은 묶음을 다시 보내도 한 번만 저장한다 |
| `ago` | 보내기 몇 ms 전의 일인지. 휴대폰 시계가 틀려도 되도록 시각 대신 보낸다 |
| `kind` | `SCREEN` 화면, `TAP` 버튼, `API_ERROR` 실패한 요청, `EXCEPTION` 앱 예외, `PERF` fps, `NET` 응답 시간, `GUIDE` 튜토리얼 단계, `START` `PAUSE` `RESUME` `END` `CRASH` |

한 번에 60건, 64KB까지다. 유저 번호, 기기 모델, 화면과 버튼의 이름만 보내고 **유저가 입력한 글자는 보내지 않는다.** 서버는 사건을 30일 뒤에 지운다.

새 화면을 만들면 서버의 `ops/Screens.java`에 이름을 한 줄 더한다. 없으면 콘솔에 코드 이름이 그대로 나온다.

## 운영자 API (준수, 웹 어드민)

운영 콘솔의 전체 API(관제, 밸런스 패치, 우편 · 공지, 점검 · 잠금 등)는 [admin-api.md](admin-api.md)에 있다. 앱이 새로 받을 수 있는 응답은 503 `MAINTENANCE`(점검)와 503 `FEATURE_LOCKED`(기능 잠금) 둘이며, `message`를 그대로 띄우면 된다.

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
| `GET /admin/api/stats?days=7` | VIEWER | 날짜(한국)별 DAU · 신규 · 발매 · 재화 발행 · 소모 · 낙찰 수 · 평균 · 최고 낙찰가. 입찰금 차감과 반환금 수령은 원장에 반영된 날 집계한다. 낙찰 통계는 회차 마감일에 `WON`인 입찰을 기준으로 한다. |
| `GET · POST /admin/api/admins`, `PUT /admin/api/admins/{id}/role` | ADMIN | 운영자 계정 목록 · 추가 · 역할 변경 |

지급 · 회수는 모두 `admin_audit_log`에 사유와 전 · 후 잔액을 남긴다. 사유는 필수다.
