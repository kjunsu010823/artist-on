# 시안 폴더

- `compare/` 지금 화면과 시안 비교(가로), 세로 시안 모음, 디자인 시스템 한 장
- `icons/` 흰색 투명 아이콘 48종, 128×128 PNG. Unity에서는 `Image.color`로 색을 입힌다
- `unity/` 공용 부품 코드 `Kit.cs`와, 그 코드로 Unity가 그린 화면
- `src/` 시안 원본. `mock.html?s=board`처럼 화면 이름을 붙여 브라우저로 연다. 세로는 `&p=1`

화면 이름: `login` `board` `boardEmpty` `picker` `progress` `done` `result` `reward` `ending` `showcase` `settings` `summary` `hub` `room` `tutorial` `recruit` `training` `gig` `roster` `facilities` `auction` `mail` `notification` `toast` `system` · 상태 화면 `name` `failed` `short` `cancel` `rewardCover` `lockedSong` `linked` `loading` `error` `goal` `office` `practice` `lounge` `firstRecruit` `contract` `bid` `auctionClosed` `mailEmpty`

16:9 확인은 뒤에 `&w=1280&h=720`을 붙인다

`python src/render.py hub`는 원본 크기 이미지를 `images/`에 만든다(Git에는 올리지 않음). 설명은 [UI/UX 개선 설계](../ui-redesign.md)와 [상세 설계](../ui-redesign-detail.md), 요소별 위치와 동작은 [화면 명세서](../ui-spec/README.md).
