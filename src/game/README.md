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

서버의 기획사 잔액·미수령 우편 수·알림 수를 받으면 메인 스레드에서 `HubHudState.Set(new HubHudSnapshot(balance, unclaimedMail, notifications))`을 호출한다. 로그아웃 시 `HubHudState.Set(null)`로 비운다. 아직 데이터를 받지 않은 항목은 대시로 표시한다.

`Hub UI`의 `UIRouter.Routes`에 각 담당자가 기능 프리팹을 등록한다. 허브는 `Artist`, `Training`, `Production`, `Recruit`, `Mail`, `Notification`, `Settings` 키로 화면을 연다. 현재 등록 전인 화면을 누르면 연결 대기 안내가 뜬다.

## Android APK 빌드

Build Profiles에서 Android로 전환한 뒤 **Music Tycoon → Build Android APK**를 선택한다. 결과물은 `Builds/MusicTycoon.apk`다. 현재 빌드에 등록한 씬은 Hub 한 개다. Boot·Login을 연결할 때는 Build Profiles의 씬 순서를 갱신한다.
