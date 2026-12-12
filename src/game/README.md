# game

Unity 6 · Android (IL2CPP · ARM64) · 패키지명 `com.musictycoon.game`

뼈대 🟩 안세영. 폴더 주인은 [../README.md](../README.md) 6장.

- 코드와 에셋은 `Assets/_Project/` 아래에 둔다
- 씬은 `Boot` · `Login` (🟦), `Hub` (🟩) 3개만 둔다. 다른 화면은 프리팹으로 만든다
- 음원 · 영상 · 그림은 Git LFS로 올린다 (`.gitattributes` 🟩)

## Hub 실행

1. Unity Hub에서 이 폴더(`src/game`)를 연다. 기준 에디터는 `6000.6.11f1`이며 Android Build Support, SDK/NDK, OpenJDK 모듈이 필요하다.
2. `Assets/_Project/Scenes/Hub.unity`를 열고 Play를 누른다. 빈 Hub에는 카메라, 화면 크기에 맞춰지는 Canvas, 화면 프리팹이 열릴 `Screens` 영역과 EventSystem이 있다.
3. 기능 화면을 붙일 때는 `Hub UI`의 `UIRouter`에서 `Routes`에 화면 키와 프리팹을 등록한다. 예를 들어 준수의 제작 프리팹을 `Production`으로 등록하면 `MusicTycoon.Core.UI.UIRouter.Open("Production")`으로 열고 `UIRouter.Close()`로 돌아온다. 등록 전 호출은 `false`를 반환한다.

## Android APK 빌드

Build Profiles에서 Android로 전환한 뒤 **Music Tycoon → Build Android APK**를 선택한다. 결과물은 `Builds/MusicTycoon.apk`다. 현재 빌드에 등록한 씬은 Hub 한 개다. Boot·Login을 연결할 때는 Build Profiles의 씬 순서를 갱신한다.
