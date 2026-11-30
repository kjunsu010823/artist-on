| 항목 | 내용 |
| --- | --- |
| 문서 ID | SCR-DESIGN |
| 작성자 | A / B |
| 상태 | 초안 |
| 최종 수정일 | 2026-11-30 |

# 디자인 컨셉 · 아트 디렉션

모든 그림·아이콘·영상·UI가 같은 게임처럼 보이도록 기준을 정한 문서다. 에셋을 만들 때는 [6장 프롬프트 템플릿](#6-에셋-프롬프트-템플릿)의 **공통 스타일 블록을 매번 그대로 붙여 쓴다.** 에셋 목록은 [asset-list.md](../09-assets/asset-list.md), 화면은 [screen-list.md](screen-list.md)를 따른다.

상태: ✅ 확정(이미 정한 결정에서 나온 기준) · 🟡 제안(이 문서에서 새로 정한 기준, 검토 필요) · 🔶 선택 필요(요구사항이 바뀌는 항목, [8장](#8-선택이-필요한-항목))

한 장 요약은 화면 시안 캔버스의 "DS-01 스타일 가이드" 보드에 있다.

## 1. 컨셉

<table>
<tr><td><b>한 줄</b></td><td><b>"밤늦게 불이 켜진 작은 음악 기획사를 들여다보는 미니어처 디오라마"</b></td></tr>
<tr><td>영문 키워드</td><td>Midnight Miniature Studio — cozy · warm lamp light · toy-like diorama · late-night music</td></tr>
</table>

| 키워드 | 뜻 | 화면에서 보이는 모습 |
| --- | --- | --- |
| 미니어처 | 책상 위 장난감 모형 같은 세계 | 둥근 모서리의 로우폴리 3D, 매트한 재질, 살짝 틸트시프트 느낌 |
| 심야 | 모두가 퇴근한 뒤에도 음악을 만드는 시간 | 어두운 남색 바탕, 창밖은 푸른 달빛 |
| 따뜻한 조명 | 작은 스탠드와 장비 불빛 | 방 안은 노란 텅스텐 빛, UI 강조색은 앰버 |
| 소리의 빛 | 소리가 켜지면 빛이 난다 | 트랙이 켜진 세션·장비는 청록 빛, 꺼지면 회색 |
| 성장 | 작은 사무실이 점점 커진다 | 시설 레벨이 오르면 방에 소품과 조명이 늘어남 |

**정한 이유 (🟡)**
- 이미 확정한 "3D 렌더풍 2D + 아이소메트릭 디오라마", 시안의 다크 톤 UI와 그대로 맞는다.
- 밝은 낮 장면보다 **어두운 바탕 위의 따뜻한 빛**이 "소리가 켜질 때 빛이 난다"는 핵심 연출(세션별 트랙 ON)을 가장 잘 살린다.
- 미니어처 디오라마는 방을 하나의 물건처럼 보여 줘서, 2인 팀이 3D 에셋 스토어의 로우폴리 소품을 조합해도 통일감을 내기 쉽다.

## 2. 색 체계

### 2.1 기본 팔레트 (UI)

| 토큰 | HEX | 용도 |
| --- | --- | --- |
| `bg` | `#0F1117` | 화면 배경, HUD |
| `surface` | `#1A1D27` | 패널, 카드 |
| `surface-2` | `#242836` | 패널 안의 카드, 입력칸 |
| `line` | `#2A2E3D` | 구분선, 테두리 |
| `line-strong` | `#4A5068` | 보조 버튼 테두리, 점선 |
| `text` | `#F2F0EA` | 본문 (따뜻한 크림색, 순백 금지) |
| `text-muted` | `#A9ADBD` | 보조 글, 라벨 |
| `text-disabled` | `#8A8FA3` | 비활성 글 |
| `amber` | `#F5B544` | **주요 행동 1개**, 재화, 해금·보상 강조 |
| `amber-ink` | `#1A1406` | 앰버 버튼 위 글자 |
| `teal` | `#4FD1C5` | **소리 ON**, 완료, 진행 중 |
| `teal-ink` | `#0B2522` | 청록 칩 위 글자 |
| `coral` | `#FF9B8F` | 경고, 미달, 상회 입찰 |
| `name-tag` | `#F2F0EA` 바탕 + `#14151B` 글자 | 허브·방의 이름표 |

**색 사용 규칙 (🟡)**
1. **앰버는 한 화면에 주요 버튼 1개만.** 나머지 행동은 테두리 버튼. 재화 숫자와 보상 강조에는 앰버를 써도 된다.
2. **청록은 "소리·진행"에만.** 슬롯 트랙 ON, 훈련·제작 완료, 진행 바. 다른 장식에 쓰지 않는다.
3. **색만으로 상태를 구분하지 않는다.** 트랙 ON/음소거, 통과/미달은 항상 아이콘과 글자를 함께 쓴다.
4. 순수한 흰색(`#FFFFFF`)과 순수한 검정은 쓰지 않는다. 화면이 차갑고 딱딱해진다.

**대비 확인 결과** (기준 4.5:1 이상, 계산값)

| 조합 | 대비 |
| --- | --- |
| 본문 / 배경 | 16.6:1 |
| 보조 글 / 카드 | 6.6:1 |
| 앰버 버튼 글자 / 앰버 | 10.1:1 |
| 청록 / 패널 | 9.0:1 |
| 코랄 / 패널 | 8.3:1 |
| 비활성 글 / 비활성 바탕 | 4.2:1 (비활성 요소라 예외) |

### 2.2 방 색 (3D 디오라마)

여섯 방은 **밝기와 채도를 같게 맞추고 색상만 바꾼다.** 그래서 서로 달라 보이면서도 한 건물처럼 어울린다. 기존 시안에서 사무실(보라)과 전광판(남색)이 너무 비슷해 색상 간격을 넓혔다 (OKLCH 기준 L 0.42, C 0.065, 🟡).

| 방 | 색 이름 | 바닥 | 밝은 벽 | 어두운 벽·그림자 | 소품 | 조명 포인트 |
| --- | --- | --- | --- | --- | --- | --- |
| 녹음실 | 호두나무 브라운 | `#6A422D` | `#885E48` | `#492A19` | `#311B10` | ON AIR 램프 앰버 |
| 연습실 | 세이지 올리브 | `#4A5227` | `#656E42` | `#303714` | `#20240D` | 거울에 비친 흰 조명 |
| FA 시장 | 딥 틸 | `#1B594D` | `#3B7569` | `#073C33` | `#062822` | 경매대 위 스포트라이트 |
| 전광판 | 미드나잇 인디고 | `#3E4C71` | `#59688F` | `#27314F` | `#192135` | 스크린의 앰버 빛 |
| 기획사 사무실 | 플럼 | `#55446A` | `#725F87` | `#392B49` | `#261D31` | 스탠드 조명 |
| 음반 진열장 | 와인 | `#683E52` | `#86596E` | `#482737` | `#301924` | 진열장 간접 조명 |

- 방 바닥 위의 흰 이름표 글자 대비는 모두 7:1 이상이다.
- 방 색은 **허브의 방 타일, 방 내부 배경, 방 아이콘의 원형 바탕**에 똑같이 쓴다.

### 2.3 장르 색

| 장르 | HEX | 쓰는 곳 |
| --- | --- | --- |
| 발라드 | `#E8A0B4` 로즈 | 장르 태그, 앨범 커버 포인트, 차트 장르 표시 |
| R&B | `#9DB0FF` 페리윙클 | 장르 태그, 앨범 커버 포인트, 차트 장르 표시 |

- 장르 색은 **작은 태그와 커버 포인트에만** 쓴다. 넓은 면에 쓰면 방 색과 부딪힌다.
- 새 장르를 추가할 때는 같은 밝기의 파스텔에서 기존 색과 색상이 40° 이상 떨어진 색을 고른다.

## 3. 3D 렌더 규칙 (배경 · 방 · 오브젝트 · 아이콘)

| 항목 | 규칙 |
| --- | --- |
| 카메라 | 원근 없는 정사영(orthographic). 위에서 30° 내려다보고 45° 돌린 아이소메트릭. 모든 방이 같은 각도 |
| 형태 | 로우폴리 + 둥근 베벨(모서리 반경 약간). 장난감 같은 단순한 덩어리, 잔디테일 금지 |
| 재질 | 매트(무광), 플라스틱·점토 느낌. 금속은 장비 손잡이 정도만 살짝 반사 |
| 주광 | 방 안 왼쪽 위의 따뜻한 텅스텐 스탠드 빛 (약 2700K, 노란 주황) |
| 보조광 | 창문 쪽 오른쪽 위의 차가운 달빛 (푸른 남색), 약하게 |
| 그림자 | 부드러운 그림자 + 앰비언트 오클루전. 진하고 날카로운 그림자 금지 |
| 강조 빛 | 상호작용 오브젝트는 은은한 앰버 발광 테두리(누를 수 있다는 표시). 소리 관련 장비는 켜졌을 때 청록 LED |
| 배경 | 투명 배경으로 렌더 (UI 위에 올려 쓰기 위해) |
| 해상도 | 방 배경 2560×1440, 오브젝트 512×512, 아이콘 256×256 |
| 성장 표현 | 시설 Lv.1은 빈 공간이 많고, 레벨이 오를수록 소품·조명·식물이 늘어난다 |

## 4. 아티스트 일러스트 규칙

| 항목 | 규칙 |
| --- | --- |
| 화풍 | 세미 리얼 애니메이션 일러스트, 부드러운 셀 셰이딩 |
| 구도 | 허리 위 반신, 정면에서 살짝 비스듬히, 카드 비율 4:5 |
| 조명 | 3D 방과 같은 조명: 왼쪽 위 따뜻한 스탠드 빛 + 오른쪽 푸른 테두리 빛 |
| 배경 | 어두운 남색 단색 + 흐린 스튜디오 빛망울. 배경에 글자 금지 |
| 세션 정체성 | 가장 잘하는 세션의 소품을 든다: 보컬=마이크, 피아노=건반에 손, 스트링=바이올린, 드럼=스틱, 신스패드=신스 건반, 베이스=베이스 기타 |
| 다양성 | 성별·체형·헤어·의상을 고르게 섞는다. 실존 인물을 닮게 만들지 않는다 |
| 경매 아티스트 | 같은 화풍에 의상을 한 단계 화려하게, 배경 빛망울에 앰버를 조금 더 |
| 일관성 | 한 생성 도구, 아래 공통 프롬프트, 같은 시드 규칙으로 만든다. 같은 아티스트는 모든 화면에서 같은 그림 |

## 5. UI 스타일

### 5.1 글꼴과 크기 (기준 해상도 1280×720)

| 단계 | 글꼴 | 크기 · 굵기 | 쓰는 곳 |
| --- | --- | --- | --- |
| Display | Black Han Sans | 40~72px | 로고, "해금 완료", "진엔딩" 같은 연출 문구만 |
| H1 | IBM Plex Sans KR | 24px · Bold | 화면·방 제목 |
| H2 | IBM Plex Sans KR | 20px · Bold | 패널 제목 |
| Body | IBM Plex Sans KR | 15~17px · Regular/SemiBold | 본문, 버튼 |
| Caption | IBM Plex Sans KR | 13px | 보조 설명, 시각 |
| 숫자 | IBM Plex Sans KR, 고정폭 숫자 | 상황별 | 재화, 타이머, 순위 (자리 흔들림 방지) |

- 모바일 실기기에서 13px 미만은 쓰지 않는다. 설정에 글자 크기(보통·크게)를 두는 것을 제안한다 (🟡).

### 5.2 모양 · 간격 · 깊이

| 항목 | 값 |
| --- | --- |
| 모서리 반경 | 8 (칩) · 12 (버튼·입력) · 16~20 (카드·패널) · 24 (모달) · 완전 원형 (이름표·아바타) |
| 간격 | 4의 배수 (4 · 8 · 12 · 16 · 24 · 32) |
| 터치 영역 | 최소 48×48 (기준 해상도에서 56 이상 권장) |
| 깊이 | 그림자 대신 바탕 밝기 단계로 구분 (bg → surface → surface-2). 3D 오브젝트만 바닥 그림자 |
| 아이콘 | 3D 렌더 아이콘, 같은 조명 방향. 글자 없이 아이콘만 쓸 때는 반드시 접근성 라벨 |

### 5.3 버튼 위계

| 등급 | 모양 | 예 |
| --- | --- | --- |
| 주요 (화면당 1개) | 앰버 채움 + 진한 글자 + 아이콘 | 제작, 발매, 입찰, 훈련 |
| 보조 | 테두리 + 크림 글자 | 취소, 일정, 명단 |
| 비활성 | 점선 테두리 + 자물쇠 아이콘 + 이유 한 줄 | "제작 중에는 1건만" |
| 위험 | 코랄 글자 테두리 | 회수(어드민), 로그아웃 |

### 5.4 움직임 · 소리 · 진동

| 상황 | 움직임 | 소리 | 진동 |
| --- | --- | --- | --- |
| 버튼 누름 | 0.95배로 눌림 (0.1초) | sfx_button | 약하게 |
| 슬롯 투입 | 카드가 슬롯으로 빨려 들어가고 청록 빛 번짐 (0.25초) | sfx_slot_in + **해당 스템이 다음 마디부터 페이드 인** | 중간 |
| 발매 | 결과 카드가 아래에서 올라옴 (0.4초) | sfx_release | 중간 |
| 해금 조건 달성 | 도장이 쾅 찍힘 + 앰버 빛 번쩍 | sfx_unlock_fanfare | 강하게 |
| 재화 획득 | 숫자가 올라가며 동전 아이콘 반짝 | sfx_coin_gain | 없음 |
| 상회 입찰 | 카드 테두리 코랄 깜빡임 2회 | sfx_outbid | 약하게 |

- 화면 전환은 0.25초 안팎, 연출은 0.4초 이하. 설정에서 "움직임 줄이기"를 켜면 페이드만 쓴다 (🟡).
- **스템은 마디 단위로 켜고 끈다.** 투입 즉시 소리를 켜면 박자 중간에 끼어들어 어색하므로, 다음 마디 시작에 맞춰 0.5초 동안 페이드 인한다 (🟡).

## 6. 에셋 프롬프트 템플릿

AI 생성 도구는 영어 프롬프트가 안정적이므로 영어로 쓴다. `[ ]` 부분만 바꾼다.

### 6.1 공통 스타일 블록 (3D 배경 · 오브젝트 · 아이콘에 항상 붙임)

````text
isometric miniature diorama, orthographic camera, 30 degree elevation, 45 degree rotation,
low-poly 3D render with soft rounded bevels, matte clay-like plastic materials,
cozy late-night music studio mood, warm tungsten desk-lamp key light from upper left (2700K),
faint cool blue moonlight fill from upper right, soft shadows, gentle ambient occlusion,
subtle tilt-shift, clean and readable shapes, game asset, high detail, transparent background
````

공통 제외 (negative):

````text
text, letters, numbers, logo, watermark, people, perspective camera, fisheye, photorealistic,
harsh shadows, glossy chrome, neon overload, cluttered tiny details, blurry, noise
````

### 6.2 허브 · 방

| 대상 | 프롬프트 (공통 블록 뒤에 붙임) |
| --- | --- |
| 허브 | `a small two-story music agency building cut open like a dollhouse, six rooms visible side by side: plum office, walnut recording studio, sage practice room, deep teal auction hall, wine record shelf room, midnight indigo billboard room, night sky behind, warm light glowing from every room` |
| 기획사 사무실 | `cut-away room interior, muted plum walls and floor, a wooden desk with a lamp, a cork bulletin board with pinned artist profile cards, a filing cabinet, a window with moonlight` |
| 녹음실 | `cut-away room interior, warm walnut brown walls with acoustic foam panels, a vocal booth with a condenser microphone behind glass, a mixing console with glowing teal LEDs, an amber ON AIR lamp` |
| 연습실 | `cut-away room interior, sage olive walls, a large wall mirror, wooden floor stripes, a ballet barre, a speaker and a metronome` |
| FA 시장 | `cut-away auction hall interior, deep teal walls with gold banners, a wooden auction podium with a gavel under a spotlight, a schedule board on the wall` |
| 음반 진열장 | `cut-away room interior, wine colored walls, wall shelves filled with vinyl records, a turntable on a cabinet, a framed gold record, soft indirect shelf lighting` |
| 전광판 | `cut-away room interior, midnight indigo walls, a huge wall screen showing glowing amber bar charts, a small ranking kiosk` |
| 시설 레벨업 | 같은 방 프롬프트에 `level 2: more equipment, plants and lights` / `level 3: premium equipment, decorated, busier and brighter` 추가 |

### 6.3 상호작용 오브젝트

`single object, [오브젝트 설명], [방 색] accents, soft amber rim glow indicating it is interactive, centered, 512x512` + 공통 블록

예: `single object, a vintage condenser microphone in a small vocal booth, walnut brown accents, soft amber rim glow indicating it is interactive, centered, 512x512`

### 6.4 아티스트 카드

````text
half-body portrait of a fictional young musician, [성별·헤어·의상], holding [세션 소품],
semi-realistic anime illustration, soft cel shading, warm desk-lamp key light from upper left,
cool blue rim light from right, dark navy background with soft studio bokeh, 4:5 portrait,
consistent character design, game card art, no text
````

- 경매 아티스트: `stylish stage outfit, a few warm amber bokeh lights` 추가
- 제외: `text, logo, watermark, real celebrity likeness, extra fingers, cropped head`

### 6.5 앨범 커버

````text
album cover art for a [ballad / R&B] song, [분위기: tender late-night longing / smooth neo-soul groove],
minimal abstract composition, a vinyl record motif, grainy print texture,
palette of deep navy with [rose #E8A0B4 / periwinkle #9DB0FF] accents and a warm amber highlight,
square, no text, no letters
````

### 6.6 아이콘

````text
3D rendered game UI icon of [대상], soft clay material, rounded chunky shape,
cream and warm amber palette with [청록 / 방 색] accent, same upper-left warm key light,
soft drop shadow, centered on transparent background, 256x256, no text
````

- 48종 모두 같은 프롬프트에 대상만 바꿔 만든다. 목록은 화면 시안 캔버스의 "아이콘 에셋 목록".

### 6.7 음원 (해금 곡 · 스템)

| 항목 | 발라드 (tier 1) | R&B (tier 1) |
| --- | --- | --- |
| BPM · 박자 | 72 BPM · 4/4 (🟡) | 90 BPM · 4/4 (🟡) |
| 조성 | E♭ 장조 (🟡) | F 단조 (🟡) |
| 길이 | 16마디 루프 (약 53초) | 16마디 루프 (약 43초) |
| 스템 | 보컬 / 피아노 / 스트링 / 드럼 | 보컬 / 신스패드 / 베이스 / 드럼 |
| 분위기 | 늦은 밤의 그리움, 잔잔하게 시작해 후렴에서 벅차게 | 부드러운 네오소울 그루브, 따뜻하고 여유 있게 |

공통 프롬프트 (음악 생성 도구):

````text
[Korean ballad / smooth neo-soul R&B], [72 / 90] BPM, 4/4, key of [E-flat major / F minor],
16-bar seamless loop, late-night cozy studio mood, clean mix with clearly separated
[vocals, piano, strings, soft drums / vocals, warm synth pad, round bass, laid-back drums],
no fade-in, no fade-out, stems must start on beat 1 together
````

- 스템은 생성 후 DAW에서 같은 BPM 그리드에 맞추고, 4개를 같은 길이로 내보낸다 ([에셋 목록 제작 규칙](../09-assets/asset-list.md#2-제작-규칙)).
- 휴대폰 스피커에서 각 세션을 켜고 끌 때 차이가 들리는지 반드시 들어 본다. 베이스는 중음역도 조금 살려 둔다.

### 6.8 영상 (해금 보상 씬 · 진엔딩)

| 장면 | 연출 (3컷 구성) |
| --- | --- |
| 보상 씬 (장르별) | ① 녹음실 조명이 하나씩 꺼지고 무대 조명이 켜짐 → ② 4세션 아티스트 실루엣이 연주, 장르 색 빛이 퍼짐 → ③ LP가 돌며 곡 제목과 "해금 완료" |
| 진엔딩 | ① 허브 건물 전체가 밤하늘 아래 줌 아웃 → ② 지금까지 해금한 곡의 커버가 하나씩 진열장에 꽂힘 → ③ 기획사 이름과 크레딧 |

- 영상 첫 프레임과 마지막 프레임은 게임 화면 색(남색 배경)으로 맞춰, 전환이 튀지 않게 한다.

## 7. 화면별 적용 요약

| 화면 | 컨셉 적용 포인트 |
| --- | --- |
| 메인 허브 | 밤하늘 아래 방 6개가 각자 다른 색의 따뜻한 빛. 진행 중인 방은 창이 깜빡이고, 완료된 방은 청록 빛 |
| 방 내부 | 왼쪽은 3D 방, 오른쪽은 어두운 패널. 누를 수 있는 오브젝트에만 앰버 테두리 빛 |
| 세션 슬롯 보드 | 이 게임의 얼굴. 채운 슬롯마다 청록 이퀄라이저가 움직이고 소리가 더해짐. 빈 슬롯은 회색 점선과 무음 |
| 발매 결과 · 해금 | 평소에는 차분한 카드, 해금 때만 앰버 도장과 화면 번쩍임. 대비가 클수록 보상이 커 보인다 |
| 경매 | 남은 시간이 1분 미만이면 타이머가 코랄로 바뀌고 초 단위로 깜빡임. 카드 이름 옆 잠재력 배지(S 앰버, A 틸, B·C 회색 테두리)로 입찰 판단을 돕는다 |
| 돌아온 사이 요약 | 허브를 어둡게 덮는 모달. 줄마다 아이콘 색으로 종류를 구분(완료 틸, 재화·경매 앰버)하고, 주요 버튼은 "모두 확인" 하나 |
| 어드민 | 게임과 분리된 밝은 관리자 테마(흰 바탕, 파란 강조). 게임 컨셉은 적용하지 않음 |

## 8. 선택이 필요한 항목

아래는 디자인만으로 끝나지 않고 **요구사항이나 게임 규칙이 바뀌는 항목**이다. C1·C2·C6은 2026-11-30에 추천안대로 확정했고(✅), C3~C5는 결정을 기다린다(🔶). 화면정의서 [9장 UX 개선 설계](screen-list.md#9-ux-개선-설계)에도 같은 번호로 표시했다.

| # | 항목 | 바뀌는 것 | 추천 | 결정 |
| --- | --- | --- | --- | --- |
| C1 | 경매 아티스트 "잠재력 등급"(S·A·B) 표시 | 성장 한계 비공개 결정을 일부 공개로 | 표시. 입찰 근거가 생기고 경매 긴장감이 커짐. 정확한 수치는 계속 숨김 | ✅ 추천안 채택 (2026-11-30) |
| C2 | 앱 밖 푸시 알림 (경매 개장 5분 전) | 알림 범위, 서버에 푸시 연동 추가 | 시연 뒤로 미룸. 3주 범위에서는 앱 안 알림만 | ✅ 추천안 채택 (2026-11-30) |
| C3 | 아이템 용도: 제작·훈련 시간 단축권 | 아이템에 실제 쓰임새가 생김 (지금은 어드민 지급용만) | 채택. 어드민 지급·우편 보상의 의미가 생김 | 🔶 대기 |
| C4 | 일일 목표(퀘스트) 3개 | 새 기능 | 이번 범위 제외. 대신 허브에 "다음 목표" 카드로 대체 (규칙 변경 없음) | 🔶 대기 |
| C5 | 발매 곡명 | 자동 생성 + 발매 때 변경 가능 (🟡 결정 대기 중) | 자동 생성 + 변경 가능 | 🔶 대기 |
| C6 | 게스트 경매 참여 | 권한 정책 TBD 해소 | 허용. 시연 진입 장벽을 낮춤 | ✅ 추천안 채택 (2026-11-30) |

- **C1 세부:** 등급은 경매 아티스트만이 아니라 모든 아티스트에 붙인다(S·A·B·C). 경매로 데려온 아티스트의 등급이 영입 뒤 사라지면 어색하기 때문이다. 경매 아티스트는 S·A·B, 일반 영입은 B·C다. 배지 색은 S 앰버 `#F5B544`(글자 `#1A1406`), A 틸 `#4FD1C5`(글자 `#0B2522`), B·C 회색 테두리 `#4A5068`(글자 `#F2F0EA`)이다. 색만으로 구분하지 않도록 배지에 글자 "잠재력 S"를 함께 쓴다.
- **C6 세부:** 게스트가 첫 낙찰을 받으면 결과 화면에서 Google 계정 연동을 한 번 권유한다. 기기를 바꾸면 낙찰한 아티스트가 사라질 수 있기 때문이다.
