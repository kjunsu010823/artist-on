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
