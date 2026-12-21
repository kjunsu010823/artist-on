# Android 자동 플랫폼 스모크 시험

에뮬레이터(가상 폰)에서 게임이 스스로 유저 플로우를 진행하고, 결과를 보고서로 남긴다. 사람은 보고서만 본다. 설계와 케이스는 [QA 테스트 계획서](../../../docs/07-tech/qa/qa-test-plan.md) 6.5 · 9.6.1(AND-01 ~ 05)에 있다.

## 구성

| 파일 | 하는 일 |
| --- | --- |
| `src/game/Assets/_Project/Core/Qa/QaAutopilot.cs` | 게임 안 자동 진행 모드. 개발 빌드에만 들어가고, 플로우 이름(`qaFlow`)을 받았을 때만 켜진다 |
| `setup-emulator.ps1` | 에뮬레이터와 Android 16 이미지 설치, 가상 폰 `mt-qa-1` · `mt-qa-2` 생성 (PC마다 한 번) |
| `run.ps1` | 부팅 → 설치 → 플로우 실행 → 홈 버튼 · 재실행 · 비행기 모드 조작 → 판정 → 보고서 |
| `../toxiproxy.ps1`, `../net.ps1` | 네트워크 프로파일 N0 ~ N6 |
| `../compose.qa.yaml` | 스테이징에 HTTP 입구(28088)와 Toxiproxy(28089 · 28474) 추가 |

## 순서

```powershell
# 1. 한 번만: 에뮬레이터 설치 (약 2 GB)
powershell -ExecutionPolicy Bypass -File tools\qa\android\setup-emulator.ps1

# 2. 시험 APK (Unity 에디터를 닫고)
Unity -batchmode -quit -projectPath src/game -buildTarget Android -executeMethod MusicTycoon.Editor.AndroidBuild.BuildQaEmulator

# 3. 스테이징 + QA 입구 (Git Bash, deploy 폴더)
STAGE=1 EXTRA_COMPOSE=../tools/qa/compose.qa.yaml bin/deploy.sh <sha>

# 4. 실행
powershell -ExecutionPolicy Bypass -File tools\qa\android\run.ps1
powershell -ExecutionPolicy Bypass -File tools\qa\android\run.ps1 -Flows auction -Net N2   # 혼잡 회선에서 경매
powershell -ExecutionPolicy Bypass -File tools\qa\android\run.ps1 -Serial <adb 시리얼>     # USB 실기기
```

결과: `tools/qa/results/android-<시각>-<폰>/summary.md`, 플로우별 로그, 스크린샷(`shots/`). 하나라도 실패하면 종료 코드 1.

## 플로우

| `qaFlow` | 케이스 | 내용 |
| --- | --- | --- |
| `first-release` | AND-01 | 앱 데이터 삭제 → 게스트 → 기획사 → 첫 영입 → 녹음 → 발매 (잔액 600 → 780) |
| `continue` | AND-02 | 강제 종료 뒤 재실행, 다시 로그인 없이 같은 계정 |
| `auction` | AND-03 | 경매 화면 · 새로고침 |
| `pause-resume` | AND-04 | 홈 버튼 → 15초 → 복귀, 같은 세션 |
| `offline-recovery` | AND-05 | 비행기 모드 + Toxiproxy 단절 → 해제, `NETWORK` 오류 뒤 회복 |

## 알아 둘 점

- **망 흉내는 Toxiproxy로 한다.** 앱 통신은 `adb reverse`로 PC에 가므로 에뮬레이터의 가상 네트워크를 거치지 않는다. 에뮬레이터 콘솔의 `network delay`나 비행기 모드만으로는 게임 통신이 끊기지 않는다.
- **APK는 ARM64다.** Unity 6000.6이 Android x86_64를 없앴으므로, 에뮬레이터는 x86_64 이미지의 ARM 번역으로 실행한다. **Android 14 이미지는 번역기가 Unity를 `SIGILL`로 종료시키므로 Android 16(API 36)을 쓴다.** 번역 문제로 실패하면 USB 실기기로 같은 스크립트를 돌린다.
- **에뮬레이터는 호스트 GPU + GLES로 돌린다.** 창 없는 기본 GPU는 소프트웨어라 Unity가 거부하고, 호스트 GPU의 Vulkan 드라이버는 Unity를 종료시킨다. 그래서 `run.ps1`은 에뮬레이터에서만 `-gpu host`와 `-force-gles`를 쓴다. 에뮬레이터 통과는 Vulkan 경로를 보증하지 않는다(실기기는 Vulkan 그대로).
- 첫 실행의 "전체 화면" 안내가 버튼을 가리므로 `run.ps1`이 꺼 둔다. 부팅은 처음 약 105초, 이후 약 25초.
- Git Bash에서 adb로 `/sdcard/...`를 쓸 때는 `MSYS_NO_PATHCONV=1`을 붙인다(경로가 `C:/Program Files/Git/...`로 바뀜). PowerShell 스크립트는 상관없다.
- **버튼 이름은 `TutorialSmoke`(에디터 시험)와 같다.** 화면을 바꾸면 둘을 같이 고친다. 실패하면 먼저 스크린샷으로 게임 결함인지 시험 도구 결함인지 가른다.
- 성능 측정(CC-01 · CC-02) 중에는 에뮬레이터를 돌리지 않는다. 한 대에 CPU 2 ~ 4코어 · RAM 3 GB를 쓴다.
- `edge_http`는 Windows 시험 클라이언트와 같이 쓴다. 프로파일을 바꾸면 둘 다 영향을 받는다.
