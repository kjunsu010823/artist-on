# game

Unity 6 · Android (IL2CPP · ARM64) · 패키지명 `com.musictycoon.game`

뼈대 🟩 안세영. 폴더 주인은 [../README.md](../README.md) 6장.

- 코드와 에셋은 `Assets/_Project/` 아래에 둔다
- 씬은 `Boot` · `Login` (🟦), `Hub` (🟩) 3개만 둔다. 다른 화면은 프리팹으로 만든다
- 음원 · 영상 · 그림은 Git LFS로 올린다 (`.gitattributes` 🟩)

## Hub 실행

Unity Hub에서 `src/game`을 연다. 기준 에디터는 `6000.6.11f1`이며 Android Build Support, SDK/NDK, OpenJDK가 필요하다. `Assets/_Project/Scenes/Hub.unity`를 열고 Play를 누르면 기획사 전경으로 시작한다. 건물 안의 방이나 방 이름을 누르면 실내로 들어간다. 실내에서는 다른 방으로 바로 이동하거나 전경으로 돌아갈 수 있다.

| 층 | 왼쪽 방 | 오른쪽 방 |
| --- | --- | --- |
| 2층 | 녹음실 · Studio | 기획실 · Office |
| 1층 | 대기실 · Lounge | 연습실 · Practice |

### 방별 테스트 배경과 시설 레벨

전경과 방 그림은 2층 4실 동선 검증용 테스트 에셋이다. [기존 원화](https://app.notion.com/p/4285a8be18fd81e683c6d5f349363ce5)의 건물·연습실·녹음실을 사용하며 기획실과 대기실은 건물 그림에서 추출했다. 각 방의 `RoomBackground` 에셋은 `Assets/_Project/Art/Hub/Resources/Hub/Rooms/`에 있다.

1. 방 에셋의 `Base Artwork`에 기본 실내 이미지를 넣는다.
2. 상위 레벨 그림이 준비되면 `Upgrades`에 적용을 시작할 레벨과 `Artwork`를 등록한다. 건물 전경에서도 외형이 바뀌는 방은 해당 방 영역에 맞춘 투명 `Overview Overlay`를 함께 넣는다.
3. 시설 데이터를 받은 뒤 Unity 메인 스레드에서 `HubFacilityLevels.SetLevel(HubRoomId.Studio, level)`처럼 갱신한다. 실내 그림과 전경 오버레이는 각각 현재 레벨 이하에서 가장 높은 등록 레벨을 사용한다. 기본 전경은 건물 원화를 사용한다.

시설 개선의 비용과 효과는 서버가 처리한다. 기획실은 보유 정원, 연습실은 좌석·훈련 효율, 녹음실은 부스·제작 시간에 영향을 준다. 화면에 새 세션을 연결할 때 기존 시설 상태는 `HubFacilityLevels.Clear()`로 비운다.

### HUD와 기능 화면 연결

일반 빌드에서는 공용 로그인 기능이 발급한 토큰과 HTTPS 서버 주소를 메인 스레드에서 `HubReadClient.BindSession(baseUrl, accessToken)`에 전달한다. 토큰 갱신 때도 같은 메서드를 호출하고 로그아웃 때는 `HubReadClient.ClearSession()`을 호출한다. 허브는 로그인 이후, 앱 복귀, 홈 버튼을 누를 때, 화면이 열려 있는 동안 15초 간격으로 HUD를 조회한다. 계정을 전환하면 이전 계정의 값과 대기 중인 응답을 폐기한다. 아직 값을 받지 못했을 때는 대시, 확인한 값이 0이면 숫자 0을 표시한다.

`Hub UI`의 `UIRouter.Routes`에는 기획실의 `Recruit`와 녹음실의 `Production` 프리팹을 등록했다. 영입 화면은 후보를 선택해 계약금과 필요 레벨을 확인하는 곳이다. 제작 화면에서는 공개 장르를 선택해 편성할 세션 순서를 본다. 두 화면에서 뒤로 가면 원래 방으로 돌아간다. 계약 체결과 실제 곡 제작은 각 담당 기능이 연결할 다음 단계다.

| 조회 경로 | 표시 내용 |
| --- | --- |
| `GET /api/v1/hub/hud` | 기획사의 사용 가능 재화, 미수령 우편 수, 안 읽은 알림 수 |
| `GET /api/v1/hub/recruit-candidates` | 기획사에 열린 영입 후보, 계약금, 필요 레벨 |
| `GET /api/v1/hub/production-genres` | 공개 장르 목록과 장르별 슬롯 순서 |

개발 시연은 [로컬 허브 서버](../../tools/hub-preview/)를 시작하고 USB로 연결한 폰에 개발 APK를 설치한다. 설치가 끝난 뒤 같은 Android SDK의 `adb reverse tcp:18786 tcp:18786`을 실행하고, `adb reverse --list`에서 18786 포트를 확인한 다음 앱을 연다. Editor와 개발 APK는 루프백 서버에서 더미 로그인 세션을 발급받는다. 화면의 ‘테스트 재화’는 개발 지갑 잔액이며, 우편과 알림은 해당 기획사의 개발 DB 행을 매번 집계한다.

## Android APK 빌드

Build Profiles에서 Android로 전환한다. **Music Tycoon → Build Development Android APK**로 개발 시연용 `Builds/MusicTycoon-development.apk`를, **Build Android APK**로 일반 `Builds/MusicTycoon.apk`를 만든다. 현재 시작 씬은 Hub다.

## 준수 담당 화면 연결

| 경로 (UIRouter) | 프리팹 | 화면 |
| --- | --- | --- |
| `Production` | `Features/Production/ProductionScreen.prefab` | 장르 · 슬롯 편성 · 미리듣기 · 제작 진행 · 발매 결과 (SCR-009 ~ 012) |
| `Showcase` | `Features/Unlock/Showcase.prefab` | 음반 진열장 · 듣기 · BGM 지정 (SCR-025) |
| `Settings` | `Features/Settings/Settings.prefab` | 볼륨 · Google 연동 · 로그아웃 (SCR-019) |

Hub의 `UIRouter.Routes`에 위 프리팹을 등록하면 연결된다 (`Production`은 지금의 조회용 화면을 바꾼다). 아래는 코드가 스스로 띄운다.

- **로그인 · 기획사 만들기** (SCR-001 · 020): 첫 씬이 열리면 위에 덮인다. 게스트 시작 · 이어하기 · Google, 기획사가 없으면 이름 입력. 로그인하면 `HubReadClient.BindSession`까지 부른다. 개발 빌드에는 [로그인 없이 보기]가 있어 미리보기 서버로도 볼 수 있다
- **자리 비운 사이 요약** (SCR-027), **해금 보상** (SCR-013), **진엔딩 커밍순** (SCR-015): 별도 캔버스
- **튜토리얼 연결**: `ProductionEvents.Started` · `ProductionEvents.Released`를 구독한다

서버 주소는 개발 빌드에서 `http://127.0.0.1:8080/`이다. 폰은 `adb reverse tcp:8080 tcp:8080`. 다른 주소는 `GameSession.SetServer(url)`. 서버는 `src/server`에서 `docker compose --profile api up -d --build --wait` 한 줄로 뜬다.

로그인했는데 기획사가 없으면 로그인 화면이 기획사 이름 입력(SCR-020)으로 바뀐다. 영입이 연결되기 전에는 개발 빌드의 **[개발용: 테스트 밴드와 바로 시작]**으로 6인 밴드를 받아 제작 흐름을 끝까지 시험할 수 있다.

음원 · 영상은 서버가 주는 키 그대로 아래 폴더에 둔다. 확장자는 빼고 키와 같은 경로 · 이름이면 된다. 없는 파일은 건너뛰고 화면에 "준비 중"을 띄운다.

| 종류 | 폴더 · 이름 | 지금 |
| --- | --- | --- |
| 스템 48개 | `Audio/Resources/Audio/stems/<ballad·rnb>/<1~3>/<vocal·piano·strings·drum·synth_pad·bass>_<1·2>.ogg` | 48개 모두 임시 (합성 WAV) |
| 완성 믹스 6개 | `Audio/Resources/Audio/mix/<ballad·rnb>/<1~3>.ogg` | 대표곡 2개는 진짜 (`mix/ballad/3.mp3` 그대 눈에 눈이 와요, `mix/rnb/3.mp3` 불 꺼진 방), 짧은 곡 4개(임시 1~4)는 임시 |
| 보상 영상 | `Video/Resources/Video/video/rnb/3.mp4` | 「불 꺼진 방」 1절 뮤직비디오 최종본 |

스템 `_1`은 서툰 연주(입문 · 실무), `_2`는 능숙한 연주(숙련 · 전문)다. 같은 곡의 스템은 길이 · BPM · 시작점을 맞춘다 (발라드 72, R&B 90). 빠진 파일과 임시 파일은 `python tools/asset-check/check.py`로 본다. 진짜 파일로 바꾸는 방법은 `tools/asset-check/README.md`. 파일을 넣으면 Unity가 `.meta`를 만들고, 음원 · 영상은 Git LFS로 올라간다.

### Google 로그인 (Android)

- `Features/Account/Android/GoogleSignIn.androidlib`: Credential Manager로 Google ID 토큰을 받는 Android 라이브러리. Unity가 빌드할 때 함께 컴파일한다
- `Features/Account/Resources/GoogleWebClientId.txt`에 **웹 OAuth 클라이언트 ID**를 넣으면 로그인 · 설정 화면의 Google 버튼이 켜진다. 비어 있으면 "준비 중"
- Google Cloud에는 Android 클라이언트(패키지 `com.musictycoon.game` + 빌드한 PC의 서명 SHA-1)도 있어야 한다. 서버는 같은 웹 클라이언트 ID를 `MUSIC_TYCOON_GOOGLE_CLIENT_IDS`로 받는다
- 한 번 Google로 들어온 기기는 다음 실행 때 계정 선택 없이 이어서 들어간다(`requestSilent`). 토큰이 끝나기 5분 전에도 같은 방법으로 새 토큰을 받는다. 계정이 기기에서 지워졌거나 권한을 거둔 경우에만 버튼을 다시 보여 준다
- 현재 웹 클라이언트 ID는 프로젝트 `music-tycoon`(준수 Google 계정)의 것이다. 테스트 중에는 콘솔 **대상 → 테스트 사용자**에 넣은 계정만 로그인된다

### 에디터에서 API 점검

서버를 띄운 뒤 (`MUSIC_TYCOON_DEV_FIXTURES=true`) 메뉴 **Music Tycoon → API Smoke Test** 또는 배치 모드로 게스트 → 기획사 → 제작 → 발매 → 재접속을 실제 서버와 주고받으며 확인한다. 화면 배치는 보지 않는다.

```powershell
Unity -batchmode -projectPath src/game -executeMethod MusicTycoon.Features.Production.EditorTools.ApiSmoke.Run -smokeServer http://127.0.0.1:8080/
```

Windows 11 스마트 앱 컨트롤이 켜져 있으면 Unity 빌드 도구(서명 없는 DLL)가 막혀 스크립트가 컴파일되지 않는다.
