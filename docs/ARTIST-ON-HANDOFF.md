# ARTIST ON 개발 인수인계

## 현재 기준

2026-12-22 경매 통합 및 검증 기준은 master의 `335b8ea`다. 경매 구현, 5인 시연, 100인 동시 입찰 하네스와 최신 AI 경로 수정까지 포함한다. 전체 서버 테스트 253건 중 251건 통과, 실패 0건, 선택형 시장 부하 테스트 2건 건너뜀. [경매 기술 설계 및 부하 검증](https://app.notion.com/p/43e5a8be18fd81fda147f24496e13afb)에 PDF와 GitLab 병합 기록을 보관했다. 이번 통합 후 Android 앱 업데이트 및 운영 서버 배포는 수행하지 않았다.

새 작업은 원격 `master`의 최신 커밋에서 시작한다. 2026-12-21 기준으로 [세션 숙련도와 종합 랭크](https://app.notion.com/p/43d5a8be18fd81f7a517c2bcaea71875)는 MR !75에 통합했다. 세션별 Lv.1~100과 종합 랭크는 별도이며 기존 등급 단위 경험치 바를 유지한다.

- 퍼즐 변경 `9a6846c`은 [퍼즐 규칙](ai-corpus/artiston/rules-puzzle.md)과 [기획사 규칙](ai-corpus/artiston/rules-agency.md)을 참고한다. 작업실 레벨에 따라 생산량이 증가한다. A·S 블록은 조합으로 얻고 창고는 골드로 20칸씩 확장한다.
- [관리직 스킬트리 기획](https://app.notion.com/p/43d5a8be18fd81519dcae4f8a520e7e9) 중 직무별 스킬과 포인트는 미구현이다. 별도 요청 전까지 보류한다.
- 퍼즐 변경을 적용한 `ed5e7f8` 기반 빌드에서 Unity 검사 451개, Galaxy S23+ 덮어쓰기, 실행 전 저장 파일 2개 해시 일치, 실행 후 A급 기획사 및 멤버 4명 로딩을 확인했다. 실제 계정에서 골드 구매는 하지 않았다. 이후 합류한 QA 수정 `ec77793`은 이 기기 빌드에 포함되지 않았다.

## 20초 순차 경매

- 신규 회차는 반박·강다온 순으로 각각 20초를 부여한다. 새로운 적법한 호가가 접수되면 해당 후보 마감을 서버 현재 시각 + 20초로 재설정한다. 이전 공개 회차는 기존 규칙을 마친다.
- S급 첫 호가는 100만 원, 다음 호가는 현재가의 105%를 만 원 단위 올림한다. 최고 입찰자 본인의 재입찰과 다음 호가 외 금액은 차단한다. 동일 기획사는 회차당 한 명만 낙찰받고 이후 관전한다.
- 기존 개장 예고 구간에서 예산을 미리 확정할 수 있다. 무제한 초기화로 다음 예약 시각을 넘어가더라도 한 회차만 열린 상태를 유지한다.
- 100개 기획사 k6 동시 입찰 하네스에서 총 1,459건의 요청, 정상 충돌 1,443건, 비정상 응답·데드락·락 타임아웃 0건을 확인했다. [부하 검증 산출물](https://app.notion.com/p/43e5a8be18fd81fda147f24496e13afb), [재현 방법](../tools/qa/k6/auction-contention.md). 운영 최대 처리량과 다중 서버 검증은 별도 범위다.

## 라이브 경매 예산과 낙찰 우편

- 경매 신규 회차에서 플레이어가 시작할 예산을 확정한다. 서버의 `auction_budget`이 회차별 원금·사용 가능액·반환액을 보관한다. 역전 시 해당 예산으로 즉시 복원하며 회차 종료 시 남은 금액을 서버 지갑으로 자동 반환한다.
- 낙찰은 서버가 접속 여부와 무관하게 정산한다. `AUCTION_WON` 우편에는 수령 기한이 없고 수령 전 기획실 정원을 예약한다. 수령 시 실제 온라인 아티스트 소유권을 이전한다.
- Studio는 `musictycoon.dev.fixtures=true`인 서버의 게스트 테스트 계정에서만 로컬 골드를 경매 예산에 연결한다. 입장 시 로컬 보유액을 서버 테스트 지갑으로 맞추고 확정 예산을 로컬에서 차감한다. 확정 전 요청을 로컬 저장에 남기고, 회차 종료 시 동일 계정의 반환액을 한 번 반영한다. 일반 운영 환경에서는 서버 지갑만 사용한다.
- 로컬 방치 경제 전반의 서버 권위 전환과 반박·강다온의 방별 플레이용 캐릭터 에셋은 별도 개발 범위다.

## Studio 주간 트렌드

2026-12-22 기준 `feat/seyoung-studio-sync-online` 이후 `feat/seyoung-trend-policy` → `feat/seyoung-trend-signals` → `feat/seyoung-trend-studio` 순으로 쌓았다. 최종 브랜치가 master에 `8bd8cf6`으로 병합됐다. [주간 시장 문서](../src/server/docs/weekly-market.md)를 확인하고 API와 작업자를 함께 전환한다. Studio 빌드에 같은 서버 주소를 설정한다.

- 주간 랭킹, 순위별 칭호와 우편은 기본 비활성화 상태다. 개인 팬 성장과 이미 받은 바이닐, 영구 소장은 유지한다.
- 관리 메뉴, 프로필, 앨범에서 주간 트렌드로 들어간다. 최초 로그인 후 기록 연결을 선택한다. 조회만 하기를 선택해도 트렌드 화면에서 다시 연결할 수 있다. Google 세션이 만료되면 다시 로그인한다.
- 연결 후 로컬 정식 앨범과 주간 음원 재생 시간을 기록한다. 감상 50%, 정식 발매 30%, 완료 공연 20%를 사용한다. 활동이 없는 항목을 빼고 각 기획사별로 한 표로 환산한다. 모든 기본 음원을 해금해도 감상으로 참여할 수 있다. 감상 기록은 연결 이전으로 소급하지 않는다.
- 오프라인 기록은 다음 전송이 성공한 한국 시간 주차에 귀속한다. 강제 종료나 주 경계에서 마지막 미전송 구간이 다음 주에 반영될 수 있다. 등록한 서버와 계정이 모두 일치해야 전송한다.
- 검증 절차는 [Unity 하네스](../tools/artist-on-harness/README.md)와 서버의 `TrendOnlyTest`, `WeeklySignalsTest`, `WeeklyLoadTest`를 참고한다.

## 새 PC 설정

- Git, Git LFS, Unity **6000.6.11f1** 및 Android Build Support, SDK/NDK/OpenJDK
- 서버 개발 및 검증은 Java 21, Docker Desktop(MySQL 8.4 및 Testcontainers), 경매 부하 재현에는 k6와 Python 3 + requests가 필요하다.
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

## 로컬 서버 실행 및 검증

기존 PC의 Docker 볼륨과 로컬 데이터는 Git에 포함되지 않는다. 새 로컬 테스트 DB부터 시작하려면 Docker Desktop을 실행한 후 다음 명령을 사용한다.

~~~powershell
Set-Location src/server
docker compose up -d --wait
$env:MUSIC_TYCOON_DEV_FIXTURES = "true"
.\gradlew.bat bootRun
~~~

API 기본 주소는 `http://127.0.0.1:8080`이다. 다른 터미널의 `src/server`에서 `.\gradlew.bat test`를 실행하면 별도 MySQL 컨테이너에서 검증한다. 상세 설정은 [서버 README](../src/server/README.md)를 참고한다. 경매 테스트는 [k6 재현 절차](../tools/qa/k6/auction-contention.md)를 따른다. 기존 휴대폰 데이터가 필요한 경우 이전 PC의 서명 키와 필요시 로컬 DB 백업도 별도 이전해야 한다.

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
