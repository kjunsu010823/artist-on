# ARTIST ON 화면 검토

Windows의 이 저장소 루트에서 실행한다. Unity 6000.6.11f1과 Android Build Support, Git LFS로 받은 게임 에셋이 필요하다. 같은 프로젝트의 Unity 창은 먼저 닫는다. 처음에는 고정한 Git 패키지를 받기 위해 네트워크가 필요하다.

```powershell
./tools/artist-on-harness/Review.ps1
```

다른 설치 위치에서는 `-Editor 'C:/경로/Editor/Unity.exe'` 또는 환경 변수 `UNITY_EDITOR`를 사용한다. 기본 출력은 `src/game/Library/ArtistOnReview/<시각>`이다. `Library`를 정리해도 남길 결과는 `-OutputRoot`로 외부 경로를 지정한다.

## 5개 기획사 실시간 경매 재현

- 서버 통합 테스트 `com.musictycoon.auction.AuctionTest.randomFiveAgencyAuctionReplay`는 독립 MySQL 테스트 DB에서 5개 게스트 기획사를 만들고 각각 1000만 원을 예치한다. 고정 시드 20261222로 다음 입찰자와 1~19초 대기 시간을 선택하며 실제 API 호가만 제출한다.
- 환경변수 `ARTIST_AUCTION_RACE_TRACE`에 저장할 JSON 파일 절대 경로를 설정하고 해당 테스트를 실행한다. 이 기록에는 합성 기획사명, 호가, 대기 시간 및 관찰 기획사의 서버 응답만 들어간다.
- `./tools/artist-on-harness/Review.ps1 -AuctionRaceTrace <trace.json> -OutputRoot <출력 경로>`는 실제 Unity 경매 UI로 응답을 재생한다. `screens/race/timeline.csv`에는 PNG별 16fps 유지 프레임 수, `auction.pcm`에는 24kHz 모노 16비트 효과음이 들어 있다. 서버 대기 구간만 압축하여 첫 후보의 마지막 20초 및 낙찰을 보여준다.

## 방 메뉴와 경매 가독성 검사

`./tools/artist-on-harness/Review.ps1 -Readability`는 Unity 에디터의 실제 화면 코드에 메모리 내 시연 데이터를 넣는다. 기존 저장을 불러오거나 서버에 접속하지 않는다. 로컬 기획사와 모의 경매는 5개 화면 크기에서 29개 상태를, 온라인 경매는 6개 크기에서 20개 상태를 각각 그린다. 라이브 영입 경매는 6개 크기에서 20개 상태를 추가로 그린다. 총 337장이며 `screens/states.csv`에서 파일명을 찾을 수 있다. 1412×652와 652×1412는 온라인판 CanvasScaler를 고려한 긴 화면 크기다. 실기기 캡처와 구분한다.

- 방과 영입 목록에서 실제 표시된 글자 크기와 줄 수는 `screens/type.tsv`에 기록한다. 열 순서는 장면, 상위 요소, 설정 크기, 표시 크기, 줄 수, 폭, 높이, 문구다. 기본 방 목록은 18, 경매와 영입은 20 UI 단위 아래로 글씨가 줄거나 줄 수에 비해 텍스트 영역이 작으면 실패한다.
- 방 이동과 배정, 녹음 합류·예약·취소, 휴식 중 업무 변경은 기존 화면 전환 검사에 포함된다. 별도로 관리 → 모의 경매 → 돌아가기, 모의 경매의 후보 전환·금액 증감·확인창 취소, 집중 모드 설정 변경을 누른다. 금액이 바뀌거나 동작이 어긋나면 실패한다.
- 온라인 경매는 실제 `AuctionView`에 가상의 응답을 넣고 상단 바 공간을 확보한다. 첫 입찰, 재입찰, 본인 최고가 인상, 가격 갱신, 잔액 부족, 큰 금액에서 증감 버튼과 잔액, 확정 가능 여부를 검사한다. 네트워크와 실제 입찰, 계정, 반환 우편 전달, 다른 이용자와의 동기화는 검사하지 않는다.
- 라이브 영입 경매에서 마감 10초, 3초, 연장, 잔액 부족, 입찰 포기와 복귀, 낙찰·유찰, 다음 후보 전환을 확인한다. 서버의 예시 응답을 사용한다. 1280×720 영상은 대기 구간을 압축하며 마지막 10초는 실제 속도로 보여 준다. 소리는 게임과 같은 파형을 프레임 기준으로 합성하므로 단말 스피커와 지연 시간은 별도로 확인한다.
- 실행 결과의 `screens/auction` 폴더에서 `ffmpeg -framerate 16 -i %03d.png -f s16le -ar 24000 -ac 1 -i auction.pcm -c:v libx264 -pix_fmt yuv420p -c:a aac -movflags +faststart finale.mp4`로 29초 영상을 만든다.
- 각 화면을 가로와 세로로 열어 시선 순서, 멤버 이름과 상태의 연결, 초상화 위의 가림, 가격 변경 경고와 버튼 여백을 확인한다. 글자 크기 검사만으로 이 판단을 대신할 수 없다.

## 시설별 네 자리와 추천 검사

`./tools/artist-on-harness/Review.ps1 -Slots`는 게임의 방 상세 화면과 실제 버튼을 사용한다. 1460×720, 720×1490, 720×900, 1000×720, 820×720에서 각각 16개 상태를 그린다. `screens/states.csv`에 80장이 있어야 한다. `screens/type.tsv`에서 슬롯 화면의 최소 표시 크기 18과 줄 높이를 확인한다.

- `Office`, `OfficeFull`은 직무 잠금, 채용 비용, 승급 조건을 확인한다. 창립 때 이미 채용한 직원은 C랭크에서도 네 명 모두 남아야 한다. 관리직 단독 화면의 유료 승급은 `-Readability`의 `StaffFull`에서 확인한다.
- `PickWork`, `PickPractice`, `PickRecording`, `PickLounge`는 한 명 추천, 중복 차단, 뒤로 가기를 검사한다. `NoIdle`에서는 업무를 중단해야 하는 멤버를 자동으로 추천하지 않는다.
- `Single`, `FullTeam`, `Booked`, `Recording`은 장르별 안내와 실제 멤버의 주 세션, 예약 표시를 확인한다. 빈칸의 추천 파트는 정기 녹음 자격 조건이 아니다.
- `SeatChange`, `Work`, `Practice`, `Lounge`에서는 취소와 교체 확정, 예약이나 업무 변경 후 재조회, 체력 갱신 중 버튼 유지, 퍼즐에서 돌아오기 등을 확인한다. 검사 결과는 `unity.log`의 `SEAT PICK PASS`, `RECORDING SEATS PASS`, `STAFF CARDS PASS`, `LIVE SEATS PASS`에서 찾는다.
- 슬롯 위치는 실행 중에만 유지한다. 저장 파일에는 기존 업무와 예약 상태가 남는다. 테스트는 에디터의 메모리 안에서 진행하며 실기기 터치나 네트워크를 측정하지 않는다.

## 아티스트 영입 연출 검사

`./tools/artist-on-harness/Review.ps1 -ScoutUX -Motion`은 Unity 배치 에디터에서 영입 후보를 메모리에 구성하고 화면 크기 6종에서 9개 장면씩 캡처한다. `-Motion`을 붙이면 1280×720, 24fps로 후보 공개 영상 `Scout.mp4`(8초)와 계약 결과 영상 `ScoutUpgrade.mp4`, `ScoutNew.mp4`(각 3초)를 만든다. 실기기 저장이나 서버 재화를 사용하지 않는다.

- `ScoutSleeves`, `ScoutRims`, `ScoutRise`에서는 마지막 카드가 도착한 뒤 1초 간격으로 최초 잠재 등급과 실제 승급만 공개하는지 확인한다. B → A와 A → S는 비교를 위한 고정 후보이며 실제 당첨률과 무관하다.
- `ScoutTurn`, `ScoutResults`, `ScoutRegular`, `ScoutOwned`에서 순서 선택, 뒤집는 중 화면 전환, 공개 건너뛰기, 경매 정산, 일반·고급 계약과 취소, 낮거나 같은 잠재의 재계약 차단, 재진입 시 중복 차감 방지를 확인한다. 각 크기의 `SCOUT UI PASS`는 `summary.txt`에서 확인한다.
- `ScoutUpgrade`에서는 추첨 시 A에서 S로 오른 플럼을 선택해 계약 전 보유 잠재 B와 계약 후 S가 좌우에 뜨는지 검사한다. `ScoutNew`에서는 미보유 네이비를 일반 계약해 NEW 표시와 계약금 차감을 확인한다. 두 경우 모두 화면 회전과 결과 닫기가 계약에 영향을 주지 않는지 검사한다.

## 외주 퍼즐 교체와 보관함 검사

`./tools/artist-on-harness/Review.ps1 -PuzzleUX`는 메모리에서 퍼즐판과 보관함을 구성해 37개 장면을 다섯 크기에서 캡처한다. 결과는 `screens/states.csv`와 같은 폴더의 PNG 185장이다.

- `PuzzleMembers`, `PuzzleEligible`, `PuzzleHold`, `PuzzleExchange`, `PuzzleDone`에서 멤버와 판, 블록의 배지, 길게 누른 동안의 기존 성급, 교체 미리보기와 확정 후 회수 상태를 확인한다.
- `SynergySelect`, `SynergyPreview`에서 같은 색 특수 칸 ×4와 장착 전 미리보기, `SynergyC/B/A/S`에서 최저 성급별 완성 아우라, `SynergyUnion`, `SynergyReward`에서 완성 보너스와 강화 선택을 확인한다.
- `SynergyZones`, `SynergyInspect`, `BoardGradeZones`에서 배치된 블록의 구역 확인, 선택 시의 배수 요약 및 판 좌표 보존을 확인한다. 배치 시연용 윤하람은 잠재 C, 주력 세션 Lv.61로 설정하므로 완화된 장착 조건으로 4성 완성 보너스를 검증한다.
- `PuzzleOverlap`, `PuzzleMoved`, `PuzzleMultiOverlap`에서 겹친 블록 전체 회수 안내, 즉시 재이동, 취소 및 잠긴 블록 보호를 확인한다. 교체 확정 전까지 저장 상태를 변경하지 않는다.
- `LuckS1`, `LuckS4`, `LuckSInfo`에서 S판 완성 시 최저 성급에 따른 운 점수와 보너스 안내를 검사한다.
- `PuzzleFilterStock`, `PuzzleFilterResult`, `PuzzleFilterBag`에서 500개 재고의 성급·크기·효과 복합 필터와 2~5칸 그룹을 검사한다. 1,000개 재고는 연속 스크롤의 블록 ID가 실제 재고와 일치하고 동시에 렌더링되는 카드 수가 제한되는지 확인한다.
- `PuzzleFull`, `PuzzleChoice`, `PuzzleMix`, `PuzzleFit`, `PuzzleAlert`는 공용 보관함을 채운 뒤 홈과 알림함에서 선택창을 연다. 닫거나 화면을 이동해도 블록이 소모되지 않아야 한다.
- `MixSingle`, `MixPair`, `MixFour`는 직접 조합, 두 성급이 나온 일괄 조합, 4성 재추첨 결과를 확인한다. `MixMany`와 `MixTail`은 129개를 43개로 조합한 목록의 처음과 끝이다. 표시 순서와 수량은 실제 지급한 블록과 일치해야 하고 스크롤해도 확인 버튼은 고정된다.
- `PUZZLE RECEIPT PASS`와 `PUZZLE RESULT PASS`에서 중복 확정, 화면 회전, 재료 변경과 결과 표시를 확인한다. `screens/type.tsv`는 조합 결과창의 최종 글자 크기와 줄 수를 기록한다. 자동 수급 중 조합은 결과창을 열지 않는다.
- `unity.log`에서 `PUZZLE UPGRADE PASS`, `PUZZLE DRAG PASS`, `PUZZLE EXCHANGE PASS`, `PUZZLE OVERLAP PASS`, `PUZZLE STORAGE PASS`를 확인한다. 에디터에서 uGUI 포인터 이벤트를 재현한다. 실제 기기 입력이나 사용자 저장 파일은 사용하지 않는다.

## 분당 손익과 잔액 예측 검사

`./tools/artist-on-harness/Review.ps1 -Income`은 로컬 기획사의 실제 화면 15종을 슬롯 검사와 같은 크기 5종으로 그린다. `screens/states.csv`의 75장과 `screens/type.tsv`의 글자 크기 및 줄 수를 확인한다. 비교할 때는 변경 전후의 같은 파일명을 사용한다. 메모리에서만 테스트하며 기기 저장 파일이나 서버를 사용하지 않는다.

- `EarnHome`, `EarnDeficit`에서 보유액과 분당 예상 순수익을 확인한다. 외주에서 연습비와 분당 고정비를 빼고 정기 녹음의 순수익을 한 주기의 분 수로 나누어 더한다. 수동 발매, 공연 보상, 매매와 대출을 포함하지 않는다. 이자는 대출 잔액에 가산된다.
- `EarnPlan`, `EarnSwap`, `EarnRecord`, `EarnWarning`, `EarnPractice`는 즉시 이동, 교체와 다음 녹음 합류의 차이를 확인한다. `EarnBook`, `EarnMove`, `EarnBreak`, `EarnStop`은 확정한 뒤의 실제 변동액, 알림 영역과 터치 통과를 검사한다.
- `EarnLedger`, `EarnDebt`, `EarnLarge`, `EarnLow`는 시설별 비용, 제작비와 입금, 대출 상환, 고액과 잔액 부족을 확인한다. 예측에서는 현재 편성을 복사해 최대 24시간의 정산을 진행한다. 비용이 부족해 작업이 중단되는 시점과 정산 종료 시 잔액이 0원이 되는 시점을 따로 표시한다.
- `unity.log`에서 `INCOME MATH PASS`, `INCOME UI PASS`, `RUNWAY PASS`, `CASH UI PASS`를 확인한다. 녹음실 레벨 3종과 인원수 4종의 실제 정산, 업무 전환 20가지, 예약, 자동 복귀, 급여 지원 종료와 예측 경계를 검사한다. 분당 합계는 반올림 전 값으로 계산해 항목별 표시의 합과 1원 차이가 날 수 있다.

## 휴게실 회복 검사

`./tools/artist-on-harness/Review.ps1 -Recovery`로 세 화면 크기에서 10개 장면씩 캡처한다. 사옥 메인 화면과 집중 모드의 ‘사옥 전체’에서는 멤버별 헤어라인을 따라가는 체력바를 확인한다. 막대의 빈 부분과 채운 부분만 그리며, 별도의 배경이나 숫자, 헤드폰 배지가 없어야 한다. 휴게실 카툰 장면과 시설 상세 화면의 배경에서는 체력바가 하나도 없어야 한다. `screens/slide`에 LV3의 10초 구간을 초당 12장씩 저장한다. 네 명의 실제 체력과 게이지 길이를 매 프레임 대조하고, 휴식을 중단한 멤버의 체력바가 사라지는지 검사한다. 같은 화면 객체로 휴게실 집중 → 사옥 전체 → 시설 상세 → 사옥 메인을 전환하면 남은 세 명의 바가 0개 → 3개 → 0개 → 3개여야 한다.

배경과 다른 인물을 제외하고 같은 카메라와 자세로 멤버를 한 명씩 다시 그린다. `screens/hair.csv`에 실루엣의 첫 픽셀과 막대 아래쪽 사이의 거리, 중심의 좌우 차이를 UI 픽셀로 기록한다. 각 멤버의 머리와 막대가 겹치거나 7픽셀 넘게 떨어지면 검사가 실패한다. `screens/walk`는 소파에서 턴테이블로 다녀오는 18초 구간이고 `screens/zoom`은 사옥 확대와 축소를 반복하는 3초 구간이다. 네 명의 막대가 서로 구분되는지, 배경의 스탠드와 LP에 묻히지 않는지는 캡처를 직접 확인한다.

## 멤버 성장과 복귀 보상

별도 배치 에디터에서 AIBridge로 `MusicTycoon.ArtistOn`의 아래 메서드를 실행한다. `dir`은 캡처용 새 경로다. 크기는 1460×720, 720×1490, 720×900, 1000×720, 820×720, 720×720을 사용한다.

- `ArtistOnApp.CaptureHomeZoom(dir,w,h,pages)`에서 `pages`에 `HQGrowthSummary,HQGrowthDetail,HQGrowthSolo,HQGrowthRoster,HQGrowthGains,HQGrowthPractice,HQGrowthWork,HQGrowthPieces,HQGrowthPair,HQGrowthTrio,HQGrowthDepleted,HQLoungeChoice,HQLoungeFull,HQLoungeRest`를 넘긴다. 20명 목록은 네 원화를 반복한 화면 검사다. 1~4명 복귀, 개인별 지급 합계, 자동 조합 후 조각, 정산 직전과 직후, 2초 뒤 표시 제거 및 중복 수령 방지를 검사한다.
- `ArtistOnApp.CapturePuzzleGrades(dir,w,h)`로 등급별 진행, 잠금, A판, S판과 확대를 확인한다. `ArtistOnApp.CapturePracticePlan(dir,w,h)`로 체력 1의 휴식, 자동 전환, 파트 한도와 취소 후 상태를 확인한다. `Agency.VerifyPracticeForecast()`는 승급 예상 시각 1초 전과 도달 시점의 실제 정산을 대조한다.
- `C2WalkReview.Capture(dir)`는 소파에서 턴테이블까지 왕복하는 네 사람을 같은 시점에서 관찰한다. 결과는 RGB24, 1280×460, 아래에서 위로 기록한 144프레임이다. 24fps와 수직 반전으로 재생한다. 실제 방에서는 `-Recovery`의 `screens/walk`로 체력바와 발 위치를 확인한다.
- 빌드에는 저장소의 네 캐릭터 시트와 머리 위치 데이터가 들어간다. 하람, 세이지, 네이비의 옆모습과 22.5°·45°·67.5° 전환 원화 및 목 연결점은 [walk-profile](../../docs/09-assets/characters/walk-profile)에 보관한다. 원화 작업본에서 다시 구울 때만 `node tools/artist-on-harness/bake-c2-walk.cjs <artist-on-hq-web/Tools 경로> <출력 폴더>`를 사용한다. 스크립트는 아트 작업본의 기존 의존성과 이 원화를 사용한다.

## 풀 세션 정산과 공연 검사

`./tools/artist-on-harness/Review.ps1 -BandRewards`로 발매 전 예상 금액, 신곡 해금, 발라드와 R&B의 4인 공연, 공연 정산, 추가 해금이 없는 발매를 세 가지 크기로 확인한다. `unity.log`의 `BAND COMPARISON PASS`에서 체력 80을 쓴 듀오 두 팀과 비교하고 `BAND UI PASS`에서 네 파트의 재생과 팬 증가를 확인한다.

## 연결과 역할

1. [AIBridge 1.6.1](https://github.com/liyingsong99/AIBridge/tree/c2ca7820d1bb0dcdeda899d7c55240f81b9a5f95)은 Unity 패키지로 설치했다. Unity에서 처음 로드하면 `src/game/.aibridge`에 CLI와 스킬이 생성된다. 현재 Windows의 에디터에서 로컬 C# 실행을 사용한다. 신뢰할 수 있는 코드만 실행한다. 플레이어 자동 삽입, 런타임 브리지, HTTP, LAN 탐색과 Code Index는 꺼져 있다. 설정은 `src/game/ProjectSettings/AIBridgeSettings.asset`에 있다.
2. [Game Studio 0.62.0](../../.agents/GAME-STUDIO.md)의 세 스킬은 Codex가 화면 우선순위, uGUI 입력, 디버깅 증거를 검토할 때 사용한다. Codex에서 이 저장소 또는 `src/game`을 열고 스킬 이름으로 호출한다. 아래 기준 화면 비교는 그중 `unity-debug`의 Python 도구를 직접 실행한다.
3. `Review.ps1`은 전용 Unity 배치 프로세스를 실행한다. CLI로 에디터 상태와 프로세스 ID를 확인한 뒤 기존 `ArtistOnChecks.Run()`과 [화면 검토 코드](../../src/game/Assets/_Project/ArtistOn/Client/ArtistOnUiReview.cs)를 실행하고 콘솔 오류를 확인한다. 마지막에 이 명령이 시작한 프로세스만 종료한다. 초기화가 실패하면 해당 실행의 `unity.log`를 확인한다.
4. Android 로컬 게임은 빌드 시 `ARTIST_ON_LOCAL`로 진입한다. 화면 검토는 기본 Hub의 플레이 모드를 거치지 않고 같은 ArtistOnApp, AgencyWorld, AlbumPlayer와 uGUI를 에디터에서 구성한다. 메모리에서 만든 기획사만 사용한다. 저장소를 연결하지 않으며 실제 세이브를 읽거나 쓰지 않는다. 캐릭터 배치와 집중 시계를 고정하고, 음원은 일시 정지한 채 정해진 샘플 위치를 입력한다.

## 플레이 경로 비교

`TakeDuet`, `TakeLetter`, `TakeLive`는 10fps로 실제 화면의 버튼 동작을 순서대로 호출한다. 경로별 시작 조건과 동작은 `Client/StoryReview.cs`에 있다. 같은 경로의 중간 화면도 세 가지 화면 비율로 기록한다. 영상에는 같은 시간대의 배경음악을 결합하며 효과음과 물리적인 터치 지연은 측정하지 않는다. 페이지 전환 영상은 화면 전환과 관련 로직을 검사하고, 기존 연주 영상은 움직임과 고정 UI를 계속 검사한다.

### 공연과 음원

두 사람을 직접 편성하면 친밀도 0점부터 발매할 수 있다. 발매 직전 친밀도가 10점 이상이면 듀오 보너스와 공연 초대를 받는다. 초대에는 두 사람의 파트와 곡을 저장한다. 결과 화면에서 바로 공연을 보거나 알림함에서 다시 연다. `TakeLive`는 두 파트를 실제 게임이 선택한 구간으로 합성한다. NumPy가 필요하다. 시작 0.9초와 마지막 1.1초는 기존 배경음악이다. 4초 공연은 각각 0.48 배율로 믹싱하고 양끝에 80ms 페이드를 적용한다. `screens/encore.csv`가 곡과 두 파트, 재생 시점을 지정하고 `mix-check.json`은 원본에 대한 파형과 시간 검사 결과다. 이 경로의 사운드트랙이 처음으로 달라질 때 두 파트의 출력이 모두 확인돼야 한다. 기기 재생 지연은 이 시험 범위에 없다.

`-artistEncore` 전용 빌드 옵션은 기존 녹화 앱과 저장소가 다른 `com.musictycoon.game.artistonencore` 앱을 만든다. 게임의 일반 플레이 경로로 구동한다.

## 결과를 읽는 법

| 파일 | 확인할 항목 |
| --- | --- |
| `summary.txt`, `editor.json`, `errors.json`, `unity.log` | 로직 검사, 캡처 수, 곡명 탭 시 정산이 열린 비율, Unity 상태와 오류 |
| `screens/*.png` | 58개 상태를 1460×720, 720×1490, 720×900에서 렌더링해 174장을 남긴다. 파일명 끝에 1460, 720, Mini720을 붙인다. 녹음 변경·예약, 외주 시작, 관리, 방 복귀, 발매 확인, 해금 조건, 두 합주 편성, 집중 모드의 다섯 공간, 조작부 숨기기와 사옥 환경 다섯 장면을 포함한다. |
| `screens/states.csv` | 화면·활성 버튼·텍스트 수와 정산 상태. 가려진 하위 패널까지 포함할 수 있다. 실제 노출 면적이나 터치 가능한 수의 실측값으로 해석하지 않는다. |
| `screens/transitions.csv` | 같은 시작 퍼즐의 대기 60초와 근무 60초 순잔액 변화, C 등급 채용 시도와 차단 수, 정기 녹음 도중 합류·참여자 발매 시 진행 단위, 1인 발매 순수익. 상태 관찰값은 UX 개선 후 달라질 수 있다. |
| `golden.txt` | 기준 화면을 지정한 경우에만 생성된다. 판정 기준과 각 PNG 차이를 기록한다. |

## 바꾸기 전과 후를 비교하기

첫 실행의 `screens` 폴더를 검토한 뒤 그 경로를 지정한다. Python 3과 Pillow가 필요하다. `-Python`으로 해당 환경의 실행 파일을 지정할 수 있다.

```powershell
$root = Join-Path $PWD 'src/game/Library/ArtistOnReview'
$previous = Get-ChildItem -LiteralPath $root -Directory | Sort-Object Name -Descending | Select-Object -First 1
./tools/artist-on-harness/Review.ps1 -Baseline (Join-Path $previous.FullName 'screens')
```

스크린샷 비교는 기존 파일을 덮어쓰지 않는다. Game Studio의 기본 비교 기준은 RGB 최대 채널 차이의 평균 2, 99백분위 24, 채널 차이가 48을 넘는 픽셀의 비율 0.5%다. 차이 감지 또는 비교 실패 시 스크립트가 오류로 종료된다. 의도한 디자인 변경인지 확인한 후 다음 기준을 고른다. 자동 통과는 사용성 승인과 별개다.

**Codex 요청 예시**

> $unity-game-ui와 $unity-ui-ugui로 이번 실행의 Home720, PieceMini720, Release1460을 검토해 줘. 각 화면의 첫 행동, 잃는 비용, 원래 위치로 돌아가는 경로를 확인하고 $unity-debug로 FocusMusic의 정산 상태를 확인해 줘. 코드와 실제 캡처 근거를 분리해서 써 줘.

화면 검토는 지정한 상태에서 실제 버튼 리스너를 호출해 녹음 예약과 취소, 곡 선택, 첫 편성, 외주 시작과 복귀, 집중 모드 전환 등도 검사한다. 정산 수치나 진행률 초기화의 원시 관찰값은 사용자가 변경을 승인한 경우의 처리다. 경고를 취소한 경우와 구별한다.

## 모션과 Android 빌드

FFmpeg가 PATH에 있을 때 `./tools/artist-on-harness/Review.ps1 -Motion`을 실행하면 6초짜리 MP4를 26개 생성한다. 연습실 두 편성은 초당 20장, 집중 모드의 기획실·작업실·두 합주 편성·녹음실·휴게실과 추가 12개 장면은 초당 8장, 사옥의 시간 경과·비·눈과 세 가지 플레이 경로는 초당 10장으로 한 번에 총 1,464프레임이다. RGB 임시 파일에는 약 4.62GB가 필요하며 인코딩 후 정리한다.

연출 시계는 10초부터 시작한다. `FocusIntro`, `FocusLift`, `FocusEnd`는 기본 곡 0초, 57초, 105초부터 각각 6초를 재생한다. `FocusTired`는 `FocusBand`의 편성에 모든 멤버의 체력을 12로 바꾼다. `DIRECTOR PASS`는 세 비율과 두 합주 편성, 녹음실에 대해 48박의 촬영 범위와 전환을 검사한다. 집중 모드의 연습실과 녹음실은 실제 앱에서 초당 30프레임을 목표로 하고 비교 영상은 같은 시점에 초당 8장을 촬영한다.

추가 장면 `FocusBond`와 `FocusDuet`은 멤버 두 명의 친밀도를 각각 30점과 10점으로 설정한다. `BOND PASS`에서 두 사람이 함께 연습한 30초마다 1점, 녹음 완료마다 6점, 휴식 제외와 저장 복원을 검증한다. `FocusHaram`, `FocusSage`, `FocusPlum`, `FocusNavy`는 한 사람씩 휴게실에 배치한다. `FocusBallad`와 `FocusRnb`는 같은 편성에 해금한 1번과 4번 완성곡의 170~176초를 넣는다.

별도 구간이 없는 장면은 기본 곡의 60~66초에 해당하는 재생 위치를 입력하고 같은 구간의 음원을 인코딩할 때 결합한다. 실제 기기에서 재생한 소리를 녹음하지 않는다. `MUSIC_GRID PASS`는 전체 음원 7개의 첫 박과 한 마디 계산을 검사한다. 실제 연주와의 오차, Android의 음향 지연과 프레임, 발열, 화면 회전과 터치는 별도로 확인한다.

`CityMorning`과 `CityDay`는 맑은 아침과 낮, `CityRain`은 비 오는 오후, `CitySnow`는 눈 내리는 밤이다. `CityCycle`은 검토용으로 새벽부터 밤까지를 6초로 압축한다. 실제 게임은 기기 현지 시각과 3시간마다 바뀌는 모의 날씨를 사용한다. 처음 12분 동안 직전 구간과 섞고, 11월부터 2월까지는 눈이 올 수 있다. `SKY PASS`는 2026년 2,920개 구간에서 계절과 전환 경계를 검사한다.

두 실행의 영상 검증에는 Python 3, Pillow, FFmpeg와 FFprobe가 필요하다. 각 실행의 `screens` 상위 폴더를 지정한다.

```powershell
python ./tools/artist-on-harness/verify_motion.py $before $after
```

`motion.csv`에는 영상별 프레임 수, 직전 프레임과 차이가 있는 횟수, 이전 실행의 동일 시점과 차이가 있는 프레임 수가 기록된다. 재생 영역을 730×256으로 줄여 밝기 차이 14 이상인 픽셀이 30개 이상이면 움직임으로 센다. 영상 길이·해상도·프레임 수, 음원 일치 여부, 화면 상태와 경제 결과를 검사한다. 사옥 영상 외에는 장면 정지 여부와 세 비율의 하단 재생 바 또는 연습실 관리 패널도 검사한다. 표정처럼 작은 변화는 확대해서 따로 비교한다.

연주 강도 분석 방법은 [7곡 분석 절차](music/README.md), 별도 테스트 APK와 내부 믹스 검증 방법은 [Android 실기기 절차](android/README.md)에 기록했다. `CHARACTER PASS`는 4명의 동작 범위와 피로 반응을, `SECTION PASS`는 곡별 구간 강도와 기본 곡의 도입·강세·엔딩을 검사한다.

`LIFE PASS`는 4명의 512개 행동 구간과 5개 휴게실 소품을 검사한다. `GENRE PASS`는 완성곡 7개의 장르 매핑을, `BUDGET PASS`는 1시간의 목표 프레임 수와 자동 절전 진입 및 입력 직후의 복귀 기준을 확인한다. [Android에서 20분 또는 30분 비교](android/soak/README.md)는 실제 시간으로 진행한다.

`ArtistOnBuild.Run`의 추가 인수 `-artistReview`는 기존 앱과 구분되는 식별자 `com.musictycoon.game.artistonreview`로 미리보기 APK를 만든다. 빌드 시 사운드를 활성화하고 기존 앱의 로컬 저장소와 분리한다. QA 또는 Dev 옵션과 함께 사용하지 않는다.

## 녹음실 C안 검증

하람이 녹음실에 배정된 동안에는 다른 참여자의 진행과 보상을 유지하면서 보컬 테이크를 보여준다. LV1은 혼자 녹음하고 LV2와 LV3의 엔지니어는 시설 연출이다. 직원 고용 상태에는 영향을 주지 않는다. 하람이 빠지면 원래의 빈방 또는 악기 세션으로 전환된다. 사옥 전경과 세이브 형식은 유지한다.

기준 시점은 기존 녹음실, 레벨별 고정 원화, 하람 보컬, 엔지니어 조작 순서다. 같은 브랜치에서 다시 찍을 때는 새 출력 디렉터리를 지정한다. 하네스가 실행한 전용 Unity 에디터만 대상으로 한다. 해당 프로젝트가 다른 곳에서 열려 있으면 별도 체크아웃에서 진행한다.

```powershell
$game = (Resolve-Path src/game).Path
$run = Join-Path $game ('Library/Recording-' + (Get-Date -Format yyyyMMdd-HHmmss))
New-Item -ItemType Directory -Path $run | Out-Null
$editor = Start-Process -FilePath $env:UNITY_EDITOR -WindowStyle Hidden -PassThru -ArgumentList @(
    '-batchmode','-projectPath',('"' + $game + '"'),'-buildTarget','Android',
    '-artistRooms','-artistFacilities','-logFile',('"' + $run + '/unity.log"'))
# 에디터 초기화 후 AIBridgeCLI.exe가 준비되면 실행한다.
./tools/artist-on-harness/ReviewRecording.ps1 -EditorPid $editor.Id -OutputRoot $run -Integration
```

전용 배치 에디터의 프로젝트 로컬 AIBridge에서만 실행한다. 검사가 끝나면 같은 PID인지 확인하고 UnityEditor.EditorApplication.Exit(0)으로 종료한다. 이 캡처는 실제 게임의 AgencyWorld와 AlbumPlayer를 메모리 내 테스트 편성으로 초기화한다. UI를 숨긴 녹음실 표면의 RGB24를 위에서 아래 순서로 저장한다. 레벨당 5초, 24fps, 1280×720이다. 세 레벨은 모두 기본 곡 60~65초를 사용한다. 1회 실행당 원시 프레임에 약 1GB가 필요하다. 비교 영상은 무음이며 실기기 성능 측정에 사용하지 않는다.

```powershell
$h = 'tools/artist-on-harness'
# $previous는 바로 앞 단계의 캡처 경로다. NumPy, Pillow, FFmpeg 및 ffprobe가 필요하다.
python -B "$h/verify_recording.py" $run --part engineer --before $previous
python -B "$h/verify_booth_poses.py" $run
python -B "$h/compare_recording.py" $previous $run "$run/compare" --part engineer
```

- `baseline`은 이전 방 자체의 검사이므로 `--before`를 생략한다. 창문의 비도 마스킹하지 않아 구버전의 검출 결과는 실패로 기록된다. 다음 단계는 `room`, `vocal`, `engineer` 순서다. `compare_recording.py`의 `final`은 처음과 마지막의 종합 비교다.
- 연속 세 프레임에서 양 끝의 최대 RGB 채널 차이가 3 이하이고 가운데가 양쪽보다 12 이상 달라졌을 때, 11×11 범위에서 4 이상 변한 픽셀이 9개 이하면 고립된 튐으로 센다. 합성 단일 플래시를 대조군으로 사용한다.
- 얼굴 검사는 원화, 가로, 소형 크기에서 눈과 입을 각각 바꾸고 윤곽과 잔상을 비교한다. 엔지니어 검사는 몸 전체와 분리해 손끝과 페이더의 수직 이동을 추적하고 옆 버튼, 테두리, 인접 페이더의 변화도 검사한다.
- `-Integration`은 기존 시설 UI 42장과 상태표도 캡처한다. 별도 룸 테스트가 같은 레벨에서 6개 편성, 하람이 빠지는 3번의 첫 프레임, 3개 화면 크기를 확인한다. 정지 이미지와 실제 저장·보상 처리는 별도 검사다.

## Studio 주간 트렌드

`./tools/artist-on-harness/Review.ps1 -Weekly`는 실제 저장 파일과 서버를 사용하지 않고 Studio UI에 메모리 데이터를 주입한다. 16개 장면과 화면 크기 5종의 조합 80장이 남는다. `screens/states.csv`와 `type.tsv`를 함께 확인한다.

- 관리 메뉴, 프로필, 앨범에서 주간 트렌드 진입과 복귀를 검사한다. 우편함에 주간 보상 버튼이 없어야 한다.
- 연결 선택, 지난주 활동 비중, 무료 기간 종료, 소장 유지, 구매 취소, 미공개 상태를 확인한다.
- LP와 보유량에 uGUI 포인터 입력을 보낸다. 모달 입력 차단, 닫기와 뒤로 가기, 잔액 및 선택 유지, 부족 시 교환 차단을 확인한다. `WEEKLY VINYL PASS`가 15건이어야 한다.
- 홈의 신규 무료곡 표시, 장르 비중, 스크롤 하단 목록, 재생·일시정지 화면, 재생 위치 탐색 및 자금 부족 표시를 함께 검토한다. `WEEKLY PLAYBACK PASS`가 10건이어야 한다.
- `STUDIO PLAYS PASS`와 `STUDIO LISTENING PASS`는 제작과 공연, 재생 샘플 기준 시간 및 저장 복원 검증이다. 실제 오디오 장치 검증은 별도다.
- 네트워크 검증은 격리된 테스트 서버로 진행한다. 연결된 Studio에서 감상 후 새로고침해 서버의 studio_listening과 studio_listener를 확인한다. 이전 전송 값을 반복해도 합계가 늘지 않아야 한다. 운영 계정의 우편이나 재화를 테스트로 사용하지 않는다.
