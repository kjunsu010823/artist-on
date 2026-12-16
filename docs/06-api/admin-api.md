# 운영자 API

| 항목 | 내용 |
| --- | --- |
| 작성자 | 김준수 |
| 상태 | 구현됨 |
| 최종 수정일 | 2026-12-16 |

운영 콘솔([src/admin](../../src/admin/README.md))이 쓰는 API다. 게임 앱이 쓰는 API는 [api-spec.md](api-spec.md)에, 이렇게 만든 이유는 [운영 콘솔 설계](../07-tech/ops-console.md)에 있다.

## 공통 규칙

- `POST /admin/api/auth/login`으로 받은 토큰을 `Authorization: Bearer <토큰>`으로 보낸다. 토큰은 120분 동안 쓸 수 있고, 게임 유저의 토큰과 섞어 쓸 수 없다(401).
- 권한은 세 단계다. 높은 권한은 낮은 권한의 일을 모두 할 수 있다.

| 권한 | 할 수 있는 일 |
| --- | --- |
| `VIEWER` 조회 | 모든 `GET`. 단, 운영자 계정 목록은 볼 수 없다 |
| `OPERATOR` 운영 | 지급 · 회수, 제재, 점검 · 잠금, 밸런스 패치, 우편 · 공지, 경보 규칙 |
| `ADMIN` 관리자 | 운영자 계정 관리, 자기가 쓴 패치의 단독 승인 |

- 권한은 요청마다 DB에서 다시 확인한다. 권한을 내리거나 계정을 끄면 이미 발급한 토큰에도 바로 적용된다.
- 오류 본문은 `{"code","message"}`다. `message`는 화면에 그대로 띄우는 한국어다.
- 시각은 UTC ISO-8601로 주고받는다. `days`로 묶는 통계는 한국 날짜 기준이다.
- 무언가를 바꾸는 요청은 모두 같은 트랜잭션에서 감사 로그를 남긴다.

## 로그인과 운영자 계정

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `POST /admin/api/auth/login` | 없음 | `{"loginId","password"}` → `{adminId, loginId, role, accessToken, expiresAt}`. 같은 아이디로 5번 틀리면 5분간 429 `ADMIN_LOGIN_LOCKED` |
| `POST /admin/api/auth/password` | VIEWER | `{"current","next"}` 자기 비밀번호 변경. 새 비밀번호는 10자 이상 |
| `GET /admin/api/admins` | ADMIN | 운영자 목록 |
| `POST /admin/api/admins` | ADMIN | `{"loginId","password","role"}` 추가 |
| `PUT /admin/api/admins/{id}/role` | ADMIN | `{"role"}` 권한 변경. 자기 권한은 바꿀 수 없다 |
| `PUT /admin/api/admins/{id}/enabled` | ADMIN | `{"enabled"}` 계정 켜기 · 끄기 |

## 관제

경로 앞에 `/admin/api/ops`가 붙는다.

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `GET /live` | VIEWER | 실시간 스트림(SSE). 아래 표 참고. 동시에 50개까지 열리고, 넘으면 503 `TOO_MANY_VIEWERS` |
| `GET /snapshot` | VIEWER | 스트림의 `snapshot`과 같은 내용 한 번 |
| `GET /history?hours=1` | VIEWER | 1이면 메모리의 10초 간격, 2~720이면 저장된 1분 기록 |
| `GET /apm?minutes=15` | VIEWER | 경로별 요청 수 · p50 · p95 · 오류 · 요청당 SQL 수, 응답 시간 분포, 서버 상태 (1~60분) |
| `GET /apm/timeline` | VIEWER | 지난 59분의 1분 단위 흐름. 채널별 요청 수 · p95 · 거절 · 서버 오류와, 분마다의 응답 시간 분포 |
| `GET /traces?kind=slow&limit=100` | VIEWER | 요청 한 건이 실행한 SQL과 걸린 시간. `kind`는 `slow`, `errors`, `latest` |
| `GET /sql?order=total` | VIEWER | SQL 문장별 실행 수 · 시간. `order`는 `total`, `count`, `avg`, `max` |
| `GET /jobs` · `GET /database` | VIEWER | 배경 작업의 마지막 실행과 실패 · DB 상태와 테이블 크기 |
| `GET /errors` | VIEWER | 같은 원인끼리 묶은 경고와 오류 로그 |
| `GET /alerts` | VIEWER | 규칙과 현재 값, 고를 수 있는 지표, 메신저 연결 여부 |
| `POST /alerts` · `PUT /alerts/{id}` | OPERATOR | `{"name","metric","comparator":"GT·LT","threshold","forSeconds","severity":"INFO·WARN·CRIT","enabled"}` |
| `GET /incidents` · `GET /incidents/{id}` | VIEWER | 최근 100건 · 한 건과 대응 기록 |
| `POST /incidents/{id}/ack` | OPERATOR | 내가 확인 중임을 표시 |
| `POST /incidents/{id}/notes` | OPERATOR | `{"body"}` 대응 기록 |
| `GET /traffic?hours=24&backHours=24` | VIEWER | 초당 요청 · p95 · 오류율 · 동시 접속의 흐름과 `backHours` 전 같은 구간, 기능 · 앱 버전 · 응답 코드별 요청 수, 주고받은 바이트, 바쁨과 응답 시간의 관계, 요청이 많은 유저 (1~720시간) |
| `GET /traffic/week` | VIEWER | 최근 4주의 요일 × 시간대 평균과 가장 조용한 두 시간 |

`GET /live`가 보내는 이벤트:

| 이벤트 | 언제 | 내용 |
| --- | --- | --- |
| `hello` | 연결 직후 | 최근 게임 이벤트와 첫 `snapshot` |
| `snapshot` | 2초마다 | 채널별 요청 · 지연 · 오류, 접속자, 화면별 플레이 중인 유저 수(`present`), 서버 상태, 진행 중인 작업, 재화 총량 |
| `events` | 생길 때 | 발매 · 해금 · 재화 · 입찰 · 가입 |
| `incident` · `risk` · `patch` · `campaign` · `control` | 생길 때 | 인시던트 · 이상 행위 · 패치 상태 · 발송 상태 · 점검과 잠금 변경 |

`EventSource`는 `Authorization` 헤더를 보낼 수 없어서 콘솔은 `fetch`로 스트림을 읽는다. 토큰이 만료되면 스트림도 닫힌다.

## 점검과 기능 잠금

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `GET /control` | VIEWER | 점검 설정과 채널별 잠금 |
| `PUT /control/maintenance` | OPERATOR | `{"enabled","startsAt","endsAt","message","allowUserIds"}`. `allowUserIds`의 유저는 점검 중에도 들어올 수 있다 |
| `PUT /control/channels/{id}` | OPERATOR | `{"locked","message"}` |

| 채널 `id` | 잠그면 막히는 것 |
| --- | --- |
| `ACCOUNT` | 신규 가입 (기존 유저의 로그인은 된다) |
| `STUDIO` · `RECRUIT` · `TRAINING` · `GIG` · `FACILITY` | 새로 시작하는 녹음 · 발매, 영입, 훈련, 일감, 시설 개선 |
| `AUCTION` | 입찰 · 반환금 수령 |
| `MAIL` | 우편 수령 |

조회(`GET`)는 잠그지 않으므로 화면은 계속 열린다. 앱이 받는 응답은 점검이면 503 `MAINTENANCE`, 잠금이면 503 `FEATURE_LOCKED`다. 둘 다 `message`를 그대로 보여 주면 된다. 다른 서버에는 5초 안에 적용된다.

## 밸런스 패치

상태: `DRAFT` → `REVIEW` → `SCHEDULED` → `APPLIED` → `ROLLED_BACK`. 반려되면 `REJECTED`, 취소하면 `CANCELLED`, 적용하지 못하면 `FAILED`다.

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `GET /balance` | VIEWER | 바꿀 수 있는 값 전부. 현재 값, 단위, 허용 범위, 잠긴 이유 |
| `GET /patches` · `GET /patches/{id}` | VIEWER | 목록 · 상세 |
| `POST /patches` · `PUT /patches/{id}` | OPERATOR | `{"title","note","changes":[{"target","newValue"}]}`. 수정은 작성자만, `DRAFT`와 `REJECTED`에서만 |
| `POST /patches/{id}/submit` | OPERATOR | `{"forecast"}` 검토 요청. `forecast`는 작성자가 본 시뮬레이션 결과(JSON 문자열) |
| `POST /patches/{id}/approve` | OPERATOR | `{"note","applyAt"}`. `applyAt`이 없으면 바로 적용 |
| `POST /patches/{id}/reject` | OPERATOR | `{"reason"}` |
| `POST /patches/{id}/cancel` | OPERATOR | 적용 전 패치를 취소 |
| `POST /patches/{id}/rollback` | OPERATOR | `{"reason"}` 이전 값으로 되돌리는 패치를 만들어 바로 적용 |
| `GET /patches/{id}/impact?hours=24` | VIEWER | 적용 뒤와, 같은 길이의 적용 전을 비교 (최대 14일) |

| 오류 | 뜻 |
| --- | --- |
| 400 `PATCH_TARGET_UNKNOWN` · `PATCH_VALUE_INVALID` · `PATCH_EMPTY` | 목록에 없는 값 · 게임이 읽을 수 없는 값 · 바뀐 값 없음 |
| 409 `PATCH_SELF_REVIEW` | 자기 패치는 다른 운영자가 승인해야 한다. `ADMIN`은 사유(5자 이상)를 적으면 단독 승인할 수 있다 |
| 409 `PATCH_STATUS` | 다른 운영자가 먼저 처리했다 |

초안을 쓴 뒤 값이 달라졌으면 한 값도 바꾸지 않고 `FAILED`가 된다.

## 우편과 공지

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `GET /campaigns` | VIEWER | 보낸 수, 수령한 수, 예약 |
| `POST /campaigns/preview` | OPERATOR | `{"segment","currencyAmount"}` → 대상 수, 예시 8곳, 총 지급액 |
| `POST /campaigns` | OPERATOR | `{"kind":"MAIL·NOTICE","title","body","currencyAmount","itemId","itemQty","segment","reason","sendAt"}` |
| `POST /campaigns/{id}/cancel` | OPERATOR | 발송 시작 전에만 취소. 늦으면 409 `CAMPAIGN_STARTED` |

`segment`는 모두 선택이고 함께 적으면 모두 만족하는 기획사만 고른다: `agencyIds`(500곳까지), `minLevel`, `maxLevel`, `provider`, `activeDays`, `inactiveDays`, `ending`. 정지 · 차단된 계정에는 보내지 않는다.

## 유저 흐름과 앱 상태

앱이 [스스로 보낸 사용 기록](api-spec.md#앱-사용-기록-준수)으로 계산한다. 모두 `VIEWER`이고 경로 앞에 `/admin/api/ops`가 붙는다.

| 메서드 · 경로 | 내용 |
| --- | --- |
| `GET /flows?days=7` | 화면별 방문 · 머문 시간 · 종료 · 되돌아감 · 실패 · 예외 · fps, 화면 사이 이동, 버튼별 누른 수와 연달아 누름 |
| `GET /flows/path?start=Hub&forward=true&steps=4` | 한 화면에서 다음으로 간 길. `forward=false`면 그 화면까지 온 길, `start`가 없으면 앱을 켠 때부터 |
| `GET /flows/funnel?step=SCREEN:Hub&step=TAP:제작` | 한 세션이 이 순서대로 했는지. 단계마다 남은 세션, 걸린 시간의 중앙값, 오지 않은 세션이 끝난 화면 |
| `GET /sessions?kind=all&query=&userId=&limit=100` | 세션 목록. `kind`는 `all`, `live`, `trouble`(강제 종료 · 예외 · 요청 실패 3번 이상), `long`(30분 초과) |
| `GET /sessions/summary?days=14` | 하루 세션과 유저, 길이의 중앙값과 상위 10%, 길이 분포, 마지막 화면 |
| `GET /sessions/{id}` | 세션 하나의 사건 전부와 그동안의 재화 변화. 없으면 404 `SESSION_NOT_FOUND` |
| `GET /client?days=7` | 무사고 세션 비율, 버전 · 기기 · 화면별 fps, 앱 예외 묶음, 앱이 받은 실패 응답, 유저가 기다린 시간과 서버가 쓴 시간 |

`flows` 세 경로는 `days`(1~30), `platform`, `version`, `who`(`NEW`는 가입 첫날, `RETURNING`은 그 뒤)로 거른다. 세션이 많으면 최근 것부터 정해진 수까지만 계산하고, 전체 수는 `allSessions`에 준다.

## 게임 분석

모두 `VIEWER`이고 `days`는 1~90이다.

| 메서드 · 경로 | 내용 |
| --- | --- |
| `GET /economy?days=14` | 발행과 소모, 재화 총량, 사유별 흐름, 잔액 분포, 지니 계수, 로렌츠 곡선(`lorenz`, 5% 간격 21점), 원장과 잔액이 다른 기획사 |
| `GET /activity?minutes=60` | 원장을 1분 단위로 묶은 발행 · 소모와 사유별 건수 (10~180분) |
| `GET /players?days=14` | DAU, 가입, 재방문율, 첫 곡까지의 단계별 도달, 날마다 최근 7일의 신규 · 유지 · 복귀 · 이탈(`growth`), 최근 3주에 사흘 넘게 플레이했지만 사흘째 오지 않은 유저 100명까지(`leavers`) |
| `GET /auctions?days=14` | 회차와 매물, 최근 입찰, 등급별 낙찰가 |
| `GET /auctions/{roundId}/prices` | 한 회차의 입찰가가 오른 순서. 올려 쓴 입찰까지 원장의 `BID_HOLD`로 되살린다 |
| `GET /content?days=14` | 곡별 도전과 해금(기간 안에 발매한 4인 편성만), 장르, 평점 분포 |

## 유저와 제재

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `GET /search?query=&status=&provider=&sort=recent&page=0` | VIEWER | 번호 또는 기획사 이름으로 검색 |
| `GET /players/{userId}` | VIEWER | 유저 한 명의 전체 기록 |
| `GET /risks?status=OPEN` | VIEWER | 이상 행위 검토 건 |
| `POST /risks/{id}/close` | OPERATOR | `{"sanctioned","note"}` 처리 결과 기록. 문제없음으로 닫으면 24시간 동안 같은 건을 다시 열지 않는다 |

지급 · 회수 · 제재 경로는 `/admin/api/users`다.

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `GET /admin/api/users?query=` · `GET /admin/api/users/{userId}` | VIEWER | 검색 · 상세 |
| `POST /admin/api/users/{userId}/grant` · `revoke` | OPERATOR | `{"amount","reason"}` 우편으로 지급 · 즉시 회수. 잔액보다 많이 회수하면 409 |
| `POST /admin/api/users/{userId}/grant-item` · `revoke-item` | OPERATOR | `{"itemId","quantity","reason"}`. 보유보다 많이 회수하면 409 `INSUFFICIENT_ITEM` |
| `POST /admin/api/users/{userId}/sanctions` | OPERATOR | `{"kind":"WARNING·SUSPEND·BAN·LIFT","reason","days"}`. `days`는 `SUSPEND`만 1~3650 |
| `GET · POST /admin/api/items` | VIEWER · OPERATOR | 아이템 목록 · 등록 `{"code","name","type"}` |
| `GET /admin/api/stats?days=7` | VIEWER | 날짜별 요약. 콘솔은 쓰지 않으며 기존 호출을 위해 남겨 두었다 |

## 감사 로그

| 메서드 · 경로 | 권한 | 내용 |
| --- | --- | --- |
| `GET /audit?beforeId=&adminId=&action=&query=&limit=100` | VIEWER | 최신순. 다음 쪽은 마지막 번호를 `beforeId`로 |
| `GET /audit/activity?days=30` | VIEWER | 날짜 · 작업 · 운영자별 건수 (1~90일) |
| `GET /audit/verify` | VIEWER | 해시 체인 전체를 다시 계산한다. `{"intact","checked","brokenAt","lastHash"}` |

## 앱에 생긴 변화

- 모든 `/api/**` 응답에 요청 번호 `X-Request-Id`가 붙는다. 문의를 받을 때 이 번호로 로그와 요청 추적을 찾는다.
- 앱은 모든 요청에 `X-App: android/1.0`처럼 자기 종류와 버전을 적는다. 트래픽을 앱 버전별로 나누는 데만 쓰고, 없으면 `unknown`으로 센다.
- 앱이 [사용 기록](api-spec.md#앱-사용-기록-준수)을 15초마다 보낸다.
- 503 `MAINTENANCE`와 `FEATURE_LOCKED`가 새로 생겼다. 앱의 공통 오류 처리가 `message`를 띄우므로 앱 코드는 바꾸지 않았다.
