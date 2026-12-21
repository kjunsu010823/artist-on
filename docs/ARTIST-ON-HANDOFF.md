# ARTIST ON 개발 인수인계

## 현재 기준

ARTIST ON Studio의 게임 소스는 `master`에 통합되어 있다. 기존 Android 실기기 검증 빌드는 `454e232`이며, 7개 후속 커밋은 병합 커밋 `878f40a`에 포함되었다. 현재 master의 HEAD와 노션 상태를 확인한 후 작업을 시작한다.

## 새 PC 설정

- Git, Git LFS, Unity **6000.6.11f1** 및 Android Build Support, SDK/NDK/OpenJDK
- GitLab 프로젝트 읽기·쓰기 권한과 Notion 워크스페이스 접근 권한
- Codex에서 저장소 루트를 열고 Unity Hub에서는 `src/game`을 연다.

```powershell
git lfs install
git clone --branch master https://lab.ssafy.com/kjunsu010823/final_project.git
Set-Location final_project
git lfs pull
git lfs fsck
git status -sb
git rev-parse HEAD
```

Unity 최초 실행 시 `Packages/manifest.json`과 `packages-lock.json`에 고정된 Git 패키지를 받는다. AIBridge가 초기화되면 프로젝트 로컬 CLI와 워크플로 스킬이 생성된다. `Library`, `Temp`, `Builds`는 새 PC에서 재생성한다. 프로젝트 스킬은 `.agents/skills`에서 사용한다. C2 제작법, 참조 원화, 예제 C# 코드와 측정 스크립트는 [music-tycoon-c2](../.agents/skills/music-tycoon-c2/SKILL.md)에 있다. 예제 코드는 Unity 프로젝트 외부에 있다.

## Android 빌드 및 검사

Unity를 한 번 열고 Android 타깃 및 SDK 경로가 준비되었는지 확인한다. 기존 Unity 창을 닫고 아래 명령에서 Unity 설치 경로를 PC에 맞게 지정한다.

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.6.11f1/Editor/Unity.exe'
$project = (Resolve-Path 'src/game').Path
& $unity -batchmode -quit -projectPath $project -buildTarget Android -executeMethod MusicTycoon.ArtistOn.Editor.ArtistOnChecks.Run -logFile "$project/artiston-checks.log"
& $unity -batchmode -quit -projectPath $project -buildTarget Android -executeMethod MusicTycoon.ArtistOn.Editor.ArtistOnBuild.Run -artistStudio -logFile "$project/artiston-build.log"
```

로그에서 LOCAL_TEST PASS와 Build Finished, Result: Success를 확인한다. APK는 `src/game/Builds/ArtistOn-Studio.apk`로 생성된다. 기존 기기에 업데이트하려면 패키지명 com.musictycoon.game.artistonstudio 및 APK 서명이 일치해야 한다. 기존 PC의 테스트 서명 키와 기기 저장은 안전하게 별도 이전한다. AI 서버 접근 설정은 운영 담당자와 확인한다. 인증 정보는 Git에 포함하지 않는다.

## Codex 작업 시작 요청

> AGENTS.md와 src/game/AGENTS.md, tools/artist-on-harness/README.md를 읽고 원격 master와 노션 기능별 작업 내역을 대조해 줘. 현재 게임은 ARTIST_ON_LOCAL 기반 ARTIST ON Studio야. C2 캐릭터 작업 시 .agents/skills/music-tycoon-c2/SKILL.md를 적용해. 현재 HEAD, 최신 개발 기록, 이전 구현과 남은 검증 항목을 확인하고 요청한 작업을 진행해.

## 개발 이력

- [기능별 작업 내역](https://app.notion.com/p/4345a8be18fd81008603cc21bda1e7a9)
- [DEV-188](https://app.notion.com/p/43c5a8be18fd81e8a74ff48f75263227) 사옥 확대·집중·직원 승급 (36d5151)
- [DEV-189](https://app.notion.com/p/43c5a8be18fd817cbec9caeba755cb80) 개인 랭크 퍼즐·잠재력 카드 (e6b6415)
- [DEV-190](https://app.notion.com/p/43c5a8be18fd81eaab39f835857a9f20) 정식 발매·영구 보상 (869b502)
- [DEV-191](https://app.notion.com/p/43c5a8be18fd818992dcc6d072a6571e) 프로듀서·AI 매니저 (6bc2976)
- [DEV-192](https://app.notion.com/p/43c5a8be18fd8138b9e7f471746e6489) 슬롯 동기화·Android 검증 (454e232)

기존 실기기에서 업데이트 후 저장 로딩은 확인했다. OS 화면 꺼짐 렌더링과 실제 AI 서버 답변, 기존 아티스트 전원의 A판 동시 해금 제보는 추가 검증이 남아 있다. 시작 로그에 AssetPackManager 클래스 누락이 기록되었다.

## 로컬 작업 백업

별도 원격 브랜치에는 작업 파일과 이전 커밋을 보존했다. 이전 버전의 실험이 섞여 있으므로 기능별 차이를 확인하고 필요한 것만 적용한다.

| 백업 브랜치 | 범위 |
|---|---|
| backup/seyoung-foundation | 초기 기획·원화·흐름 문서 |
| backup/seyoung-studio-local | C2 걷기 검토 및 Unity 설정 |
| backup/seyoung-tcp-pool | API·서버 성능 개선 실험 |
| backup/seyoung-lofi-history | 이전 음악 및 로컬 통합 |
| backup/seyoung-offline-history | 오프라인 플레이 |
| backup/seyoung-practice-walk-history | 연습실 걷기 |
| backup/seyoung-recruit-history | 이전 영입 수정 |

기존 PC의 Codex 대화, 작업 폴더 밖의 캡처·APK, 개인 설정은 별도 파일이다. 게임의 기준은 master와 노션 개발 이력이다.
