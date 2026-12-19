# 확정 캐릭터 에셋

## 기본 보컬

영입 일러스트는 512×640 PNG, 전신 카툰은 1024×1536 투명 PNG다. 네 명 모두 피부톤 1(피치)을 사용한다.

| 캐릭터 | 영입 일러스트 | 전신 카툰 |
| --- | --- | --- |
| 윤하람 | [일러스트](haram/illustration.png) | [피치 카툰](haram/cartoon.png) |
| 플럼 | [일러스트](plum/illustration.png) | [피치 카툰](plum/cartoon.png) |
| 세이지 | [일러스트](sage/illustration.png) | [피치 카툰](sage/cartoon.png) |
| 네이비 | [일러스트](navy/illustration.png) | [피치 카툰](navy/cartoon.png) |

## 연습실 · 윤하람 2D 애니메이션

2026-12-20에 확정한 버전은 `art/haram-practice-v1` (`9fd14fa`)이다. 연습실의 하람에게 적용한다. 영입 일러스트와 다른 시설의 캐릭터는 기존 에셋을 유지한다.

[연습실 전신 미리보기](haram/practice.png)는 LV2 단독 검증에서 추출한 70번 프레임이다. 게임은 아래 파일을 사용한다.

| 용도 | 확정 파일 |
| --- | --- |
| 보행 4장, 팔 6자세, 눈 2종, 입 3종 | [투명 아틀라스](../../../../src/game/Assets/_Project/ArtistOn/World/Resources/AgencyWorld/RainPractice/Haram.png) |
| 얼굴·팔 합성과 단독 출력 | [공통 셰이더 함수](../../../../src/game/Assets/_Project/ArtistOn/World/Resources/AgencyWorld/RainPractice/Haram.cginc) · [단독 셰이더](../../../../src/game/Assets/_Project/ArtistOn/World/Resources/AgencyWorld/RainPractice/HaramSprite.shader) |
| 박자와 이동 거리에 따른 동작 | [HaramAnimation.cs](../../../../src/game/Assets/_Project/ArtistOn/World/HaramAnimation.cs) |
| 연습실 배치와 악기 가림 | [RainPractice.cs](../../../../src/game/Assets/_Project/ArtistOn/World/RainPractice.cs) · [RainRoom.shader](../../../../src/game/Assets/_Project/ArtistOn/World/Resources/AgencyWorld/RainPractice/RainRoom.shader) |

표정 변경 시 [단독 검증 하네스](../../../../tools/artist-on-harness/Solo.ps1)로 눈과 입의 9가지 상태 조합을 확인한다. 표정 전환 시 눈동자가 남거나 앞머리·코·턱선의 색이 변하지 않아야 한다. [QA-83](https://app.notion.com/p/43b5a8be18fd81a29a5fcc95fcf61304) · [BLD-50](https://app.notion.com/p/43b5a8be18fd81faa9efd828424d651e)

## 「불 꺼진 방」 뮤직비디오

| 캐릭터 | 일러스트 | 전신 카툰 |
| --- | --- | --- |
| 한결 · 취업 준비생 | [버스 정류장 일러스트](hangyeol/illustration.png) | [앞턱 수염 카툰](hangyeol/cartoon.png) |
| 불쑥 · 불꽃 보컬 | [눈 내리는 무대에서 노래하는 일러스트 · 1122×1402](bulssuk/illustration.png) | [성냥 귀걸이와 체크 머플러를 착용한 전신 카툰 · 1024×1536](bulssuk/cartoon.png) |
| 반송 · 종이제비 | [밤거리를 나는 일러스트](bansong/illustration.png) | [종이 날개를 펼친 카툰](bansong/cartoon.png) |

한결의 카툰은 첫 시안의 피부색을 사용한다. 다른 기본 캐릭터와 전신 비율을 맞추고 앞턱 수염을 굵고 조금 길게 다듬은 버전이다.
