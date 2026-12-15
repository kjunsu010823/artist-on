# 허브 개발 시연 서버

Windows에서 Java 21, Python 3.9 이상, MySQL Server 8.4를 사용한다. `java`, `mysql`, `mysqld`, `mysqladmin`을 PATH에 둔다. Gradle은 함께 넣은 wrapper로 실행한다. 첫 실행에는 의존성을 내려받을 네트워크 연결이 필요하다.

프로젝트 루트에서 실행한다.

```powershell
py -3 tools/hub-preview/preview.py start
```

기본 데이터 위치는 `%LOCALAPPDATA%\MusicTycoon\HubPreview`다. 최초 실행은 이 폴더에 전용 MySQL을 초기화하고 `docs/05-data/schema.sql`과 `fixtures.sql`을 적용한다. 다음 실행은 기존 데이터를 재사용한다. 처음 상태로 다시 시연하려면 중지한 뒤 `--state <새 빈 폴더>`를 지정한다. HTTP 서버는 `127.0.0.1:18786`, 전용 DB는 `127.0.0.1:33346`에서 실행된다. 해당 포트가 이미 사용 중이면 시작을 중단한다. DB 비밀번호는 로컬 데이터 폴더에만 저장되고 HTTP 서버의 DB 계정에는 SELECT 권한만 있다.

Android 개발 빌드를 USB로 연결하고 다음 명령을 실행한다.

```powershell
adb reverse tcp:18786 tcp:18786
```

개발 클라이언트의 로그인 화면에서 버전 글자를 5번 누르고 **로그인 없이 보기**를 누르면 `GET /dev/session`에서 30분 동안 유효한 테스트 토큰을 받는다. 공용 서버에 이미 로그인했다면 설정에서 로그아웃해 선택 화면으로 돌아간다. 기본 시연 기획사의 잔액은 4,200, 미수령 우편은 2건, 읽지 않은 알림은 3건이다. `GET /dev/session?fixture=alternate`는 두 번째 고정 시연 기획사로 계정별 응답을 비교할 때 사용한다.

녹음실의 조회용 장르 목록에서 R&B의 순서는 보컬 → 신스패드 → 베이스 → 드럼이다. 예전 데이터에 기타가 남아 있으면 서버를 중지한 뒤 새 빈 폴더를 `--state`로 지정해 실행한다. HUD **로그인**을 누르면 공용 로그인으로 돌아간다.

| GET 경로 | 조회 결과 |
| --- | --- |
| `/api/v1/hub/hud` | 기획사의 사용 가능 재화 `balance`, 기한이 남았거나 기한이 없는 미수령 우편 `unclaimedMail`, 안 읽은 알림 `notifications` |
| `/api/v1/hub/recruit-candidates` | 그 기획사의 유효한 공개 후보 목록. 각 항목은 후보 번호, 이름, 계약금, 요구 레벨을 포함한다. |
| `/api/v1/hub/production-genres` | 출시된 장르 목록과 슬롯 순서의 세션 이름 |

시연 서버의 Gradle 빌드는 공용 서버에서 `com.musictycoon.agency.hub` 패키지만 가져온다. 이 패키지에는 공유 컨트롤러와 `HubHudService` 인터페이스를 둔다. 공용 서버는 `LiveHubHudService`를 통해 인증·지갑·우편을 조회하고, 시연 서버는 `PreviewHudService`로 시연 세션과 읽기 전용 DB를 사용한다.

공유 코드를 바꾼 뒤에는 `tools/hub-preview`에서 `.\gradlew.bat bootJar`를 실행한다. 새 시연 DB 기준으로 만료된 우편과 이미 수령한 우편은 집계에서 빠져야 한다. HUD에서 기본 계정은 재화 4,200·우편 2·알림 3, 두 번째 계정은 재화 120·우편 1·알림 0이 표시되며 토큰 없는 요청은 401을 반환한다.

### 종료

실행 중인 터미널에서 Ctrl+C를 누르거나 다른 터미널에서 다음 명령을 실행한다. 별도 데이터 폴더로 시작했다면 같은 `--state`를 지정한다.

```powershell
py -3 tools/hub-preview/preview.py stop
adb reverse --remove tcp:18786
```
