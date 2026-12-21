# ARTIST ON 개발 인수인계

## 현재 기준

새 작업은 원격 `master`의 최신 커밋에서 시작한다. 2026-12-21 기준으로 [세션 숙련도와 종합 랭크](https://app.notion.com/p/43d5a8be18fd81f7a517c2bcaea71875)는 MR !75에 통합했다. 세션별 Lv.1~100과 종합 랭크는 별도이며 기존 등급 단위 경험치 바를 유지한다.

- 퍼즐 변경 `9a6846c`은 [퍼즐 규칙](ai-corpus/artiston/rules-puzzle.md)과 [기획사 규칙](ai-corpus/artiston/rules-agency.md)을 참고한다. 작업실 레벨에 따라 생산량이 증가한다. A·S 블록은 조합으로 얻고 창고는 골드로 20칸씩 확장한다.
- [관리직 스킬트리 기획](https://app.notion.com/p/43d5a8be18fd81519dcae4f8a520e7e9) 중 직무별 스킬과 포인트는 미구현이다. 별도 요청 전까지 보류한다.
- 퍼즐 변경을 적용한 `ed5e7f8` 기반 빌드에서 Unity 검사 451개, Galaxy S23+ 덮어쓰기, 실행 전 저장 파일 2개 해시 일치, 실행 후 A급 기획사 및 멤버 4명 로딩을 확인했다. 실제 계정에서 골드 구매는 하지 않았다. 이후 합류한 QA 수정 `ec77793`은 이 기기 빌드에 포함되지 않았다.

## Studio 주간 기록 연동 · 병합 대기

기존 주간 화면과 바이닐 안내 커밋 `b890ffa` 위에 `feat/seyoung-studio-sync-api` → `feat/seyoung-studio-sync-client` → `feat/seyoung-studio-sync-online` 순으로 쌓았다. 마지막 브랜치에 세 단계가 모두 있다. 서버 API와 배치 작업자에 [주간 시장 변경](../src/server/docs/weekly-market.md)을 먼저 반영하고 Studio 빌드에 같은 서버 주소를 설정한다.

- 주간 트렌드 또는 팬 랭킹에서 로그인 후 **기록 연결**을 선택한다. 조회만 한 경우 팬 랭킹의 **기록 연결**로 다시 열 수 있다. 저장본에는 서버와 계정을 구분하는 해시와 발매 당시 파트 등급, 전송 단계를 보관한다. 다른 계정에 자동으로 이전하지 않는다.
- 정식 발매가 처음 곡을 해금하면 장르 한 건이 생긴다. 해당 초대 공연을 마쳤을 때만 팬이 증가한다. 튜토리얼 지원 발매가 1번 곡을 열기 때문에 신규 플레이에서 남는 정식 발매는 최대 5곡이다. 과거 누적치, 이전 버전 초대, 외주, 자동 계약, 미리보기는 제외한다.
- 미전송 기록은 저장 후 같은 계정에서 재시도한다. 연결한 게스트는 미전송 기록이 있을 때 동일 서버에서 세션 복원을 시도한다. Google은 세션이 없으면 주간 화면에서 다시 로그인한다. 전송된 주에 집계하며 **새로고침**으로 재시도할 수 있다.
- 검증은 서버의 `StudioSyncTest`, `WeeklySpotlightTest`, `WeeklyFanTest`와 Unity의 `tools/artist-on-harness/Review.ps1 -Weekly`로 반복한다. 화면 캡처는 시연 데이터다. 별도 API 검증에서는 격리한 계정으로 실제 제작, 공연, 응답 유실 후 재전송, 오프라인 공연을 확인했다. 운영 배포 및 실기기 검증은 별도다.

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

로그에서 LOCAL_TEST PASS와 Build Finished, Result: Success를 확인한다. APK는 `src/game/Builds/ArtistOn-Studio.apk`로 생성된다. 기존 기기에 업데이트하려면 패키지명 com.musictycoon.game.artistonstudio 및 APK 서명이 일치해야 한다. 기존 PC의 테스트 서명 키 `debug.keystore`는 암호화해 별도로 이전한다. 새 PC의 자동 생성 키로 덮어쓰지 않는다. 기기에서 `Android/data/com.musictycoon.game.artistonstudio/files/studio-0.json`과 `studio-1.json`을 백업한다. 설치본과 새 APK의 인증서 SHA-256을 대조하고 일치할 때만 `adb install -r`로 업데이트한다. 서명이 다르면 삭제하지 않고 중단한다. AI 서버 접근 설정은 운영 담당자와 확인한다. 인증 정보는 Git에 포함하지 않는다.

## Codex 작업 시작 요청

> AGENTS.md, docs/ARTIST-ON-HANDOFF.md, src/game/AGENTS.md, tools/artist-on-harness/README.md를 읽고 원격 master와 노션 기능별 작업 내역을 대조해 줘. 현재 게임은 ARTIST_ON_LOCAL 기반 ARTIST ON Studio야. C2 캐릭터 작업 시 .agents/skills/music-tycoon-c2/SKILL.md를 적용해. 현재 HEAD, 최신 개발 기록, 이전 구현과 남은 검증 항목을 확인하고 요청한 작업을 진행해.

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
