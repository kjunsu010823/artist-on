# API 명세서 상세

## 허브 조회

세 엔드포인트는 인증된 현재 계정의 기획사를 기준으로 조회한다. 요청 헤더는 `Authorization: Bearer <access-token>`이다. 클라이언트가 기획사 ID를 지정하지 않는다. 인증되지 않은 요청은 401, 접근 가능한 기획사가 없는 경우는 403을 반환한다.

| 메서드·경로 | 응답 예시 | 조회 기준 |
| --- | --- | --- |
| `GET /api/v1/hub/hud` | `{"balance":4200,"unclaimedMail":2,"notifications":3}` | 사용 가능 재화, 미수령 우편, 읽지 않은 알림. 우편은 `claimed_at IS NULL`, 알림은 `read_at IS NULL`로 집계한다. |
| `GET /api/v1/hub/recruit-candidates` | `{"items":[{"id":1,"name":"윤하람","cost":0,"requiredLevel":1}]}` | 자기 기획사에 열려 있고 만료되지 않은 미소유 후보를 반환한다. |
| `GET /api/v1/hub/production-genres` | `{"items":[{"id":1,"name":"발라드","sessions":["보컬","피아노","스트링","드럼"]}]}` | 공개 장르만 반환하며 장르별 세션은 편성 슬롯 순서로 정렬한다. |

목록 조회 결과가 비어 있으면 `{"items":[]}`를 반환한다. 금액과 건수는 정수이며, 실제 0과 조회 실패는 구분한다.

개발용 로그인과 지갑은 [로컬 시연 서버](../../tools/hub-preview/)에서 더미 계정과 테스트 재화로 제공한다. 공용 인증 연동 시 서버에서 확인한 사용자와 `HubAccountIdentity`를 연결한다.

## 계정 · 로그인

로그인 없이 부른다. 응답의 `accessToken`을 다른 모든 요청의 `Authorization: Bearer <access-token>`에 넣는다. 토큰은 서버 시각으로 60분 뒤 만료되며, 만료되면 게스트 키로 다시 로그인한다. 오류 본문은 모두 `{"code":"...","message":"..."}`이고 `message`는 화면에 그대로 띄울 수 있다.

| 메서드·경로 | 요청 | 응답 |
| --- | --- | --- |
| `POST /api/v1/auth/guest` | 없음 | 201 `{"userId":1,"accessToken":"…","expiresAt":"2026-12-13T03:00:00Z","guestKey":"…","hasAgency":false}` |
| `POST /api/v1/auth/guest/session` | `{"guestKey":"…"}` | 200 `{"userId":1,"accessToken":"…","expiresAt":"…","previousLoginAt":"2026-12-12T09:00:00Z","hasAgency":true}` |

- `guestKey`는 생성할 때 한 번만 내려준다. 기기에 저장하고, 앱을 다시 열 때 이 키로 로그인한다. 서버는 해시만 보관한다
- `previousLoginAt`은 이번 로그인 직전의 마지막 접속 시각이다. 자리 비운 사이 요약(FR-019)에 쓴다
- `hasAgency`가 false면 기획사 만들기 화면으로 보낸다

| 오류 | 코드 | 상황 |
| --- | --- | --- |
| 400 | `INVALID_REQUEST` | 본문 형식 오류 |
| 401 | `GUEST_KEY_INVALID` | 없는 게스트 키 |
| 403 | `ACCOUNT_BANNED` | 영구 정지 |
| 403 | `ACCOUNT_SUSPENDED` | 기간 정지. 메시지에 끝나는 시각이 들어 있다. 기간이 지나면 다음 로그인에서 자동으로 풀린다 |
| 409 | `INSUFFICIENT_CURRENCY` | (재화를 쓰는 모든 API) 재화 부족 |
