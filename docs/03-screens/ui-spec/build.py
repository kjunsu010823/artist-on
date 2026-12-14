"""data.py와 measure.json으로 명세서를 만든다: README.md(표), ui-spec.pdf(인쇄용).
사용: python measure.py && python build.py   (Chrome, Pillow, PyMuPDF 필요)"""
import html, json, pathlib, re, subprocess, tempfile
import pymupdf
from PIL import Image
from data import SCREENS, HUD_IN, ERRORS, J

here = pathlib.Path(__file__).resolve().parent
M = json.loads((here / "measure.json").read_text("utf8"))
chrome = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
VERSION, DATE = "1.0", "2026-12-14"

# ---------------------------------------------------------------- 공통 내용 (PDF와 README가 같이 쓴다)
READ = [
    "좌표는 왼쪽 위가 (0, 0)이고 단위는 Unity 캔버스 유닛이다. 기준 해상도 1280×720, match 0.5에서 가로 화면은 1413×652, 세로 화면은 652×1413이다(2340×1080 휴대폰).",
    "`x, y`는 요소의 왼쪽 위, `w×h`는 폭과 높이다. 시안에서 자동으로 잰 값이라 글자 폭은 Unity에서 조금 다를 수 있다.",
    "그림의 분홍 번호는 표의 번호와 같다. 분홍 선은 설명용이고 화면에는 나오지 않는다.",
    "모양에 적은 `24 Bold · Ink`는 글자 크기 24, 굵게, Ink 색이라는 뜻이다. 요소 안의 첫 글자 기준이다.",
    "허브의 방 네 개는 이름표 자리를 적었다. 누르는 곳은 방 그림 전체다.",
    "값은 서버 응답의 필드 이름이거나 계산식이다. 그림 속 숫자와 이름은 예시다.",
    "휴대폰 크기가 달라지면 HUD는 위, 주 버튼 줄은 아래, 좌우 여백 20은 고정하고 가운데 영역만 늘거나 줄인다.",
]
COLORS = [
    ("Bg", "#0F1117", "화면 바탕"), ("Surface", "#1A1D27", "카드 면 (94%)"), ("Raised", "#242836", "보조 버튼 · 고른 탭"),
    ("Line", "#2A2E3D", "카드 외곽선"), ("LineStrong", "#4A5068", "버튼 외곽선"), ("Track", "#0B0D12", "막대 바탕"),
    ("Ink", "#F2F0EA", "본문 글자"), ("Muted", "#A9ADBD", "보조 글자"), ("Disabled", "#8A8FA3", "잠긴 글자"),
    ("Amber", "#F5B544", "주 버튼 · 선택 · 재화"), ("Teal", "#4FD1C5", "통과 · 진행 중 · 소리"), ("Coral", "#FF9B8F", "모자람 · 오류 글자"),
    ("Alert", "#E5484D", "숫자 배지"), ("Ballad", "#E8A0B4", "발라드"), ("Rnb", "#9DB0FF", "R&B"),
]
TYPE = [
    ("Display", "Black Han Sans", "38~92", "곡 제목 · 시간 · 축하 문구. 정해진 문구와 숫자에만"),
    ("Heading", "IBM Plex Sans KR Bold", "32 (세로 26)", "화면 제목 · 패널 제목"),
    ("Title", "IBM Plex Sans KR Bold", "26", "카드 제목"),
    ("Body", "IBM Plex Sans KR", "24", "본문 · 높이 72 버튼"),
    ("Caption", "IBM Plex Sans KR", "20", "보조 설명 · 높이 60 버튼. 이보다 작은 글자는 쓰지 않는다 (배지 숫자만 18)"),
]
PARTS = [
    ("주 버튼", "높이 72, 반지름 14, 앰버 그라데이션 #FFCB6B → #F0A92E, 아래 그림자 5 #A8701A, 글자 AmberInk", "한 화면에 하나. 지금 가장 해야 할 일"),
    ("보조 버튼", "높이 72, Raised 면, LineStrong 외곽선 2", "다른 길. 여러 개 가능"),
    ("소리 버튼", "높이 72, 틸 12% 면, Teal 외곽선 2", "듣기 · 멈추기에만"),
    ("잠긴 버튼", "높이 72, 점선 외곽선 2, 자물쇠 아이콘, Disabled 글자", "누르면 이유를 다시 알려 준다. 이유는 늘 글자로도 보인다"),
    ("글자 버튼", "면 없음, Muted 글자 20", "제작 취소 · 로그아웃 · 모두 읽음"),
    ("아이콘 버튼", "64×64, 반지름 14, 아이콘 32", "뒤로 · 닫기 · HUD"),
    ("카드", "Surface 면, Line 외곽선 1.5, 반지름 18. 고르면 Amber 외곽선 2", "누르면 4 내려간다"),
    ("알약", "높이 40, 반지름 20, 글자 20 Bold", "상태 한 마디. 누르지 않는 정보"),
    ("잠재력 배지", "S = 앰버 면, A = 틸 면, B · C = 외곽선", "첫 영입 · 영입 · 명단 · 경매에서 같은 모양"),
    ("막대", "높이 12, 반지름 6, 바탕 Track, 채움 Teal(통과) · Coral(미달) · Amber(경험치)", "기준이 있으면 흰 세로선"),
    ("랭크 4칸", "20×8, 간격 4. 입문 1칸 · 실무 2칸 · 숙련 3칸 · 전문 4칸", "오른쪽에 랭크 이름"),
    ("패널", "가로: 오른쪽에서 폭 540~640. 세로: 아래에서 위로. 반지름 26", "바깥을 눌러도 닫힌다. 안의 주 버튼은 맨 아래"),
]
RULES = [
    ("누르는 크기", "보이는 버튼은 높이 60~72, 눌리는 영역은 82×76 이상(48×45dp). 모자라면 raycastPadding으로 넓힌다"),
    ("뒤로 가기", "화면은 왼쪽 위 ←, 패널은 오른쪽 위 ×. 휴대폰의 뒤로 가기도 같은 동작. 허브에서는 아무 동작도 하지 않는다 (지금과 같다)"),
    ("확인 창", "돈이 나가거나 잃는 것에만: 영입 · 입찰 · 시설 개선 · 지금 교체 · 제작 취소 · 게스트 로그아웃"),
    ("요청 중", "누른 버튼을 바로 잠근다. 0.3초 안에 끝나면 표시하지 않고, 넘으면 버튼 글자를 '…하는 중'으로 바꾼다"),
    ("불러오는 중", "0.3초가 넘으면 카드 자리에 회색 덩어리를 보여 준다. 빙글빙글 도는 표시는 쓰지 않는다"),
    ("비었을 때", "아이콘 + 한 문장 + 갈 곳 버튼 하나"),
    ("오류", "서버 문구를 그대로 쓰고 다음 행동을 붙인다. 돈을 쓰는 요청은 자동으로 다시 보내지 않는다"),
    ("색과 뜻", "색만으로 알리지 않는다. 통과 ✓ · 미달 × · 잠김 자물쇠를 함께 그린다"),
    ("움직임", "누름 즉시, 패널 0.2초, 넣기 0.25초, 숫자 0.4초, 도장 0.3초. 2초가 넘는 연출은 눌러서 건너뛴다"),
    ("안전 영역", "Screen.safeArea 안에만 글자와 버튼을 둔다. 배경 그림은 화면 끝까지 채운다"),
    ("숨길 정보", "성장 한계는 숫자로 쓰지 않는다. 해금 전 곡 제목은 ???"),
    ("시간", "mm:ss, 1시간이 넘으면 hh:mm:ss. 받은 순간부터 화면에서 줄이고 0이 되면 한 번 다시 부른다"),
]
GOALS = [
    ("FIRST_RECRUIT", "아티스트 없음", "첫 멤버를 만나요", "영입하기"),
    ("RELEASE", "녹음 끝남", "녹음이 끝났어요", "발매하기"),
    ("RECORDING", "녹음 중", "{장르} {n}번째 곡 해금", "녹음 보러 가기"),
    ("FIRST_SONG", "발매한 적 없음", "첫 곡을 만들어요", "곡 만들러 가기"),
    ("EARN", "RECRUIT · UPGRADE_OFFICE · CHALLENGE에 쓸 재화 부족", "재화 {have} / {need}", "일감 구하기"),
    ("RECRUIT", "4명 미만, 정원 남음", "멤버 {have} / 4", "영입하기"),
    ("AGENCY_LEVEL", "정원이 찼고 기획사 레벨 부족", "기획사 경험치 {have} / {need}", "곡 만들러 가기"),
    ("UPGRADE_OFFICE", "정원이 찼고 레벨은 충분", "기획실을 넓혀요", "시설 개선"),
    ("TRAIN", "최고 평점이 기준보다 낮음", "평점 {have} / {need}", "훈련하기"),
    ("CHALLENGE", "기준을 넘길 수 있음", "{장르} {n}번째 곡 해금 도전", "곡 만들러 가기"),
]
SERVER = [
    ("GET /api/v1/hub/hud", "agencyName · agencyLevel · agencyExp · levelStartExp · nextLevelExp · artistCount · artistCapacity", "SCR-002 · 021", "준수"),
    ("GET /api/v1/hub/hud", "activities[]: kind · artistName · title · totalSeconds · remainingSeconds · done", "SCR-002 · 방 4개", "준수"),
    ("GET /api/v1/hub/hud", "goal: code · have · need · cost · genreName · unlockOrder. 없으면 null", "SCR-002", "준수"),
    ("GET /api/v1/gigs", "artists[].potentialGrade", "SCR-007 · 028", "세영"),
]
DIFF = [
    ("HUD", "집 아이콘을 없애고 ← 한 단계 뒤로만 둔다", "허브까지는 뒤로 1~2번이면 간다"),
    ("HUD", "묶인 재화는 경매 화면에서만 보인다 (UX-08)", "다른 화면에서는 쓰지 않는 값이다"),
    ("HUD", "지금 나오는 곡과 남은 시간을 허브 카드로 옮긴다", "좁은 HUD에 다섯 가지를 넣지 않는다"),
    ("SCR-024 · 025", "FA 시장과 진열장은 방으로 만들지 않고 허브 카드에서 SCR-005 · 014를 바로 연다", "방 안에서 할 일이 하나뿐이다"),
    ("SCR-028 · 029", "일감 배정과 대기실에 번호를 새로 붙인다 (제안)", "지금 정의서에 번호가 없다"),
    ("훈련 · 일감", "시작 확인 창을 없앤다 (제안)", "비용과 시간이 버튼 옆에 늘 보인다"),
    ("UX-10 · 11 · 12", "PC 화면, 글자 크기 · 움직임 줄이기, 진동은 다음 범위", "이번 범위는 휴대폰 화면"),
]
CHECK = [
    "가로 2340×1080, 세로 1080×2340, 16:9(1920×1080)에서 글자가 잘리거나 겹치지 않는다",
    "주 버튼은 한 화면에 하나이고, 세로에서는 맨 아래에 있다",
    "20보다 작은 글자가 없다 (배지 숫자 18 제외)",
    "모든 버튼이 48×45dp 이상 눌린다",
    "상태 표의 모든 상태를 한 번씩 띄워 보았다",
    "버튼을 빠르게 두 번 눌러도 요청은 한 번만 간다",
    "휴대폰 뒤로 가기가 ← · ×와 같다",
    "인터넷을 끊었다 켜도 화면이 멈추지 않는다",
    "성장 한계와 해금 전 곡 제목이 보이지 않는다",
    "자동 테스트가 찾는 물건 이름(뒤로, + 아티스트 투입 등)을 그대로 두었다",
]
NOT_HERE = "SCR-016 차트와 SCR-026 트렌드는 보류, SCR-101~103 운영 웹은 바뀌지 않아 이 문서에 없다."


def title(s): return f"{s['id']} {s['sub']}"
def pos(r, p): return f"{r['x']}, {r['y']} · {r['w']}×{r['h']}" if r else ("세로에서는 숨김" if p == "P" else "—")
def rows(name, items):
    for n, (i, l, p) in enumerate(zip(items, M[f"{name}-L"], M[f"{name}-P"]), 1):
        look = (l or p or {}).get("look", "")
        if l and p and l["look"].split(" · ")[0] != p["look"].split(" · ")[0]: look += f" (세로 {p['look'].split(' · ')[0]})"
        yield n, i[0], pos(l, "L"), pos(p, "P"), look, i[2], i[3]


# ---------------------------------------------------------------- README.md
def md():
    o = []
    def table(head, body):
        o.append("| " + " | ".join(head) + " |"); o.append("| " + " | ".join("---" for _ in head) + " |")
        for r in body: o.append("| " + " | ".join(str(c).replace("|", "\\|") or " " for c in r) + " |")
        o.append("")
    def slug(t): return re.sub(r"-+", "-", re.sub(r"[^\w\- ]", "", t.lower()).replace(" ", "-"))
    o += ["# 화면 UI/UX 디자인 명세서", "",
          f"음악 타이쿤 · 버전 {VERSION} · {DATE} · 담당 김준수, 안세영", "",
          "화면마다 요소의 위치, 크기, 모양, 동작, 값과 상태별 문구를 적었다. **인쇄용은 [ui-spec.pdf](ui-spec.pdf)** 이고 내용은 같다. "
          "왜 이렇게 바꾸는지는 [UI/UX 개선 설계](../ui-redesign.md), 서버 값과 작업 순서는 [상세 설계](../ui-redesign-detail.md)에 있다.", "",
          "## 읽는 법", ""] + [f"- {r}" for r in READ] + ["", "## 화면 목록", ""]
    table(["화면", "담당", "목적", "Unity 파일"], [(f"[{title(s)}](#{slug(title(s))})", s["owner"], s["goal"], f"`{s['file']}`") for s in SCREENS])
    o += [NOT_HERE, "", "## 화면정의서와 다른 점", "", "두 사람이 확인해야 하는 항목이다.", ""]
    table(["대상", "바뀌는 것", "이유"], DIFF)
    o += ["## 공통 규칙", "", "### 색", ""]; table(["이름", "값", "쓰임"], [(a, f"`{b}`", c) for a, b, c in COLORS])
    o += ["### 글자", ""]; table(["이름", "글꼴", "크기", "쓰임"], TYPE)
    o += ["### 부품", "", "![디자인 시스템](../ui-redesign/compare/system.jpg)", ""]; table(["부품", "모양", "쓰는 법"], PARTS)
    o += ["### 동작", ""]; table(["항목", "규칙"], RULES)
    o += ["### 공용 HUD", "", "모든 화면의 맨 위 한 줄, 높이 84. 허브에서는 1·2번 자리에 기획사 카드가 온다.", "", "![HUD](images/hud-L.jpg)", ""]
    H = ["번호", "요소", "가로 (x, y · w×h)", "세로 (x, y · w×h)", "모양", "동작 · 규칙", "값"]
    table(H, rows("hud", HUD_IN))
    o += ["### 다음 목표", "", "서버가 위에서부터 처음 맞는 것 하나를 골라 보낸다. 허브 카드와 버튼이 이 값을 쓴다.", ""]
    table(["code", "조건", "카드 문구", "버튼"], [(f"`{a}`", b, c, d) for a, b, c, d in GOALS])
    o += ["### 서버에 새로 필요한 값", ""]; table(["API", "필드", "쓰는 화면", "담당"], [(f"`{a}`", b, c, d) for a, b, c, d in SERVER])
    def pair(name, alt): return f'<img src="images/{name}-L.jpg" alt="{alt} 가로" width="680"> <img src="images/{name}-P.jpg" alt="{alt} 세로" width="145">'
    group = None
    for s in SCREENS:
        if s["group"] != group: group = s["group"]; o += [f"## {group}", ""]
        o += [f"### {title(s)}", "", s["goal"], "", pair(s["mock"], title(s)), "",
              f"- **담당** {s['owner']} · `{s['file']}`", f"- **들어오는 곳** {s['enter']}", f"- **나가는 곳** {s['exit']}",
              "- **API** " + " · ".join(f"`{a}`" for a in s["api"]), f"- **움직임** {s['motion']}", ""]
        table(H, rows(s["mock"], s["items"]))
        o += ["**상태**", ""]; table(["상태", "조건", "보이는 것", "문구", "주 버튼"], s["states"])
        for v in s.get("variants", []):
            o += [f"#### {v['title']} — {s['sub']}", "", pair(v["mock"], v["title"]), ""]
            if v["items"]: table(H, rows(v["mock"], v["items"]))
    o += ["## 오류 코드와 화면", ""]; table(["화면", "코드", "HTTP", "화면이 하는 일"], [(a, f"`{b}`", c, d) for a, b, c, d in ERRORS])
    o += ["## 완료 확인", ""] + [f"- [ ] {c}" for c in CHECK] + ["", "## 다시 만들기", "",
          "`data.py`가 내용, `measure.py`가 번호 그림과 위치, `build.py`가 이 문서와 PDF를 만든다. 시안은 `../ui-redesign/src`에 있다.", "",
          "```bash", "python measure.py        # 시안이 바뀌었을 때", "python build.py", "```", ""]
    (here / "README.md").write_text("\n".join(o), "utf8", newline="\n")


# ---------------------------------------------------------------- PDF
E = html.escape
def rich(t): return re.sub(r"`(.+?)`", r"<code>\1</code>", E(t))
def T(head, body, cls=""):
    h = "".join(f"<th>{c}</th>" for c in head)
    b = "".join("<tr>" + "".join(f"<td>{c}</td>" for c in r) + "</tr>" for r in body)
    return f'<table class="{cls}"><thead><tr>{h}</tr></thead><tbody>{b}</tbody></table>'
def plain(head, body, cls=""): return T(head, [[rich(str(c)) for c in r] for r in body], cls)
def who(s): return f'<span class="who {"j" if s["owner"] == J else "y"}">{s["owner"]}</span>'
def img(name, p): return f'<img src="{(here / "images" / f"{name}-{p}.jpg").as_uri()}">'
def items(name, its):
    return T(["", "요소", "가로 x, y · w×h", "세로 x, y · w×h", "모양", "동작 · 규칙", "값"],
             [[f'<i class="n">{n}</i>', f"<b>{E(a)}</b>", E(l), E(p), E(k), E(d), E(v)] for n, a, l, p, k, d, v in rows(name, its)], "items")

def flow(tmp):
    """화면 흐름도. 칸 = (열, 행)."""
    W, H, DX, DY, TOP = 31, 14.3, 40.2, 22.6, 8
    N = {"summary": (0, 0, "SCR-027 요약", "j"), "login": (0, 1, "SCR-001 로그인", "j"), "name": (0, 2, "SCR-001 이름 입력", "j"), "tutorial": (0, 3, "SCR-020 첫 안내", "y"),
         "hub": (1, 2, "SCR-002 허브", "y"), "office": (2, 0, "SCR-021 기획실", "y"), "room": (2, 1, "SCR-022 녹음실", "y"), "practice": (2, 2, "SCR-023 연습실", "y"),
         "lounge": (2, 3, "SCR-029 대기실", "y"), "auction": (2, 5, "SCR-005 경매", "y"), "showcase": (2, 6, "SCR-014 음반 진열장", "j"),
         "recruit": (3, 0, "SCR-004 영입", "y"), "board": (3, 1, "SCR-009·010 곡 제작", "j"), "training": (3, 2, "SCR-008 훈련", "y"), "gig": (3, 3, "SCR-028 일감", "y"),
         "roster": (3, 4, "SCR-007 명단", "y"), "bid": (3, 5, "SCR-006 입찰", "y"), "facilities": (4, 0, "SCR-003 시설", "y"), "progress": (4, 1, "SCR-011 제작 진행", "j"),
         "result": (5, 1, "SCR-012 발매 결과", "j"), "reward": (6, 1, "SCR-013 해금 보상", "j"), "ending": (6, 0, "SCR-015 진엔딩", "j"),
         "mail": (4, 3.75, "SCR-018 우편함", "y"), "notification": (5, 3.75, "SCR-017 알림함", "y"), "settings": (4, 4.75, "SCR-019 설정", "j")}
    x = lambda n: N[n][0] * DX; y = lambda n: N[n][1] * DY + TOP
    L = lambda n: (x(n), y(n) + H / 2); R = lambda n: (x(n) + W, y(n) + H / 2); U = lambda n: (x(n) + W / 2, y(n)); D = lambda n: (x(n) + W / 2, y(n) + H + 4.2)
    paths, labels = [], []
    def go(*pts, c="#5B6277", both=False):
        i = {"#5B6277": "a", "#C4483A": "r"}[c]
        paths.append(f'<path d="M' + " L".join(f"{a:.2f} {b:.2f}" for a, b in pts) + f'" fill="none" stroke="{c}" stroke-width=".45" marker-end="url(#{i})"' + (f' marker-start="url(#{i}s)"' if both else "") + "/>")
    def say(a, b, t, c="#5B6277"): labels.append(f'<span style="left:{a:.1f}mm;top:{b:.1f}mm;color:{c}">{t}</span>')
    go(U("login"), D("summary")); go(D("login"), U("name")); go(D("name"), U("tutorial"))
    bx = DX - 5.6
    go(R("login"), (bx, R("login")[1]), (bx, L("hub")[1] - 3), (DX, L("hub")[1] - 3))
    go(R("summary"), (bx + 2, R("summary")[1]), (bx + 2, L("hub")[1] - 5.2), (DX, L("hub")[1] - 5.2))
    go(R("tutorial"), (bx, R("tutorial")[1]), (bx, L("hub")[1] + 3), (DX, L("hub")[1] + 3))
    say(.6, y("login") + H + 4.3, "기획사 없음"); say(bx - 3.2, y("login") + H + 4.3, "있음")
    vx = 2 * DX - 4.6
    for n in ("office", "room", "practice", "lounge", "auction", "showcase"):
        go(R("hub"), (vx, R("hub")[1]), (vx, L(n)[1]), L(n)) if n != "practice" else go(R("hub"), L(n))
    for a, b in (("office", "recruit"), ("room", "board"), ("practice", "training"), ("lounge", "gig"), ("auction", "bid"), ("board", "progress"), ("progress", "result"), ("result", "reward")): go(R(a), L(b))
    lx = 3 * DX - 4.6
    go(R("lounge"), (lx, R("lounge")[1]), (lx, L("roster")[1]), L("roster"))
    go(U("office"), (U("office")[0], 2.6), (U("facilities")[0], 2.6), U("facilities")); say(U("recruit")[0] - 14, -1.2, "시설 개선 (기획실 · 녹음실 · 연습실)")
    go(U("reward"), D("ending")); say(x("reward") + W / 2 + 2.6, y("ending") + H + 4.2, "6곡 해금")
    red = "#C4483A"
    go(D("result"), (D("result")[0], R("training")[1]), R("training"), c=red); say(x("progress") + 4, R("training")[1] - 4.4, "기준 미달 → 훈련하러 가기", red)
    gx = 4 * DX - 4.6
    go((R("board")[0], R("board")[1] + 4), (gx, R("board")[1] + 4), (gx, R("gig")[1]), R("gig"), c=red); say(gx + .8, R("gig")[1] - 6.2, "제작비 부족 → 일감", red)
    go(R("showcase"), (U("reward")[0], R("showcase")[1]), D("reward")); say(x("bid"), R("showcase")[1] - 4.2, "보상 씬 다시 보기")
    box = []
    for n, (c, r, t, o) in N.items():
        im = Image.open(here.parent / f"ui-redesign/images/{n}-L.jpg"); im.thumbnail((430, 430)); im.save(pathlib.Path(tmp) / f"t-{n}.jpg", quality=80)
        box.append(f'<div class="nd {o}" style="left:{x(n)}mm;top:{y(n)}mm"><img src="t-{n}.jpg"><b>{t}</b></div>')
    gy = 3.75 * DY + TOP - 7
    hud = f'<div class="hudbox" style="left:{4 * DX - 2.4}mm;top:{gy}mm;width:{2 * DX - 4.4}mm;height:{2 * DY + 3.6}mm"><b>어느 화면에서든 위쪽 HUD로</b></div>'
    mk = "".join(f'<marker id="{i}{s}" viewBox="0 0 6 6" refX="{"5.4" if not s else ".6"}" refY="3" markerWidth="5" markerHeight="5" orient="auto"><path d="{"M0 0L6 3L0 6z" if not s else "M6 0L0 3L6 6z"}" fill="{c}"/></marker>' for i, c in (("a", "#5B6277"), ("r", red)) for s in ("", "s"))
    return f'<div class="flow">{hud}<svg viewBox="0 -2 273 170" style="left:0;top:-2mm;width:273mm;height:170mm"><defs>{mk}</defs>{"".join(paths)}</svg>{"".join(box)}{"".join(labels)}</div>'

CSS = """
@page{size:297mm 210mm;margin:13mm 12mm 12mm;@bottom-right{content:counter(page);font:600 8pt 'IBM Plex Sans KR';color:#5B6277}@bottom-left{content:'음악 타이쿤 · 화면 UI/UX 디자인 명세서';font:8pt 'IBM Plex Sans KR';color:#5B6277}}
@page cover{margin:0;@bottom-right{content:none}@bottom-left{content:none}}
*{box-sizing:border-box;margin:0}body{font:9pt/1.45 'IBM Plex Sans KR';color:#171922;-webkit-print-color-adjust:exact;word-break:keep-all;overflow-wrap:anywhere}
code{font:8.4pt Consolas,'IBM Plex Sans KR',monospace;background:#EEF0F4;border-radius:2px;padding:0 1mm}
.cover{page:cover;height:209.5mm;position:relative;background:#0F1117;color:#F2F0EA;overflow:hidden;break-after:page}
.cover img{position:absolute;height:124mm;border-radius:3mm;border:.4mm solid #4A5068}
.cover .tx{position:absolute;left:18mm;top:56mm;width:94mm}.cover h1{font:400 42pt/1.14 'Black Han Sans';margin-bottom:7mm}.cover p{font-size:12.5pt;color:#C9CCD8;line-height:1.6}
.cover .mt{position:absolute;left:18mm;bottom:20mm;font-size:10.5pt;color:#A9ADBD;line-height:1.7}
.pg{break-before:page}h2{font-size:17pt;font-weight:700;line-height:1.25;margin-bottom:4mm}h3{font-size:11.5pt;font-weight:700;margin:5.5mm 0 2mm;break-after:avoid}h2+h3{margin-top:0}
.lead{margin-bottom:3mm;max-width:210mm}ul{padding-left:4.5mm}li{margin:.9mm 0}
table{width:100%;border-collapse:collapse;font-size:8.4pt;line-height:1.4}th{text-align:left;font-weight:600;color:#4B5166;border-bottom:.5mm solid #171922;padding:1mm 1.6mm 1mm 0;vertical-align:bottom;white-space:nowrap}
td{border-bottom:.2mm solid #D5D8E0;padding:1.35mm 1.6mm 1.35mm 0;vertical-align:top}tr{break-inside:avoid}thead{display:table-header-group}
.items td:nth-child(1){width:7mm}.items td:nth-child(2){width:31mm}.items td:nth-child(3),.items td:nth-child(4){width:34mm;font-variant-numeric:tabular-nums;white-space:nowrap}.items td:nth-child(5){width:40mm;color:#4B5166}.items td:nth-child(7){width:52mm;color:#4B5166}
.n{display:inline-block;width:4.6mm;height:4.6mm;border-radius:50%;background:#D81468;color:#fff;font:700 7.4pt/4.6mm 'IBM Plex Sans KR';text-align:center}
.states td:nth-child(1){width:30mm;font-weight:700}.states td:nth-child(2){width:56mm}.states td:nth-child(4){width:62mm}.states td:nth-child(5){width:36mm}
.hd{display:flex;align-items:baseline;gap:4mm;margin-bottom:3mm}.hd h2{margin:0}.hd p{flex:1;color:#4B5166;font-size:10pt}
.who{display:inline-block;border-radius:5mm;padding:.2mm 2.6mm;font-size:8pt;font-weight:700;white-space:nowrap}.who.j{background:#FBE3B4;color:#5A3A00}.who.y{background:#C4EEEA;color:#07433D}
.shots{display:flex;gap:4mm;margin-bottom:4mm}.shots img{height:100%;border-radius:2mm}
.scr{display:grid;grid-template-columns:196mm 73mm;gap:4mm}.scr img{width:100%;border-radius:2mm;display:block}.scr .meta{margin-top:5mm}
.meta{display:grid;grid-template-columns:1fr 1fr;gap:4mm 8mm}.meta dt{font-weight:700;font-size:8.6pt;color:#4B5166}.meta dd{margin:0;font-size:9pt}.meta code{display:inline-block;margin:0 1mm .8mm 0}
.var{display:flex;gap:4mm;align-items:flex-start;margin-top:6mm;break-inside:avoid}.var .im{flex:none;display:flex;gap:2.5mm;height:58mm}.var .im img{height:100%;border-radius:1.5mm}.var .tb{flex:1;min-width:0}.var h3{margin-top:0}
.var td:nth-child(1){width:6mm}.var small{display:block;color:#4B5166;font-size:7.6pt}.var td:nth-child(2){width:37mm}
.sw{display:grid;grid-template-columns:repeat(5,1fr);gap:2.6mm 4mm}.sw div{display:flex;gap:2.4mm;align-items:center;font-size:8.4pt;line-height:1.3}.sw i{flex:none;width:11mm;height:11mm;border-radius:2mm;border:.2mm solid #B9BECB}.sw b{display:block}
.two{display:grid;grid-template-columns:1fr 1fr;gap:8mm}.first td:first-child{font-weight:700;white-space:nowrap}
.flow{position:relative;height:164mm;margin-top:1mm}.flow svg{position:absolute;overflow:visible}.nd{position:absolute;width:31mm}.nd img{display:block;width:31mm;height:14.3mm;border-radius:1.2mm;border:.5mm solid #E0A02E}.nd.y img{border-color:#2AA79B}
.nd b{display:block;font-size:7.3pt;line-height:4mm;text-align:center;white-space:nowrap;background:#fff}.flow span{position:absolute;font-size:7.3pt;font-weight:600;white-space:nowrap;background:rgba(255,255,255,.88);line-height:1.25}
.hudbox{position:absolute;border:.3mm dashed #8A90A3;border-radius:2mm;padding:1.4mm 2.4mm;font-size:8pt}
.list td:nth-child(1){width:8mm;text-align:right;padding-right:4mm;font-variant-numeric:tabular-nums}.list a{color:inherit;text-decoration:none;font-weight:700}.list td{padding-top:.75mm;padding-bottom:.75mm}
.key{font-size:8.4pt;font-weight:400}.ck li{list-style:'☐  '}
"""

def page(s, i):
    api = "".join(f"<code>{E(a)}</code>" for a in s["api"])
    files = "".join(f"<code>{E(f)}</code>" for f in s["file"].split(" · "))
    o = f'''<section class="pg" id="s{i}"><div class="hd"><h2>{E(title(s))}</h2><p>{E(s["goal"])}</p>{who(s)}</div>
<div class="scr"><div>{img(s["mock"], "L")}<dl class="meta"><div><dt>들어오는 곳</dt><dd>{E(s["enter"])}</dd></div><div><dt>나가는 곳</dt><dd>{E(s["exit"])}</dd></div>
<div><dt>API</dt><dd>{api}</dd></div><div><dt>Unity 파일</dt><dd>{files}</dd></div><div style="grid-column:span 2"><dt>움직임</dt><dd>{E(s["motion"])}</dd></div></dl></div><div>{img(s["mock"], "P")}</div></div></section>
<section class="pg"><h3>{E(title(s))} · 요소</h3>{items(s["mock"], s["items"])}<h3>상태</h3>{plain(["상태", "조건", "보이는 것", "문구", "주 버튼"], s["states"], "states")}'''
    for v in s.get("variants", []):
        t = T(["", "요소", "동작 · 값"], [[f'<i class="n">{n}</i>', f"<b>{E(a)}</b><small>가로 {E(l)}<br>세로 {E(p.replace('세로에서는 ', ''))}</small><small>{E(k)}</small>", E(d) + (f"<small>{E(x)}</small>" if x else "")]
              for n, a, l, p, k, d, x in rows(v["mock"], v["items"])]) if v["items"] else "<p>카드 자리에 회색 덩어리를 그린다. 자료가 오면 0.15초 동안 바뀐다. 모든 화면이 같은 방식을 쓴다.</p>"
        o += f'<div class="var"><div class="im">{img(v["mock"], "L")}{img(v["mock"], "P")}</div><div class="tb"><h3>{E(s["id"])} · {E(v["title"])}</h3>{t}</div></div>'
    return o + "</section>"

def pdf():
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp:
        tmp = pathlib.Path(tmp); flowmap = flow(tmp)
        shots = "".join(f'<img src="{(here.parent / f"ui-redesign/images/{n}-P.jpg").as_uri()}" style="left:{x}mm;top:{y}mm">' for n, x, y in (("hub", 113, 34), ("board", 174, 50), ("reward", 235, 34))); sysimg = (here.parent / "ui-redesign/compare/system.jpg").as_uri()
        def doc(nums):
            lst = T(["쪽", "화면", "담당", "목적"], [[nums.get(i, ""), f'<a href="#s{i}">{E(title(s))}</a>', who(s), E(s["goal"])] for i, s in enumerate(SCREENS)], "list")
            sw = "".join(f'<div><i style="background:{v}"></i><span><b>{n}</b>{v}<br>{u}</span></div>' for n, v, u in COLORS)
            body = f'''<section class="cover">{shots}<div class="tx"><h1>화면 UI/UX<br>디자인 명세서</h1><p>음악 타이쿤의 화면 {len(SCREENS)}개.<br>무엇을 어디에, 어떤 크기로 그리고<br>누르면 무슨 일이 일어나는지 적었다.</p></div><div class="mt">버전 {VERSION} · {DATE}<br>김준수 · 안세영</div></section>
<section><h2>읽는 법</h2><ul>{"".join(f"<li>{rich(r)}</li>" for r in READ)}</ul>
<h3>화면정의서와 다른 점</h3><p class="lead">두 사람이 확인해야 하는 항목이다. {NOT_HERE}</p>{plain(["대상", "바뀌는 것", "이유"], DIFF, "first")}</section>
<section class="pg"><h2>화면 목록</h2>{lst}</section>
<section class="pg"><div class="hd"><h2>화면 흐름</h2><p class="key">테두리 앰버 = 김준수, 틸 = 안세영. 빨간 선은 막혔을 때 가는 길이다.</p></div>{flowmap}</section>
<section class="pg"><h2>공통 규칙</h2><h3>색</h3><div class="sw">{sw}</div><h3>글자</h3>{plain(["이름", "글꼴", "크기", "쓰임"], TYPE, "first")}</section>
<section class="pg"><h3>부품</h3>{plain(["부품", "모양", "쓰는 법"], PARTS, "first")}</section>
<section class="pg"><h3>부품 모습</h3><img src="{sysimg}" style="height:160mm;border-radius:2mm"></section>
<section class="pg"><h3>동작</h3>{plain(["항목", "규칙"], RULES, "first")}</section>
<section class="pg"><h2>공용 HUD</h2><p class="lead">모든 화면의 맨 위 한 줄, 높이 84. 허브에서는 1 · 2번 자리에 기획사 카드가 온다.</p><div class="shots" style="height:84mm">{img("hud", "L")}{img("hud", "P")}</div>{items("hud", HUD_IN)}</section>
<section class="pg"><h2>다음 목표와 서버 값</h2><h3>다음 목표 규칙</h3><p class="lead">서버가 위에서부터 처음 맞는 것 하나를 골라 보낸다. 허브 카드와 버튼이 이 값을 쓴다.</p>{plain(["code", "조건", "카드 문구", "버튼"], [(f"`{a}`", b, c, d) for a, b, c, d in GOALS])}
<h3>서버에 새로 필요한 값</h3>{plain(["API", "필드", "쓰는 화면", "담당"], [(f"`{a}`", b, c, d) for a, b, c, d in SERVER])}</section>
{"".join(page(s, i) for i, s in enumerate(SCREENS))}
<section class="pg"><h2>오류 코드와 화면</h2>{plain(["화면", "코드", "HTTP", "화면이 하는 일"], ERRORS, "first")}</section>
<section class="pg"><h2>완료 확인</h2><p class="lead">화면 하나를 끝낼 때마다 본다.</p><ul class="ck">{"".join(f"<li>{E(c)}</li>" for c in CHECK)}</ul></section>'''
            return f'<!doctype html><html lang="ko"><meta charset="utf8"><title>음악 타이쿤 화면 UI/UX 디자인 명세서</title><link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Black+Han+Sans&family=IBM+Plex+Sans+KR:wght@400;600;700&display=swap"><style>{CSS}</style>{body}</html>'
        def render(nums):
            (tmp / "a.html").write_text(doc(nums), "utf8")
            subprocess.run([chrome, "--headless=new", "--disable-gpu", "--no-pdf-header-footer", "--allow-file-access-from-files", "--generate-pdf-document-outline",
                            f"--user-data-dir={tmp / 'u'}", f"--print-to-pdf={tmp / 'a.pdf'}", "--virtual-time-budget=30000", (tmp / "a.html").as_uri()], capture_output=True, timeout=300)
            return pymupdf.open(tmp / "a.pdf")
        # 한 번 뽑아 쪽 번호를 찾고, 번호를 넣어 다시 뽑는다
        d = render({})
        firsts = [n for n, pg in enumerate(d, 1) if "들어오는 곳" in pg.get_text()]  # 화면마다 첫 쪽에만 있다
        d.close(); assert len(firsts) == len(SCREENS), (len(firsts), len(SCREENS))
        nums = dict(enumerate(firsts))
        d = render(nums); print("쪽수", len(d)); d.save(here / "ui-spec.pdf", garbage=4, deflate=True); d.close()

if __name__ == "__main__":
    md(); pdf()
    print("크기", round((here / "ui-spec.pdf").stat().st_size / 1e6, 1), "MB")
