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

## 수동 케이스를 대신하는 흐름 (훅)

사람이 하던 케이스(계획서 9.3 MC, 9.4 LC, RES-05)는 게임 안 흐름과 `hooks.ps1`이 나눠서 한다. 흐름이 `[QA] WAIT <신호>`를 남기면 `run.ps1 -Hook`이 훅을 부른다. 훅은 서버를 바꾸거나, 다른 플레이어 또는 같은 계정의 두 번째 세션 역할을 하거나, 앱을 죽인다. 그다음 기기에 `qa/go-<신호>` 파일을 만들면 흐름이 이어진다.

| `qaFlow` | 케이스 | 게임이 하는 일 | 훅이 하는 일 |
| --- | --- | --- | --- |
| `ops-watch` | MC-04 | 허브의 우편 수, 우편함 잠금 문구, 점검 표시(허브 · 경매 화면), 해제 뒤 정상화까지의 시간을 잰다 | 캠페인 우편, 우편 채널 잠금 · 해제, 점검 켜기 · 끄기 |
| `auction-cross` | MC-02 | 경매 화면에서 입찰하고, 다른 플레이어의 더 높은 입찰이 화면에 뜨는 시간과 반환 수령을 확인한다 | 지급, 다른 플레이어가 같은 물건에 입찰 |
| `same-account` | MC-03 | 같은 우편을 이 화면과 다른 세션이 동시에 받는다. 한 번만 지급되는지, 두 세션이 모두 살아 있는지, 허브가 맞춰지는지 본다 | 같은 게스트 키로 두 번째 세션, 동시에 받기 |
| `outage-watch` | RES-05 | DB 장애 동안 5초마다 호출 결과와 화면(배너 · 문구)을 기록하고, 복구 뒤 스스로 정상이 되는지 본다 | RES-02(`run.sh res`) 실행 |
| `kill-release` · `kill-mail` → `after-kill` | LC-02 | 발매 요청 · 우편 받기 탭 직후 응답 전에 죽고, 다시 켰을 때 한 번만 반영됐는지와 화면 = 서버를 본다 | 응답 6초 지연, 강제 종료 |
| `clock-before` → `clock-after` | LC-04 | 긴 녹음 중 기기 시계를 하루 앞당긴 뒤, 서버 시간 기준인지와 토큰 갱신 횟수를 본다 | 녹음 30분 설정, 시계 변경 · 복구 (`-Root` 필요) |
| `token-renew` | LC-06 | 짧은 토큰이 저절로 갱신되고 로그인 화면이 뜨지 않는지 본다 | (배포 때 `QA_TOKEN_MINUTES=6`) |
| `pause-resume` | LC-01 | 복귀 뒤 같은 세션, 허브 새로 고침, 화면 잔액 = 서버 | `QA_HOOK_BACKGROUND=restart-api`면 백그라운드 중 API 재시작 |

```powershell
powershell -ExecutionPolicy Bypass -Command "& tools\qa\android\run.ps1 -Flows first-release,ops-watch,same-account -Hook tools\qa\android\hooks.ps1"
powershell -ExecutionPolicy Bypass -Command "& tools\qa\android\run.ps1 -Root -Flows clock-before,clock-after -Hook tools\qa\android\hooks.ps1"
```

모든 흐름은 결과 줄에 클라이언트가 본 호출 통계(`calls`, `p50`, `p95`, `max`, 오류 수)를 붙인다. `[QA] MEASURE` 줄은 보고서에 쓰는 시간이며, 그것만으로 실패하지는 않는다. 패킷 손실(N7)은 `../netem.sh loss 10`으로 건다.

## 알아 둘 점

- **망 흉내는 Toxiproxy로 한다.** 앱 통신은 `adb reverse`로 PC에 가므로 에뮬레이터의 가상 네트워크를 거치지 않는다. 에뮬레이터 콘솔의 `network delay`나 비행기 모드만으로는 게임 통신이 끊기지 않는다.
- **APK는 ARM64다.** Unity 6000.6이 Android x86_64를 없앴으므로, 에뮬레이터는 x86_64 이미지의 ARM 번역으로 실행한다. **Android 14 이미지는 번역기가 Unity를 `SIGILL`로 종료시키므로 Android 16(API 36)을 쓴다.** 번역 문제로 실패하면 USB 실기기로 같은 스크립트를 돌린다.
- **에뮬레이터는 호스트 GPU + GLES로 돌린다.** 창 없는 기본 GPU는 소프트웨어라 Unity가 거부하고, 호스트 GPU의 Vulkan 드라이버는 Unity를 종료시킨다. 그래서 `run.ps1`은 에뮬레이터에서만 `-gpu host`와 `-force-gles`를 쓴다. 에뮬레이터 통과는 Vulkan 경로를 보증하지 않는다(실기기는 Vulkan 그대로).
- 첫 실행의 "전체 화면" 안내가 버튼을 가리므로 `run.ps1`이 꺼 둔다. 부팅은 처음 약 105초, 이후 약 25초.
- Git Bash에서 adb로 `/sdcard/...`를 쓸 때는 `MSYS_NO_PATHCONV=1`을 붙인다(경로가 `C:/Program Files/Git/...`로 바뀜). PowerShell 스크립트는 상관없다.
- **버튼 이름은 `TutorialSmoke`(에디터 시험)와 같다.** 화면을 바꾸면 둘을 같이 고친다. 실패하면 먼저 스크린샷으로 게임 결함인지 시험 도구 결함인지 가른다.
- 성능 측정(CC-01 · CC-02) 중에는 에뮬레이터를 돌리지 않는다. 한 대에 CPU 2 ~ 4코어 · RAM 3 GB를 쓴다.
- `edge_http`는 Windows 시험 클라이언트와 같이 쓴다. 프로파일을 바꾸면 둘 다 영향을 받는다.
