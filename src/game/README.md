# game

Unity 6 · Android (IL2CPP · ARM64) · 패키지명 `com.musictycoon.game`

뼈대 🟩 안세영. 폴더 주인은 [../README.md](../README.md) 6장.

- 코드와 에셋은 `Assets/_Project/` 아래에 둔다
- 씬은 `Boot` · `Login` (🟦), `Hub` (🟩) 3개만 둔다. 다른 화면은 프리팹으로 만든다
- 음원 · 영상 · 그림은 Git LFS로 올린다 (`.gitattributes` 🟩)

## ARTIST ON 로그인 타이틀

로그인 선택 화면은 [타이틀 PNG](Assets/_Project/Features/Account/Resources/ArtistOnTitle.png) 한 장에서 로고·부제목과 작곡실을 나누어 그린다. 가로는 왼쪽에 로고와 로그인 버튼을, 세로는 위에서부터 로고, 작곡실, 로그인 버튼을 배치한다. 원화 크기나 구도가 바뀌면 [LoginTitle.cs](Assets/_Project/Features/Account/LoginTitle.cs)의 원본 픽셀 영역도 함께 확인한다.

Android에서 기존 게임 계정을 유지한 채 첫 화면을 확인하려면 `MusicTycoon.Editor.AndroidBuild.BuildGuestQA`에 `-guestVariant title`을 지정한다. 결과물은 `Builds/MusicTycoon-title-qa.apk`이고 패키지는 `com.musictycoon.game.titleqa`다. 세로와 양쪽 가로에서 부제목, 기기 카메라 여백, 게스트 및 Google 버튼, 연결 실패 후 재시도를 확인한다. Google 계정 인증은 OAuth에 등록한 패키지와 서명으로 별도 검증한다.

## Hub 실행

Unity Hub에서 `src/game`을 연다. 기준 에디터는 `6000.6.11f1`이며 Android Build Support, SDK/NDK, OpenJDK가 필요하다. `Assets/_Project/Scenes/Hub.unity`를 열고 Play를 누른다. 게스트로 시작해 기획사를 만들면 전경이 열린다. 다음 실행에서는 저장된 게스트로 이어서 접속한다. 건물 안의 방이나 방 이름을 누르면 실내로 들어간다. 실내에서는 다른 방으로 바로 이동하거나 전경으로 돌아갈 수 있다.

| 층 | 왼쪽 방 | 오른쪽 방 |
| --- | --- | --- |
| 2층 | 녹음실 · Studio | 기획실 · Office |
| 1층 | 대기실 · Lounge | 연습실 · Practice |

### 첫 발매 튜토리얼 (FR-017)

새 기획사를 만들면 하람이 첫 곡을 발매할 때까지 일곱 단계로 안내한다. 진행 중에는 강조된 목표와 **건너뛰기**만 누를 수 있다. 미리보기에는 안내가 뜨지 않는다.

| 단계 | 안내 | 확인할 동작 |
| --- | --- | --- |
| 1 | 기획실 | 허브 건물에서 기획실을 직접 누른다. |
| 2 | 첫 영입 | **영입**을 누르고 하람의 시작 실력을 골라 무료 영입한다. 확정 전에는 다시 굴리거나 이전 카드를 고를 수 있다. |
| 3 | 녹음실 | **녹음실로** 이동해 **곡 제작**을 누른다. |
| 4 | 장르와 배치 | 장르를 고르고 보컬 슬롯에 하람을 넣는다. 장르·슬롯·멤버를 고르는 동안은 모두 4단계다. |
| 5 | 제작 | 하람이 배치되면 **제작**을 누른다. 첫 제작은 무료이고 10초가 걸린다. |
| 6 | 대기 | 남은 시간을 확인한다. 서버가 완료를 확인할 때까지 발매할 수 없다. |
| 7 | 발매와 결과 | **발매**를 누르고 수익과 잔액을 확인한 뒤 **안내 마치기**를 누른다. |

- `Features/Tutorial/FirstReleaseTutorial`은 기획사 생성이나 로그인 후 [튜토리얼 API](../../docs/06-api/api-spec.md)로 진행 상태를 읽는다. 서버에서 확정한 영입, 제작, 발매가 복구 기준이다. 저장 전의 장르 선택과 슬롯 편성은 다시 선택한다.
- `ProductionEvents.Started`와 `Released`를 구독한다. 수익은 발매 응답에서 읽는다. 제작 화면을 수정하거나 추가 발매·지급을 요청하지 않는다.
- 제작 화면이 `ProductionScreen.GuideGenre` · `GuideVocalSlot` · `GuideArtist` · `GuideClock` · `GuidePrimary`로 목표를 알려 주고 `StudioGuide`가 현재 목표를 고른다. 4~7단계 번호는 실제 목표와 제작 상태에 맞춰 표시한다. 특히 `GuidePrimary`는 녹음 전에는 제작, 녹음 완료 후에는 발매 버튼이다.

로컬 API와 빈 기획사를 만들 수 있는 개발 DB를 사용한다. 아래 명령은 새 게스트 두 명으로 검사한다. 종료 시 에디터의 로그인 설정을 복원하므로 `-quit`은 생략한다. 화면을 저장하려면 `-nographics`를 빼고 `-smokeScreens <절대경로>`를 추가한다.

- **완료 경로**에서 단계 번호와 진행률, 안내 문구, 강조 위치와 터치 차단을 확인한다. 하람을 발라드의 보컬로 배치해 한 곡을 발매하고 수익 180, 잔액 780과 재로그인 후 `COMPLETED`를 확인한다.
- **건너뛰기 경로**에서 안내만 종료하고 재로그인 후 `SKIPPED`와 잔액 600을 확인한다. 하람을 실제로 무료 영입한 뒤 제작 계획 API에서 첫 곡의 비용 0과 시간 10초를 확인한다. 이 계정에서는 제작을 시작하지 않는다.

```powershell
Unity -batchmode -nographics -projectPath src/game -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run -smokeServer http://127.0.0.1:18080/
```

**첫 안내 복귀 검증**은 `-smokeGuideRecovery`로 실행한다. 기획실 안내가 도착했을 때 녹음실이 이미 열린 상태를 재현한다. ‘뒤로’와 ‘건너뛰기’는 누를 수 있고 ‘곡 제작’은 차단돼야 한다. ‘뒤로’를 누른 다음 건물에서 기획실을 직접 선택해 첫 발매까지 진행한다. `-smokeReleaseTiming`과 함께 실행할 수 있다.

**첫 발매 시간차 검증**은 위 명령에 `-smokeReleaseTiming`을 추가한다. 에디터에서만 녹음 타이머를 먼저 0초로 만든다. 서버에 시간이 남아 있으면 발매 버튼이 열리지 않고 안내 6단계에서 남은 시간이 복원돼야 한다. 그 뒤 실제 버튼을 한 번 눌러 발매 수익 180, 잔액 780과 재접속을 확인한다.

실기기에서는 `MusicTycoon.Editor.AndroidBuild.BuildGuestQA` 실행 시 `-guestVariant tutorial` 또는 `-guestVariant skip`을 붙여 완료와 건너뛰기를 별도 패키지로 검증한다. 각 패키지는 기존 앱과 별도 저장소를 사용한다. API가 PC의 18080에서 실행되면 마지막 빌드와 설치 뒤 `adb reverse tcp:8080 tcp:18080`으로 연결한다.

#**네 파트 제작 검증**은 `MUSIC_TYCOON_DEV_FIXTURES=true`인 서버에서 위 명령에 `-smokeStudio`를 붙인다. 테스트 밴드로 빈 판 → 멤버 고르기 → 추천 배치 → 장르 바꾸기 → 녹음 → 취소 → 다시 녹음 → 발매 → 첫 곡 해금까지 확인한다.

## 방별 테스트 배경과 시설 레벨

전경과 방 그림은 2층 4실 동선 검증용 테스트 에셋이다. [기존 원화](https://app.notion.com/p/4285a8be18fd81e683c6d5f349363ce5)의 건물·연습실·녹음실을 사용하며 기획실과 대기실은 건물 그림에서 추출했다. 각 방의 `RoomBackground` 에셋은 `Assets/_Project/Art/Hub/Resources/Hub/Rooms/`에 있다.

1. 방 에셋의 `Base Artwork`에 기본 실내 이미지를 넣는다.
2. 상위 레벨 그림이 준비되면 `Upgrades`에 적용을 시작할 레벨과 `Artwork`를 등록한다. 건물 전경에서도 외형이 바뀌는 방은 해당 방 영역에 맞춘 투명 `Overview Overlay`를 함께 넣는다.
3. 시설 데이터를 받은 뒤 Unity 메인 스레드에서 `HubFacilityLevels.SetLevel(HubRoomId.Studio, level)`처럼 갱신한다. 실내 그림과 전경 오버레이는 각각 현재 레벨 이하에서 가장 높은 등록 레벨을 사용한다. 기본 전경은 건물 원화를 사용한다.

시설 개선의 비용과 효과는 서버가 처리한다. 기획실은 보유 정원, 연습실은 좌석·훈련 효율, 녹음실은 부스·제작 시간에 영향을 준다. 화면에 새 세션을 연결할 때 기존 시설 상태는 `HubFacilityLevels.Clear()`로 비운다.

### 방 상세 화면 점검 (SCR-021 · 022 · 023 · 029)

건물에서 방을 직접 누른다. 방 안에서는 말풍선과 그 아래의 사물, 하단 버튼으로 같은 기능에 진입할 수 있다. 기능 화면을 닫으면 직전 방의 데이터를 다시 읽는다.

- 기획실은 첫 멤버가 없으면 무료 영입으로, 있으면 일반 영입으로 연결한다. 정원이 가득 차도 후보는 볼 수 있다.
- 녹음실은 녹음 상태에 따라 **곡 제작 → 녹음 보기 → 발매하기**로 바뀐다. 부스 사용량에는 파트 납품도 포함한다.
- 연습실은 조회가 성공했고 진행 중인 훈련이 0건일 때만 **진행 중인 훈련이 없어요**를 표시한다. 훈련 목록에서 먼저 끝나는 멤버를 눌러 해당 멤버가 선택되는지 확인한다.
- 개발용 테스트 밴드에서 쉬는 하람과 플럼은 연습실과 대기실에서 걷는다. 둘 중 한 명을 훈련에 배정하면 연습실에서 그 멤버에게만 음표가 나타나고 다른 한 명은 계속 걷는다. 훈련 중인 멤버는 대기실에서 걷지 않는다.

### 연습실 훈련과 시설 개선 (FR-004 · FR-002)

1. 연습실에서 **훈련 배정**을 열고 대기 중인 멤버와 세션을 고른다. **훈련 시작**을 누르면 비용·남을 재화·시간이 표시된다. **취소**하면 차감 없이 선택을 유지한다.
2. **훈련 확정**을 누르면 즉시 버튼이 잠긴다. 훈련은 중도 취소할 수 없고 5분 후 자동으로 완료된다. 빈 좌석과 다른 대기 멤버가 모두 있으면 다음 멤버를 선택한다. 자리가 다 찼거나 대기 멤버가 없으면 방금 배정한 멤버와 세션을 유지한다.
3. 연습실에서 진행 카드를 누르면 해당 멤버와 훈련 세션을 볼 수 있다. 진행 중에는 세션을 변경할 수 없다. **훈련 기록**에서 최근 완료한 4건의 경험치와 승급 결과를 확인한다. 첫 훈련을 완료하기 전에도 빈 기록을 열고 닫을 수 있다.
4. 훈련 화면에서 **뒤로**를 눌러 연습실로 돌아간 다음 **시설 개선**을 연다. 기획실·연습실·녹음실에서는 들어온 방이, 허브의 **기획사 카드**에서는 기획실이 선택된다. 대기실에는 시설 개선 버튼이 없다. 가로 화면에서는 기획사 레벨을 눌러 경험치 안내를 볼 수 있다.
5. 카드에서 현재 효과와 다음 효과, 비용과 필요 레벨을 비교한다. 바뀌지 않는 값은 **그대로**로 표시한다. 훈련이 진행 중이면 연습실만 훈련 종료를 기다려야 한다. 기획실과 녹음실은 레벨·재화 조건을 충족하면 개선할 수 있다. 녹음실의 시간 단축 효과는 다음 제작부터 적용한다.

로그인과 앱 복귀 시 서버에서 방 레벨을 읽고 개선 직후 다시 반영한다. 상위 레벨 그림이 비어 있는 방은 등록된 기존 그림을 유지한다.

**자동 검사**는 전용 로컬 서버에서 `MUSIC_TYCOON_DEV_FIXTURES=true`를 설정한 뒤 아래 명령으로 실행한다. 새 게스트의 빈 연습실과 테스트 밴드 6명의 빈 기록을 확인한다. 하람의 드럼 훈련을 취소한 뒤 확정하고, 세이지에게 피아노 훈련을 배정한다. 확인 버튼의 즉시 잠금, 좌석에 따른 자동 선택, 진행 카드 진입과 재접속을 검증한다. 취소 후 600, 확정 후 550과 500, 재접속 후 500이 서버와 HUD에서 일치해야 한다. 실행 중 Play Mode가 필요하므로 `-quit`은 붙이지 않는다. 화면을 저장하려면 `-nographics`를 빼고 `-smokeScreens <절대경로>`를 추가한다.

```sh
Unity -batchmode -nographics -projectPath src/game -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run -smokeTraining -smokeServer http://127.0.0.1:18081/
```

자동 검사의 기획사는 Lv.1이라 세 시설 모두 개선 조건에 미달한다. 각 진입 경로의 선택 카드와 잠긴 버튼을 확인하고, 훈련 전·훈련 중·재접속 후에 서버의 `trainingBlocked`와 화면 사유를 비교한다. 훈련 중인 연습실에만 훈련 종료 안내가 나타나고, 나머지 두 방에는 필요 레벨과 비용이 표시돼야 한다.

**실기기 개선 검사**는 별도 테스트 계정에서 진행한다. 기획사 Lv.3, 세 시설 Lv.1, 훈련 배정 후 잔액 1,600을 기준으로 한다.

1. 연습실만 훈련으로 잠기고 기획실과 녹음실의 개선 버튼은 눌리는지 확인한다. 기획실의 확인창에서 비용 600과 정원 3명 → 4명을 확인한 뒤 **취소**한다. 잔액 1,600과 기획실 Lv.1이 유지돼야 한다.
2. 다시 열어 **개선하기**를 연속으로 눌러도 한 번만 차감되는지 확인한다. 기획실 Lv.2, 정원 4명, 잔액 1,000이어야 한다.
3. 녹음실 Lv.2 개선 비용 1,000을 확인하고 확정한다. 녹음 부스는 1개로 유지되고 제작 시간은 기존의 80%가 된다. 재접속 후 기획실·녹음실 Lv.2, 연습실 Lv.1, 잔액 0이 유지되는지 확인한다.

Android에서는 `MusicTycoon.Editor.AndroidBuild.BuildGuestQA`에 `-guestVariant training`을 넘겨 `Builds/MusicTycoon-training-qa.apk`를 만든다. 별도 패키지 `com.musictycoon.game.trainingqa`로 설치하고 테스트 서버가 18081 포트에서 실행 중이면 `adb reverse tcp:8080 tcp:18081`로 연결한다.

### 대기실 일감과 아티스트 명단 (FR-016)

1. 대기실에서 **명단**을 열면 멤버의 잠재력 등급, 상태와 남은 시간, 6개 세션의 실력과 다음 랭크까지의 진척도를 볼 수 있다. 대기 중인 멤버를 선택해 **훈련 보내기**나 **일감 배정**을 누르면 해당 멤버가 선택된 채로 열린다. 멤버가 없으면 **영입하기**로 첫 영입에 들어간다.
2. 대기실의 **일감 보내기**로 바로 열어도 된다. 멤버와 세션을 고른 뒤 일감 한 줄을 누른다. 알바는 공통이며 파트 납품은 입문, 행사 대타는 실무, 상위 납품은 숙련부터 열린다. 녹음 부스가 모두 사용 중이어도 알바와 행사 대타는 가능하다.
3. 하단에서 멤버·일감·보수·시간과 취소 불가 안내를 확인한다. **일 보내기**를 누르면 확인창 없이 즉시 배정하며 중도 취소할 수 없다. 배정 후에는 다음 대기 멤버가 선택되고 일감 선택이 초기화된다. 명단에서 진입했다면 **뒤로**로 명단에 돌아간다.
4. 서버가 종료 시각에 한 번만 정산한다. **정산 기록**에서 최근 6건의 실제 보상과 승급을 확인한다.

전용 로컬 서버에서 `MUSIC_TYCOON_DEV_FIXTURES=true`를 설정하고 아래 명령을 실행한다. 빈 대기실·명단·일감 화면의 첫 영입 연결, 명단에서 훈련과 일감으로 이동할 때 선택 유지, 빈 정산 기록, 세션 자격과 즉시 입력 잠금을 검사한다. 하람의 보컬 파트 납품, 세이지의 피아노 행사 대타, 네이비의 알바를 연속 배정한 뒤 재접속한다. 진행 중 3건, 사용 부스 1개, 예정 보수 합계 490, 정산 전 잔액 600이어야 한다. 화면을 저장하려면 `-nographics`를 빼고 `-smokeScreens <절대경로>`를 추가한다.

```powershell
Unity -batchmode -nographics -projectPath src/game -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run -smokeGigs -smokeServer http://127.0.0.1:18082/
```

Android는 `MusicTycoon.Editor.AndroidBuild.BuildGuestQA`에 `-guestVariant gig`를 넘겨 `Builds/MusicTycoon-gig-qa.apk`를 만든다. 별도 패키지 `com.musictycoon.game.gigqa`의 게스트는 다시 설치해도 유지된다. API가 PC의 18082에서 실행 중이면 설치 후 Unity SDK의 `adb reverse tcp:8080 tcp:18082`로 연결한다.

### HUD와 기능 화면 연결

공용 로그인과 토큰 갱신 시 `GameSession`이 `HubReadClient.BindSession`을 호출한다. 기획사가 준비되면 공용 `ApiClient`로 HUD를 읽는다. 새 기획사의 초기값은 재화 600, 미수령 우편 0건, 읽지 않은 알림 0건이다. 앱 복귀, 홈 이동, 제작 시작·발매 시와 15초마다 갱신한다. 아직 받지 못한 값은 대시로 표시한다. 로그아웃하면 화면과 시설 레벨, HUD를 초기화하고 로그인 선택 화면에 머문다.

기획실의 **영입**에서 첫 아티스트를 무료로 영입한다. 녹음실의 **곡 제작**에서 장르·세션을 편성해 제작하고 직접 발매한다. HUD **설정**에서 음반 진열장을 열거나 전경의 **진열장**으로 바로 들어간다. 뒤로 가면 이전 화면이나 원래 방으로 돌아온다. HUD의 **뒤로**는 한 번에 한 화면씩 닫는다.

### 첫 무료 영입과 1인 발매

1. 일반 게스트로 기획사를 만들고 **기획실 → 영입**을 연다. 첫 후보 하람은 잠재력 A, 보컬 실무 120, 초기 경험치 합계 210으로 시작한다.
2. **다시 굴리기**를 최대 3번 누른다. 보컬을 제외한 5개 세션에 90을 새로 배분한다. 앱을 다시 열어도 서버에 저장된 결과와 남은 횟수를 그대로 확인할 수 있다.
3. 선택한 결과는 다시 굴려도 바뀌지 않는다. 결과 카드를 고른 뒤 **N번으로 영입 · 무료**를 누르면 즉시 영입하고 잔액 600을 유지한다. 0.5초 뒤 **녹음실로** 버튼이 활성화된다.
4. **녹음실로 → 곡 제작**에서 발라드 보컬 한 칸에 하람을 배치한다. 첫 제작은 무료이고 10초가 걸린다. 직접 발매해 평점 18, 수익 180, 잔액 780을 확인한다. 첫 곡 해금에는 네 세션과 평점·매출 조건을 모두 충족해야 한다.

### 아티스트 초상 확인

첫 영입·일반 영입·훈련·일감은 `MusicTycoon.Core.UI.Portraits.Find(이름)`으로 확정 일러스트를 조회한다. 하람과 윤하람은 같은 그림을 쓴다. 미등록 이름이나 리소스 누락 시 `null`을 반환하며 화면에는 실루엣을 표시한다.

- 첫 영입에서 하람을 확인하고 일반 영입에서 세이지·플럼·네이비의 이름과 초상을 대조한다.
- 개발 밴드의 훈련·일감·명단에서 루미와 모리는 실루엣으로 표시된다. 초상이나 실루엣 중앙을 눌러 해당 멤버가 선택되는지 확인한다.

### 일반 유료 영입

1. [하람](../../docs/09-assets/characters/confirmed/haram/illustration.png) 영입 후 **일반 영입**을 누르거나 **기획실 → 영입**으로 들어간다. 첫 후보는 [세이지·플럼·네이비](../../docs/09-assets/characters/confirmed/README.md)다. 미리보기에서는 조회 전용 화면을 사용한다.
2. 세션을 선택하면 해당 세션이 특기인 후보를 먼저 표시한다. 카드로 후보를 고르고 **영입하기**를 누르면 여섯 세션, 명단과 잔액 변화를 확인할 수 있다. 계약 창에서 **영입하기**를 눌러야 재화와 명단이 바뀐다. 이미 영입한 카드는 다음 교체까지 남는다.
3. **명단**에서 소속 멤버와 정원을 확인한다. 경매 예약을 포함해 정원이 차면 계약과 유료 교체가 잠긴다. **세션 보기**는 비용 없이 실력을 확인하는 기능이다.
4. 30분이 지나면 후보를 무료로 교체한다. **지금 교체**는 확인 후 50을 쓴다. 금액이 바뀌면 새 금액을 확인하고, 후보가 만료되면 새 목록을 읽는다. 응답을 받지 못한 경우 **후보 다시 확인**으로 현재 상태를 확인한다.

테스트 서버에서 새 게스트로 재굴림·선택 유지, 무료 영입, 계약과 교체의 취소·확정, 즉시 입력 잠금, 재접속 후 잔액과 멤버를 확인한다. 첫 발매 안내 7단계는 기본 스모크로 별도 검증한다.

```sh
Unity -batchmode -projectPath src/game -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run -smokeRecruit -smokeServer http://127.0.0.1:18081/
```

| 조회 경로 | 표시 내용 |
| --- | --- |
| `GET /api/v1/hub/hud` | 기획사의 사용 가능 재화, 미수령 우편 수, 안 읽은 알림 수 |
| `GET /api/v1/hub/recruit-candidates` | 기획사에 열린 영입 후보, 계약금, 필요 레벨 |
| `GET /api/v1/hub/production-genres` | 공개 장르 목록과 장르별 슬롯 순서 |

기본 경로는 아래의 공용 개발 서버(8080)다. 별도로 [허브 시연 서버](../../tools/hub-preview/)만 사용할 경우 개발 빌드의 로그인 화면에서 버전 글자를 5번 누르고 **로그인 없이 보기**를 선택한다. 이때만 18786 포트로 접속해 테스트 재화와 조회용 `ProductionPreview`를 표시한다. HUD의 **로그인**을 누르면 공용 로그인 화면으로 돌아온다.

### 두 계정 스토브리그 경매 (FR-012)

허브의 **FA 경매**에서 다음 출품 세 명과 시작가를 확인한다. 닫힌 시간에는 다음 개장까지 남은 시간을 표시한다. 직전 회차가 있으면 **지난 결과 보기**와 **다음 출품**으로 전환한다. 기본 개장 시각은 한국 시간 0시·9시·14시·19시이며, 기본 진행 시간은 10분이다.

1. 첫 무료 영입 전에는 출품을 둘러볼 수 있다. 개장 중 **영입하러 가기**에서 하람을 영입한 뒤 **뒤로**를 눌러 경매에 돌아온다.
2. 출품을 고르고 확인창에서 입찰가와 남을 재화를 확인한다. 첫 입찰은 시작가부터, 이후에는 현재가의 5%를 올림한 금액과 50 중 더 큰 값 이상을 올린다. **닫기**는 입찰을 보내지 않는다. **입찰하기**를 누르면 전송 중 추가 입력이 잠긴다. 가격이 바뀌면 새 금액을 확인하고 직접 다시 눌러야 한다.
3. 최고 입찰 중에는 한 자리가 예약되고 다른 출품에는 입찰할 수 없다. **묶인 재화**를 눌러 예약을 확인한다. **내 입찰 보기**에서 금액을 더 올리면 기존 입찰과의 차액만 추가로 묶인다.

**한 계정 자동 검사**

격리된 로컬 QA 서버에서 실행한다. 별도의 테스트 밴드는 필요 없다. 미개장 시 출품 세 명과 입찰 잠금, 직전 회차가 있으면 결과 전환을 검사하고 종료한다. 입찰까지 확인하려면 개장 중인 회차에 시작가 500의 미입찰 B등급 출품이 한 명 이상 있어야 한다. 검사 중 다른 계정이 같은 출품에 입찰하지 않도록 한다. 하람 무료 영입 후 금액 조정과 닫기, 500 입찰, 550 재입찰을 순서대로 확인한다. 재접속 후 잔액 50, 묶인 재화 550, 예약 한 자리와 서버의 입찰 변경 횟수를 비교한다.

```powershell
Unity -batchmode -projectPath src/game -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run -smokeAuction -smokeServer http://127.0.0.1:18083/ -smokeScreens C:/Temp/auction-qa
```

**두 계정 수동 검사**

1. `MusicTycoon.Editor.AndroidBuild.BuildGuestQA -guestVariant auction`으로 `Builds/MusicTycoon-auction-qa.apk`를 만든다. 패키지는 `com.musictycoon.game.auctionqa`이다. QA 앱과 별도 게스트로 같은 서버에 접속해 기획사 A·B에서 각각 하람을 무료 영입한다. 두 계정 모두 잔액 600과 영입 여유 한 자리 이상을 확인한다.
2. B는 미입찰 B등급의 확인창을 열어 둔다. A가 500에 입찰한 뒤 B의 화면에 가격 변경과 새 최소가 550이 표시되는지 확인한다. B가 직접 550을 확정하기 전에는 재화와 최고 입찰자가 바뀌지 않아야 한다.
3. B가 550으로 상회하면 A의 예약이 풀린다. A가 반환 우편에서 500을 받고 600으로 다시 입찰한다. B가 550을 돌려받은 뒤 우편함에서도 중복 수령할 수 없는지 확인한다. 마감 후 A에게만 낙찰자 한 명이 추가되고 B의 잔액은 600이어야 한다.

### 일반 우편과 아이템 수령 (FR-007 · SCR-018)

HUD의 **우편** 또는 복귀 요약의 **우편 도착 → 받기**에서 우편함을 연다. 가로에서는 오른쪽 패널, 세로에서는 상단 여백 아래의 패널이다. **닫기**, 패널 바깥 터치, Android 뒤로 가기로 원래 화면에 돌아간다. 미수령 우편 다음에 기한 내 받은 최근 30건을 표시한다. **모두 받기**는 경매 반환금도 포함한다. 경매에서 먼저 받으면 우편함에 **받음**으로 표시된다. **보유 아이템**에서 수량을 확인하며 아이템 사용 효과는 후속 범위다.

**Unity 검증**은 기획사와 아이템을 새로 만들고 실제 운영자 API로 지급·회수한다. 격리된 로컬 서버를 사용한다. 에디터 프로세스의 환경 변수 `MUSIC_TYCOON_MAIL_QA_PASSWORD`에 해당 서버의 로컬 운영자 암호를 설정한다. 아래 예시는 API 포트가 18084인 경우다.

```powershell
Unity -batchmode -projectPath src/game -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run -smokeMail -smokeServer http://127.0.0.1:18084/ -smokeScreens C:/Temp/mail-qa
```

**Android 검증**은 `MusicTycoon.Editor.AndroidBuild.BuildGuestQA -guestVariant mail`로 별도 패키지 `com.musictycoon.game.mailqa`와 `Builds/MusicTycoon-mail-qa.apk`를 만든다. USB 테스트 시 빌드가 끝난 뒤 Unity SDK의 adb로 `adb reverse tcp:8080 tcp:18084`를 연결한다.

1. 새 기획사에서 빈 우편함을 확인한다. 하람 영입 후 500을 입찰하고 다른 계정에서 550을 입찰한다.
2. 같은 아이템 3개, 재화 120, 같은 아이템 2개를 차례로 지급한다. 재접속하면 반환금과 합쳐 미수령 4건이다.
3. 최신 아이템 2개를 개별 수령하고 나머지를 모두 받는다. 시작 잔액 600 기준으로 최종 잔액은 720, 보유량은 5개다. 경매 화면에서도 미수령 반환금이 사라져야 한다.
4. 운영자가 1개를 회수한 뒤 앱을 다시 실행한다. 보유량 4개와 잔액 720이 유지되고, 받은 우편으로 추가 지급되지 않아야 한다.

### 앱 안 알림과 알림함 (FR-018 · SCR-017)

HUD의 **알림**에서 최신순 30건을 확인하고 아래로 스크롤하면 이전 기록을 자동으로 불러온다. 목록을 열어도 읽음 수는 바뀌지 않는다. 한 건을 누르면 읽음 처리 후 제작·훈련·일감·경매 화면으로 이동한다. 이동 대상이 없으면 해당 알림만 읽는다. **모두 읽음**은 다음 페이지를 포함하며 경매 반환금과 우편 수령 상태에는 영향을 주지 않는다.

로그인 후 처음 받은 목록은 기존 기록으로 둔다. 앱을 사용하는 동안 5초마다 최신 목록을 조회하며 새 알림을 3초 동안 표시한다. 알림함에서 연 화면은 뒤로 가면 알림함으로 돌아간다. 토스트를 눌러 이동했다면 직전에 보던 화면으로 돌아간다. 같은 화면에서 같은 목적지의 토스트를 눌러도 화면이 중복으로 열리지 않는다. 튜토리얼과 같은 전체 화면 안내 중에는 표시를 보류한다. 알림함을 보고 있으면 목록에서 변경을 확인할 수 있다. 앱 밖 푸시는 사용하지 않는다.

| API | 사용 시점 |
| --- | --- |
| `GET /api/v1/notifications` | 최초 조회·갱신. 다음 페이지는 응답의 `nextBeforeId`를 `beforeId`로 전달 |
| `POST /api/v1/notifications/{notificationId}/read` | 한 건을 읽고 HUD 미읽음 수 갱신 |
| `POST /api/v1/notifications/read-all` | 전체 읽음 후 HUD 미읽음 수 갱신 |

**Unity 에디터 검증**은 격리된 로컬 서버에서 신규 게스트 세 명으로 무료 영입과 첫 곡 발매를 진행한다. 목록에서 개별 읽음, 전체 읽음, 토스트 직접 이동을 각각 실행하고 재접속과 HUD를 확인한다. 아래 예시는 저장소 루트에서 실행한다. 화면을 캡처하려면 그래픽을 활성화하고 `-quit`을 생략한다.

```text
Unity -batchmode -projectPath src/game -executeMethod MusicTycoon.Features.Tutorial.EditorTools.TutorialSmoke.Run -smokeNotifications -smokeServer http://127.0.0.1:18085/ -smokeScreens C:/Temp/notifications-qa -logFile C:/Temp/notifications.log
```

**페이지와 이동 대상 검증**은 위 명령에서 `-smokeNotifications`를 `-smokeNotificationHistory`로 바꿔 별도로 실행한다. 이 경우에만 빈 알림함을 확인한 뒤 일회용 QA DB에 테스트 알림을 넣는다. 로그의 `Seed notification history now, user` 뒤 번호로 MySQL에서 `SET @qa_user = 해당번호;`를 실행한 다음 같은 세션에서 `source tools/unity-check/notification-history.sql`을 실행한다. 새로 만든 NTest 기획사의 알림이 비어 있을 때만 35건을 추가한다. 30건과 5건의 경계, 경매·훈련·일감으로 이동, 대상 없는 알림, 전체 읽음 후 두 페이지의 상태를 검사한다. 경매에서 알림함을 거쳐 다시 경매에 들어간 뒤 알림함과 기존 경매 화면으로 순서대로 복귀하는지도 확인한다.

**Android 실기기 검증**은 `MusicTycoon.Editor.AndroidBuild.BuildGuestQA -guestVariant notification`으로 `Builds/MusicTycoon-notification-qa.apk`를 만든다. 패키지 `com.musictycoon.game.notificationqa`는 기존 게임과 다른 게스트 저장소를 사용한다. 격리 서버가 PC의 18086 포트를 사용한다면 앱 설치 후 `adb reverse tcp:8080 tcp:18086`으로 연결한다.

1. 새 게스트에서 빈 알림함을 확인한다. 긴 목록을 함께 검증할 때는 위의 전용 QA 데이터로 이전 알림과 개별·전체 읽음을 먼저 확인한다.
2. 첫 곡 제작 종료 후 토스트와 HUD를 확인한다. 알림을 열어 관련 화면으로 이동하고 허브에 돌아와 읽지 않은 건수를 확인한다.
3. 경매 알림이 도착하면 토스트 또는 해당 알림을 눌러 경매 화면을 연다. 앱을 완전히 종료한 뒤 다시 실행해 같은 게스트의 알림 이력과 읽음 상태가 유지되는지 확인한다.

## Android APK 빌드

Build Profiles에서 Android로 전환한다. **Music Tycoon → Build Development Android APK**로 개발 시연용 `Builds/MusicTycoon-development.apk`를, **Build Android APK**로 일반 `Builds/MusicTycoon.apk`를 만든다. 현재 시작 씬은 Hub다.

기존 게스트를 유지하며 신규 가입부터 확인할 때는 **Music Tycoon → Build Guest QA Android APK**를 사용한다. `Builds/MusicTycoon-guest-qa.apk`는 패키지명 `com.musictycoon.game.recruitqa`로 별도 설치된다. 같은 QA 앱을 다시 설치하면 QA 게스트가 유지된다.

### USB 개발·QA APK의 시작 로그 (TS-008)

Unity 6000.6.11f1의 Android 플레이어는 단일 APK에서도 시작 시 `AssetPackManager`를 조회한다. [UnityPlayAssetDelivery.androidlib](Assets/_Project/Core/UnityPlayAssetDelivery.androidlib/build.gradle)는 기본 두 모듈(`launcher`, `unityLibrary`)로 `assembleDebug`를 실행할 때만 Play Asset Delivery 2.2.2와 로컬 테스트용 매니페스트를 적용한다. 에셋은 APK에 들어 있다. Google Play에 게시하지 않은 패키지를 스토어에 조회하지 않도록 `local_testing_dir`을 사용한다.

- 시작 검사 시 기기에서 QA 앱을 완전히 종료하고 다시 연다. 아래 명령은 해당 앱의 현재 프로세스 로그를 읽는다. `FakeAssetPackService`의 두 팩 상태 조회가 보이고, `ClassNotFoundException`, `onError(-1)`와 앱 종료가 없어야 한다.
- 서비스 선언을 삭제하면 SDK 초기화가 실패한다. 단일 개발 APK에서는 팩을 내려받거나 추출하지 않으므로 두 포그라운드 서비스 권한을 병합에서 제외한다. 이후 다른 SDK가 이 권한을 필요로 하거나 별도 모듈을 추가하면 이 설정과 최종 매니페스트를 다시 확인한다.
- 배포용 빌드와 AAB에는 이 로컬 테스트 설정을 사용하지 않는다. Unity 버전 변경 시 [UUM-143152](https://unity.com/releases/editor/beta/6000.7.0b4) 대응을 확인하고 우회 설정이 여전히 필요한지 재검토한다.

```powershell
$qaProcess = adb shell pidof com.musictycoon.game.trainingqa
if (-not $qaProcess) { throw "훈련 QA 앱이 실행 중인지 확인하세요." }
adb logcat -d "--pid=$qaProcess" -s Unity:E PlayCore:I AndroidRuntime:E
```

## 준수 담당 화면 연결

| 경로 (UIRouter) | 프리팹 | 화면 |
| --- | --- | --- |
| `Production` | `Features/Production/ProductionScreen.prefab` | 장르 · 슬롯 편성 · 미리듣기 · 제작 진행 · 발매 결과 (SCR-009 ~ 012) |
| `Showcase` | `Features/Unlock/Showcase.prefab` | 음반 진열장 · 듣기 · BGM 지정 (SCR-025) |
| `Settings` | `Features/Settings/Settings.prefab` | 소리 크기 · BGM · Google 연동 · 로그아웃 (SCR-019) |

위 프리팹 3개는 Hub의 `UIRouter.Routes`에 등록되어 있다. 다음 화면은 별도 캔버스로 열린다.

- **로그인 · 기획사 만들기** (SCR-001 · 020): 첫 씬이 열리면 위에 덮인다. 게스트 시작 · 이어하기 · Google, 기획사가 없으면 이름 입력. 로그인하면 `HubReadClient.BindSession`까지 부른다. 개발 빌드에서 버전 글자를 5번 누르면 개발 도구(서버 주소 · 로그인 없이 보기)가 열린다
- **자리 비운 사이 요약** (SCR-027), **해금 보상** (SCR-013), **진엔딩 커밍순** (SCR-015): 별도 캔버스
- **튜토리얼 연결**: `ProductionEvents.Started` · `ProductionEvents.Released`를 구독한다

서버는 `src/server`에서 `docker compose --profile api up -d --build --wait`로 실행한다. 개발 빌드의 기본 주소는 `http://127.0.0.1:8080/`이다. USB로 연결한 폰은 **APK 설치 후** 같은 SDK의 `adb reverse tcp:8080 tcp:8080`을 실행하고 `adb reverse --list`에서 8080 포트를 확인한다. 다른 서버는 빌드할 때 `-apiServer https://주소/`로 넣거나, 개발 빌드의 로그인 화면에서 버전 글자를 5번 눌러 여는 **개발 도구**에서 지정한다. HTTPS 주소만 받는다. 일반 빌드에는 배포용 HTTPS 주소를 설정해야 한다.

iPhone은 [임시 HTTPS 테스트 서버](../../tools/public-test-server/README.md)로 접속한다. Xcode 프로젝트 내보내기와 설치는 [tools/ios-build](../../tools/ios-build/README.md)를 본다.

Unity 배치 작업이 끝날 때 ADB 서버가 종료되면 USB 포트 연결도 해제된다. 빌드나 API 점검 뒤 기기에서 연결 오류가 뜨면 `adb reverse --list`로 확인한 뒤 사용하는 포트만 다시 연결한다.

로그인했는데 기획사가 없으면 로그인 화면이 기획사 이름 입력(SCR-020)으로 바뀐다. 첫 영입은 **기획사 만들기**로 진행한다. 개발 빌드의 **테스트 밴드와 바로 시작**은 6인 밴드로 제작과 해금을 확인할 때 사용한다.

음원 · 영상은 서버가 주는 키 그대로 아래 폴더에 둔다. 확장자는 빼고 키와 같은 경로 · 이름이면 된다. 없는 파일은 건너뛰고 화면에 "준비 중"을 띄운다.

| 종류 | 폴더 · 이름 | 지금 |
| --- | --- | --- |
| 스템 24개 | `Audio/Resources/Audio/stems/<ballad·rnb>/<1~3>/<vocal·piano·strings·drum·synth_pad·bass>_2.ogg` | 24개 모두 임시 (합성 WAV) |
| 완성 믹스 6개 | `Audio/Resources/Audio/mix/<ballad·rnb>/<1~3>.ogg` | 대표곡 2개는 진짜 (`mix/ballad/3.mp3` 그대 눈에 눈이 와요, `mix/rnb/3.mp3` 불 꺼진 방). 짧은 곡 4개는 임시이고, 진짜 스템 4개가 WAV로 들어오면 그 합으로 바뀐다 |
| 보상 영상 | `Video/Resources/Video/video/rnb/3.mp4` | 「불 꺼진 방」 1절 뮤직비디오 최종본 |

스템은 능숙한 연주 `_2` 하나만 있고, 모든 랭크가 이 스템을 재생한다 (D-42, 12/18). 같은 곡의 스템은 길이 · BPM · 시작점을 맞춘다. 곡의 템포와 첫 마디 위치는 서버 `song.bpm` · `song.first_beat_ms`에서 오고, 세션은 그 마디에 맞춰 켜진다. 빠진 파일과 임시 파일은 `python tools/asset-check/check.py`로 본다. 진짜 파일로 바꾸는 방법은 `tools/asset-check/README.md`. 파일을 넣으면 Unity가 `.meta`를 만들고, 음원 · 영상은 Git LFS로 올라간다.

### Google 로그인 (Android)

- `Features/Account/Android/GoogleSignIn.androidlib`: Credential Manager로 Google ID 토큰을 받는 Android 라이브러리. Unity가 빌드할 때 함께 컴파일한다
- `Features/Account/Resources/GoogleWebClientId.txt`에 **웹 OAuth 클라이언트 ID**를 넣으면 로그인 · 설정 화면의 Google 버튼이 켜진다. 비어 있거나 iPhone이면 버튼이 나오지 않는다
- Google Cloud에는 Android 클라이언트(패키지 `com.musictycoon.game` + 빌드한 PC의 서명 SHA-1)도 있어야 한다. 서버는 같은 웹 클라이언트 ID를 `MUSIC_TYCOON_GOOGLE_CLIENT_IDS`로 받는다
- 한 번 Google로 들어온 기기는 다음 실행 때 계정 선택 없이 이어서 들어간다(`requestSilent`). 토큰이 끝나기 5분 전에도 같은 방법으로 새 토큰을 받는다. 계정이 기기에서 지워졌거나 권한을 거둔 경우에만 버튼을 다시 보여 준다
- 현재 웹 클라이언트 ID는 프로젝트 `music-tycoon`(준수 Google 계정)의 것이다. 테스트 중에는 콘솔 **대상 → 테스트 사용자**에 넣은 계정만 로그인된다

### 에디터에서 API 점검

서버를 띄운 뒤 (`MUSIC_TYCOON_DEV_FIXTURES=true`) Play 모드 밖에서 **Music Tycoon → API Smoke Test** 또는 배치 모드로 게스트 → 기획사 → HUD → 제작 → 발매 → 재접속을 확인한다. 테스트는 서버에 새 게스트와 밴드를 생성한다. 에디터의 기존 게스트 키와 서버 주소는 종료 시 복구한다. 화면 배치와 뒤로가기는 실기기에서 확인한다.

```powershell
Unity -batchmode -projectPath src/game -executeMethod MusicTycoon.Features.Production.EditorTools.ApiSmoke.Run -smokeServer http://127.0.0.1:8080/
```

Windows 11 스마트 앱 컨트롤이 켜져 있으면 Unity 빌드 도구(서명 없는 DLL)가 막혀 스크립트가 컴파일되지 않는다.

### ARTIST ON 기기 저장 버전

Unity 6000.6.11f1에서 Android로 전환한 뒤 **Music Tycoon → Build ARTIST ON local**을 선택한다. 이 빌드는 Hub 씬과 로컬 저장소를 사용한다. 빌드 시에만 `ARTIST_ON_LOCAL`을 정의해 로그인과 서버 통계를 끄고 최종 매니페스트에서 네트워크 권한을 제거한다. 기본 온라인 앱과 패키지 및 저장 경로가 다르다.

저장소 루트에서 아래 명령으로 검증과 빌드를 각각 실행할 수 있다. 같은 Unity 프로젝트를 연 에디터는 먼저 닫는다.

```powershell
Unity -batchmode -quit -nographics -buildTarget Android -projectPath src/game -executeMethod MusicTycoon.ArtistOn.Editor.ArtistOnChecks.Run -logFile checks.log
Unity -batchmode -quit -nographics -buildTarget Android -projectPath src/game -executeMethod MusicTycoon.ArtistOn.Editor.ArtistOnBuild.Run -logFile build.log
```

- `src/game/Builds/ArtistOn.apk`는 플레이용 앱으로 패키지는 `com.musictycoon.game.artiston`이다. 기존 네 멤버 중 한 명을 선택한 다음 기획실에서 시작해 연습실, 작업실, 휴게실, 녹음실을 연다. 첫 매니저에게 운영을 맡기면 안내가 끝난다.
- 빌드 명령에 `-artistQA`를 추가하면 별도 패키지 `com.musictycoon.game.artistonqa`와 `ArtistOn-QA.apk`를 만든다. QA 앱은 자체 오디오만 음소거한다. 실기기에서는 신규 계약부터 배치, 강제 종료 후 복원, 집중 모드 진입과 재생기 조작을 확인한다.
- 빌드 명령에 `-artistDev`를 추가하면 기존 플레이용 패키지와 음악 재생을 유지한 `ArtistOn-Dev.apk`를 만든다. 이 빌드와 QA, 에디터, Unity 개발 빌드에서는 화면 위에 0.5초마다 평균 FPS를 표시한다. 일반 플레이용 빌드에서는 표시 영역을 비운다.
- 앱을 닫은 동안 최대 30일을 다음 실행에서 정산한다. 경매 상대는 기기에서 계산한다. 기기 간 동기화는 없으며 앱 데이터 삭제 시 진행 기록도 사라진다.
- 홈에서 기본 90초 동안 입력이 없으면 앱 내부 집중 화면으로 전환한다. 화면 켜 두기는 설정에서 선택한다. 기기 잠금 정책은 그대로 유지한다.

#### 사옥과 외주 퍼즐 조작

- 첫 계약 후 시설을 한 곳씩 확인한다. 안내 중에는 다른 메뉴와 경제 시계가 멈춘다. 건너뛰면 아직 열지 않은 기본 시설과 매니저가 무료로 합류한다. 설정에서 설명을 다시 볼 때는 이미 진행 중인 경영 상태를 유지한다.
- 홈의 프로필에서 기획사 승급, 잔액에서 장부를 연다. 우편은 기획사 운영과 음원 수집에 관한 편지, 알림은 현재 진행 상황을 보여 준다. 읽음 상태는 기기에 저장한다.
- 한 손가락으로 사옥을 이동하고 두 손가락이나 마우스 휠로 확대한다. 멤버를 직접 누르면 해당 방에 초점을 맞춘다. 세션 6개의 Lv.1~4는 입문, 실무, 숙련, 전문이며 각 행에 다음 단계까지 누적 경험치를 표시한다.
- 건설 모드에서 방 또는 하단의 시설 이름을 선택해 개선 비용과 효과를 확인한다. 화면 회전과 관계없이 1층 기획실·연습실, 2층 작업실·휴게실, 3층 녹음실·테라스 순이다.
- 외주 퍼즐 목록에는 아티스트별 외주 배정 시 분당 보수와 해금된 모든 판의 점유 칸 비율을 표시한다. 잠긴 탭에서도 판 모양과 해금 조건을 미리 볼 수 있다.
- 2~5칸 블록은 각각 1종, 2종, 7종, 18종이다. 회전으로 일치하지 않는 좌우 대칭형은 별도로 수급한다. 예전 저장 파일의 반전 블록은 점유 칸을 유지하도록 변환한다.
- 목록과 퍼즐판에서 같은 5×5 행렬을 쓴다. 각 방향의 첫 점유 칸을 저장 위치와 연결하고, 회전 시 그 차이만 보정한다. 짝수 폭·짝수 높이의 도형은 칸 사이를 중심으로 돈다. 선택 중에는 네 방향에 필요한 자리를 확보해 회전해도 판의 배율과 버튼 위치를 유지한다.
- 블록을 끌거나 선택 후 칸을 누르고 블록 아래에서 회전·확정한다. 빨간 블록은 위치를 바꿔야 한다. 다른 블록을 끌면 직전 미확정 이동을 취소한다. 장착 블록은 취소하면 원래 위치로 돌아가며 보관함으로 끌면 회수할 수 있다. 확정 후 바뀐 수치만 판 아래에 표시한다.
- 퍼즐 옆 `사용 가능`에는 현재 배치할 수 있는 블록만, `장착`에는 이 판의 블록만 4★부터 1★ 순서로 표시한다. 판을 완성하면 장착 탭으로 전환한다. 짧게 누르면 하단에 모양·성급·세션·분당 보수·유니온 효과를 표시한다. 새 블록은 0.25초간 누른 채 끌어 이동하고, 선택한 블록은 다시 누르고 기다릴 필요 없이 바로 끈다. 선택하지 않은 블록을 먼저 밀면 손을 뗄 때까지 목록만 스크롤한다. 판에 놓인 블록을 오른쪽 목록에 끌어 놓으면 바로 회수한다.
- 왼쪽 아래 `?`를 눌러 이 판의 기본 능력치와 최저 성급별 유니온 강화량을 비교한다. 미리보기는 실제 강화 대상을 변경하지 않는다. `모두 해제`는 확인창에서 회수 수와 보관함 수량을 보여 주며 확정하면 현재 판에 있는 잠기지 않은 블록만 회수한다.
- 조합 화면의 `보유`는 잠금과 매니저 등급, 필터에 관계없이 공용 보관함에 있는 미장착 블록 전체를 센다. `대상`은 현재 조건을 통과한 후보 수이며 실제 조합 재료는 같은 성급 세 개 단위로 정한다. 직접 조합과 제외할 모양 목록은 2~5칸별로 구분한다.
- 직접 조합과 일괄 조합에서 `전체`와 `1★`~`4★`를 켜거나 끌 수 있다. 직접 조합에서는 선택한 재료를 아래 또는 왼쪽의 세 칸에서 확인한다. 일괄 조합의 전체 선택 범위는 매니저 등급까지다. 자동 조합은 선택한 성급 이하를 함께 체크하며 4성은 제외한다. 제외할 모양을 선택해도 목록의 스크롤 위치가 유지된다.
- 공용 보관함은 기획사 C랭크·기획실 1레벨에서 50개로 시작한다. 기획사 승급마다 20개, 기획실 레벨마다 10개씩 늘어나며 최대 130개다. 보관함이 가득 차도 블록을 회수할 수 있다. 초과한 블록도 저장되며, 한도보다 적어질 때까지 새 외주는 들어오지 않는다.
- 보관함이 차면 홈과 알림에서 조합 화면으로 이동할 수 있다. 일괄 조합은 성급과 제외 모양을 정한 뒤 재료 수를 3개 단위로 조정한다. 자동 조합은 다음 주기부터 설정한 상한 안에서 낮은 성급, 먼저 받은 순으로 처리한다. 회수한 블록은 자동 조합에서 보호하며 직접 조합·일괄 조합·판매는 가능하다. 두 조합 방식 모두 장착·잠금 블록을 보호하며 4성은 직접 선택하거나 일괄 조합에서 명시적으로 고를 때만 재료로 쓴다.
- 블록 등급 C/B/A/S는 별 1~4개로 표기한다. 완성 시 가장 낮은 별 개수에 따라 선택한 유니온 효과를 1.15/1.25/1.35/1.45배로 강화한다. 흰색은 블록 기본액, 하늘색은 유니온 효과, 노란색은 완성으로 추가된 수치다.
- 하단 음악 재생바는 집중 모드에서만 보인다. 화면을 전환하면 재생바와 연결된 조작을 즉시 해제한다. 홈에는 바로가기만 남고 음악 보관함에서 재생을 제어할 수 있다.
- 집중 화면에서 나가거나 오프라인 정산이 생기면 수익과 비용, 숙련도와 블록의 변동을 확인한다. 확인 버튼은 이미 반영된 내역만 닫는다.
