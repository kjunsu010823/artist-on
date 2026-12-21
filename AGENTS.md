# ARTIST ON · Unity 검토
- 새 PC에서 시작하거나 작업을 넘겨받을 때 [개발 인수인계](docs/ARTIST-ON-HANDOFF.md)를 확인한다.
- C2 캐릭터 원화, 리깅 및 모션 작업에는 [music-tycoon-c2](.agents/skills/music-tycoon-c2/SKILL.md)를 사용한다.

- 게임 클라이언트의 Unity 프로젝트는 `src/game`이다. Unity 작업은 먼저 [프로젝트 규칙](src/game/AGENTS.md)을 읽고 그 안의 경로는 이 Unity 프로젝트를 기준으로 해석한다. 해당 규칙의 워크플로가 필요한 경우 `src/game/.aibridge/skills/aibridge-development-workflow/SKILL.md`부터 확인한다. Unity를 처음 열 때 AIBridge가 CLI와 로컬 스킬을 생성한다.
- ARTIST ON의 로컬 실행 경로는 `Assets/_Project/ArtistOn/Editor/ArtistOnBuild.cs`의 `ARTIST_ON_LOCAL`과 `Client/ArtistOnApp.cs`의 `Launch`다. 기본 Hub 씬만으로 로컬 게임의 화면을 판단하지 않는다.
- UI 검토에는 [unity-game-ui](.agents/skills/unity-game-ui/SKILL.md), Canvas와 입력에는 [unity-ui-ugui](.agents/skills/unity-ui-ugui/SKILL.md), 재현과 로그에는 [unity-debug](.agents/skills/unity-debug/SKILL.md)를 적용한다. Unity 조작과 증거 수집은 프로젝트의 AIBridge로 수행한다.
- [반복 검토 절차](tools/artist-on-harness/README.md)에 따라 테스트 상태와 실제 기기 관찰을 구분한다. 기존 에디터를 임의로 종료하지 않는다. 화면 비교 결과와 UX 판단은 별도로 보고한다.
