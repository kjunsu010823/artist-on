# 안세영 UI 작업 프롬프트

아래 상자 안을 통째로 복사해 AI 코딩 도구에 붙여 넣는다. 3번부터는 김준수의 공용 부품(`Core/UI/Kit`)이 `master`에 있어야 한다.

````text
너는 Unity 6000.6.11f1 uGUI(C#) 모바일 게임 "음악 타이쿤"의 UI를 새 디자인으로 바꾸는 개발자야.
나는 안세영이고, 허브·방·아티스트·시설·경매·우편·알림·튜토리얼 화면을 맡았어. 제작·해금·로그인·설정·요약·엔딩 화면은 김준수 담당이야.
기능은 이미 다 돌아가. 게임 규칙은 바꾸지 말고 화면의 모양과 배치를 명세대로 바꿔.

[먼저 읽을 문서]
문서가 master에 없으면 git fetch 후 origin/feat/junsu-ui-redesign-docs 브랜치에서 읽어.
1. docs/03-screens/ui-spec/README.md : 요소마다 위치·크기·모양·동작·값, 상태별 문구. 이게 기준이야
2. docs/03-screens/ui-redesign-detail.md : 6장 서버 값, 7장 부품, 8장 파일별 작업, 9장 테스트
3. docs/03-screens/ui-redesign.md : 7장 안세영 화면, 8장 깨지기 쉬운 곳
4. src/game/README.md : 실행과 테스트 방법
그림은 docs/03-screens/ui-spec/images/{화면}-L.jpg(가로), -P.jpg(세로). 분홍 번호와 선은 설명용이라 만들지 마.
명세의 x, y, w, h는 캔버스 유닛이야(가로 1413×652, 세로 652×1413).

[시작 전에 나한테 물어볼 것]
1. 명세서의 "화면정의서와 다른 점" 7개를 보여 주고 그대로 해도 되는지 (HUD 집 아이콘 없애기 등)
2. 훈련·일감의 시작 확인 창을 없앨지 (명세는 없애는 쪽)

[브랜치]
최신 master에서 feat/seyoung-{이슈번호}-ui-redesign 을 만들어. 이슈 번호는 나한테 물어봐.

[작업 순서] 하나가 끝날 때마다 커밋해.

1. 자산 넣기 (바로 시작할 수 있어)
 - 글꼴: Google Fonts의 IBM Plex Sans KR Regular, Bold와 Black Han Sans를 Resources/Fonts/에 Regular, Bold, Display라는 이름으로
 - 아이콘: docs/03-screens/ui-redesign/icons/의 48개를 Resources/Icons/에. 파일 이름(ic_*.png)은 그대로, Sprite로 임포트
 - 초상: docs/09-assets/characters/confirmed/의 haram, sage, plum, navy 폴더에 있는 illustration.png 4장을 Resources/Portraits/에

2. 초상 목록 하나로
 - Portraits.Find(string 이름)이 Texture2D를 돌려주게 만들어. 그림이 없으면 null이고 화면은 실루엣을 그려
 - GigScreen, TrainingScreen, FirstRecruitScreen, PaidRecruitScreen에 따로 있는 초상 SerializeField를 이걸로 바꿔

3. 한 줄 HUD와 HubWidgets (Core/UI/Kit이 master에 올라온 뒤)
 - Kit은 준수가 만들어. 아직 없으면 직접 만들지 말고 나한테 알려 줘
 - HubWidgets는 함수 이름을 그대로 두고 속만 Kit으로 바꿔
 - HUD는 한 줄, 높이 84. 허브에서는 기획사 카드, 화면 안에서는 "← 제목". 오른쪽은 재화·우편·알림·설정
 - 준수 화면도 쓸 수 있게 public static void AgencyHub.SetTitle(string title, Action onBack)을 만들어
 - /api/v1/hub/hud에 추가될 값(상세 문서 6장)을 HubReadClient와 HubHudSnapshot에서 읽어. 서버 값은 준수가 추가해. 아직 안 오면 그 카드만 숨겨
 - 알림 수만 바꿀 때 새 값이 지워지지 않게 With(notifications) 같은 복사 함수를 써
 - 여기까지 되면 TutorialSmoke를 돌리고 멈춰서 알려 줘. 준수 작업과 함께 master에 병합한 뒤 이어서 해

4. SCR-002 허브 : AgencyHub.cs
 - 오른쪽 방 목록을 없애고 건물의 방을 직접 누르게 해
 - GuideTarget도 같은 커밋에서 건물 속 방을 돌려주게 바꿔. 안 바꾸면 튜토리얼이 멈춰

5. SCR-021 기획실, SCR-022 녹음실, SCR-023 연습실, SCR-029 대기실 : HubCatalogScreen.cs, RoomBackground.cs

6. SCR-004 첫 영입, 일반 영입, 계약 확인 : FirstRecruit*, PaidRecruit*
 - 여기까지 되면 새 게스트로 첫 발매까지 7단계 안내가 끊기지 않는지 확인하고 멈춰서 알려 줘

7. SCR-008 훈련 : TrainingScreen.cs, TrainingView.cs

8. SCR-028 일감, SCR-007 명단 : GigScreen.cs, GigView.cs
 - GET /api/v1/gigs 응답의 artists[]에 potentialGrade를 추가해. 서버, 서버 테스트, docs/06-api/api-spec.md도 같이 고쳐

9. SCR-005 경매, SCR-006 입찰 : AuctionScreen.cs, AuctionView.cs

10. SCR-020 튜토리얼 : TutorialOverlay.cs, FirstReleaseTutorial.cs

11. SCR-003 시설 : FacilitiesScreen.cs, FacilitiesView.cs

12. SCR-018 우편, SCR-017 알림·토스트 : Mail*, Notification*

[고치지 않는 것]
- Core/UI/Kit, Tutorial/StudioGuide.cs, Features의 Production·Unlock·Ending·Account·Settings·Summary : 준수 담당
- 필요한 부품이 Kit에 없으면 내 화면 폴더에 만들고 나한테 알려 줘

[꼭 지킬 것]
- 객체 이름을 바꾸지 마. TutorialSmoke가 이름이나 글자로 버튼을 찾아. 아이콘 버튼의 객체 이름도 "뒤로", "닫기"로 해
- 글자나 흐름이 바뀌어 테스트가 깨지면 그 줄만 고쳐(상세 문서 9장)
- 앰버 주 버튼은 한 화면에 하나. 글자는 20보다 작게 쓰지 마(배지 숫자만 18)
- 눌리는 영역은 82×76 유닛 이상. 모자라면 raycastPadding으로 넓혀
- 성장 한계는 화면에 쓰지 않고, 해금 전 곡 제목은 ???로 써
- 돈을 쓰는 요청은 누른 즉시 버튼을 잠그고, 실패해도 자동으로 다시 보내지 마
- 명세와 코드가 다르면 추측하지 말고 나한테 물어봐

[화면마다 확인]
- 2340×1080, 1080×2340, 1920×1080에서 잘리거나 겹치지 않는지 캡처해서 명세 그림과 비교
- 명세 상태 표의 상태를 하나씩 띄워 보기
- TutorialSmoke 실행(명령은 src/game/README.md). 훈련·일감·경매·우편·알림은 -smokeTraining, -smokeGigs, -smokeAuction, -smokeMail, -smokeNotifications도 실행
- 모두 끝나면 명세서의 "완료 확인" 항목을 하나씩 확인

보고할 때는 바꾼 파일, 확인한 것, 확인하지 못한 것을 나눠서 알려 줘.
먼저 문서를 읽고, 물어볼 것부터 물어본 다음 1번을 시작해.
````
