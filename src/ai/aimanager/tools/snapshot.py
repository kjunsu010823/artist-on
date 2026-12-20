"""ARTIST ON state tools. The app has no server state yet (ai-manager.md 15.2 AI-2), so it sends a small summary
("snapshot") computed by the game code with each question, and each tool returns one section of it.

The snapshot is untrusted input (AI-4):
- at most MAX_BYTES of JSON
- only the keys in SPEC are kept; a value of the wrong type is dropped, never coerced from text
- every string is checked against a fixed word list (member names, sessions, rooms, grades, songs), so there is no
  free-text field a prompt could be smuggled through

Tool names and section shapes are fixed now. When TS-048 moves the settlement to the server, only the executor changes
(snapshot section -> server GET), not the prompts or the golden set (AI-3).
"""

from __future__ import annotations

import json
import time
from typing import Any

from aimanager.tools.executor import ToolCall, ToolResult
from aimanager.tools.registry import Tool

MAX_BYTES = 8 * 1024
VERSION = 1

GRADES = ("C", "B", "A", "S")
MEMBERS = ("윤하람", "세이지", "플럼", "네이비")
SESSIONS = ("보컬", "피아노", "스트링", "드럼", "신스패드", "베이스")
SKILLS = ("입문", "실무", "숙련", "전문")
ROOMS = ("기획실", "작업실", "연습실", "녹음실", "휴게실")
JOBS = ("대기", "작업실", "연습실", "녹음실", "휴게실")
STAFF = ("매니저", "스카우터", "트레이너", "프로듀서")
GENRES = ("발라드", "R&B")
SONGS = ("첫눈에", "안녕 그대 안녕", "그대 눈에 눈이 와요", "얼어 죽어도 아이스", "Just Right", "불 꺼진 방")
EFFECTS = ("보수", "경험치", "훈련비", "발매량", "운")
PROMOTE_BLOCKS = ("", "최고 등급", "시설 다섯 곳과 매니저 필요", "다음 등급 멤버 필요", "네 명 모두 영입 필요", "승급 비용 부족")
ROOM_BLOCKS = ("", "최고 단계", "기획사 B부터", "기획사 S부터", "개선비 부족")
STAFF_BLOCKS = ("", "첫 멤버 먼저", "기획사 승급 먼저", "기획사 B부터", "비용 부족", "최고 등급")
RELEASE_BLOCKS = ("", "녹음실 없음", "멤버 없음", "휴식 또는 체력 부족", "제작비 부족")
SHORTFALLS = ("", "연습비", "녹음 제작비")  # Agency.Tick missedPayment


class Enum:
    def __init__(self, *values: str):
        self.values = frozenset(values)


INT, NUM, BOOL = "int", "num", "bool"


class Obj(dict):
    pass


class List:
    def __init__(self, item: Any, max_len: int):
        self.item = item
        self.max_len = max_len


GRADE, GRADE_OR_NONE = Enum(*GRADES), Enum("없음", *GRADES)
MEMBER, MEMBER_OR_NONE = Enum(*MEMBERS), Enum("", *MEMBERS)
SESSION, SKILL, SONG = Enum(*SESSIONS), Enum(*SKILLS), Enum(*SONGS)

SPEC = Obj(
    v=INT,
    agency=Obj(
        grade=GRADE, money=INT, debt=INT, loanLimit=INT, dailyBill=INT, published=INT,
        # Operating income and runway (MR !66): per-minute net at the current assignment, 24-hour cash forecast.
        netPerMinute=INT, founding=BOOL, cashRunsOutSeconds=INT, shortfallInSeconds=INT,
        shortfallCost=Enum(*SHORTFALLS),
        promote=Obj(next=Enum("", *GRADES), cost=INT, block=Enum(*PROMOTE_BLOCKS)),
        rooms=List(Obj(name=Enum(*ROOMS), level=INT, upgradeCost=INT, block=Enum(*ROOM_BLOCKS)), 5),
        staff=List(Obj(role=Enum(*STAFF), grade=GRADE_OR_NONE, nextCost=INT, block=Enum(*STAFF_BLOCKS)), 4),
    ),
    members=List(Obj(
        name=MEMBER, potential=GRADE, grade=GRADE, energy=INT, restMinutes=INT, restSeconds=INT, job=Enum(*JOBS),
        practice=SESSION, main=SESSION, workPay30s=INT, workPayPerMinute=INT, lessonCost30s=INT, lessonXp30s=NUM,
        intensive=BOOL,
        sessions=List(Obj(session=SESSION, rank=SKILL, xp=INT, cap=INT, toNext=INT), 6),
    ), 4),
    music=Obj(
        unlocked=List(SONG, 6),
        genres=List(Obj(
            genre=Enum(*GENRES), target=SONG, allUnlocked=BOOL, requiredScore=INT, requiredIndex=INT,
            penaltyPercent=INT, penaltyWaitSeconds=INT,
            best=Obj(
                slots=List(Obj(part=SESSION, member=MEMBER_OR_NONE, rank=Enum("", *SKILLS)), 4),
                parts=INT, score=INT, index=INT, cost=INT, passes=BOOL, block=Enum(*RELEASE_BLOCKS),
                # Only for the genre currently selected in the studio (Agency.QuoteRelease).
                profit=INT, duetBonusPercent=INT, bandPercent=INT, teamPercent=INT, firstBonus=INT,
            ),
        ), 2),
        bonds=List(Obj(a=MEMBER, b=MEMBER, points=INT, duetBonusPercent=INT), 6),
        fans=INT, encores=INT,
        nextShow=Obj(members=List(MEMBER, 4), income=INT, newFans=INT),
    ),
    puzzle=Obj(
        stored=INT, capacity=INT, nextBlockSeconds=INT, intervalSeconds=INT,
        members=List(Obj(
            name=MEMBER, filled=INT, cells=INT, payPerMinute=INT,
            effects=Obj(**{e: NUM for e in EFFECTS}),
        ), 4),
    ),
    scout=Obj(
        searchFee=INT, signing=INT, regularTop=GRADE, premiumOpen=BOOL, contracted=INT,
        auction=Obj(open=BOOL, member=MEMBER_OR_NONE, minBid=INT, myBid=INT, deposit=INT,
                    closesInSeconds=INT, nextBidInSeconds=INT),
    ),
)

_INT_LIMIT = 10**15  # money goes up to 10^11; anything far beyond is not a real game value


_DROP = object()


class SnapshotError(ValueError):
    pass


def _clean(spec: Any, value: Any) -> Any:
    """Returns the cleaned value, or _DROP when the value does not fit the spec."""
    if spec is INT:
        return value if isinstance(value, int) and not isinstance(value, bool) and abs(value) <= _INT_LIMIT else _DROP
    if spec is NUM:
        ok = isinstance(value, (int, float)) and not isinstance(value, bool) and abs(value) <= _INT_LIMIT
        return round(float(value), 4) if ok else _DROP
    if spec is BOOL:
        return value if isinstance(value, bool) else _DROP
    if isinstance(spec, Enum):
        return value if isinstance(value, str) and value in spec.values else _DROP
    if isinstance(spec, List):
        if not isinstance(value, list):
            return _DROP
        out = [c for c in (_clean(spec.item, v) for v in value[: spec.max_len]) if c is not _DROP]
        return out
    if isinstance(spec, Obj):
        if not isinstance(value, dict):
            return _DROP
        out = {}
        for k, sub in spec.items():
            if k in value:
                c = _clean(sub, value[k])
                if c is not _DROP:
                    out[k] = c
        return out
    return _DROP



def validate(raw: Any) -> dict[str, Any]:
    """Size check, then keep only what SPEC allows. Raises SnapshotError for a snapshot that cannot be used at all."""
    if raw is None:
        raise SnapshotError("missing")
    if isinstance(raw, (str, bytes)):
        if len(raw) > MAX_BYTES:
            raise SnapshotError("too large")
        try:
            raw = json.loads(raw)
        except ValueError as e:
            raise SnapshotError("not json") from e
    size = len(json.dumps(raw, ensure_ascii=False, separators=(",", ":")).encode())
    if size > MAX_BYTES:
        raise SnapshotError("too large")
    cleaned = _clean(SPEC, raw)
    if cleaned is _DROP:
        raise SnapshotError("not an object")
    if cleaned.get("v") != VERSION:
        raise SnapshotError("unknown version")
    return cleaned


# Same Tool shape as the online game's registry. `path` is the snapshot section the tool returns.
TOOLS: dict[str, Tool] = {
    t.name: t
    for t in [
        Tool("ao_agency", "agency",
             "기획사 등급·잔액·부채·대출 한도·하루 고정비·발매 수, 분당 순수익, 자금 소진 예상·결제 실패 예상, 창립 안내 중 여부, "
             "승급 조건과 막힌 이유·승급 비용, 시설 다섯 곳 단계와 개선비, 관리직 네 명 등급과 다음 비용. "
             "'승급하려면?', '돈이 왜 줄어?', '언제 돈이 떨어져?'에 쓴다."),
        Tool("ao_members", "members",
             "멤버별 잠재·종합 등급, 체력·휴식 남은 시간(초·분), 지금 업무와 연습 세션, 세션별 랭크·경험치·다음 랭크까지 남은 값, "
             "외주 보수(30초당·분당)·30초당 훈련비·경험치. '누구를 연습시켜?', '왜 안 올라?'에 쓴다."),
        Tool("ao_music", "music",
             "해금한 곡, 장르별 다음 목표곡과 기준(평점·발매 지수), 연속 발매 감점과 풀리는 시간, "
             "장르별 최고 편성(누가 어느 파트)과 예상 평점·지수·제작비·통과 여부, 지금 장르의 예상 순수익과 듀오·풀 세션·팀워크·첫 해금 보너스, "
             "멤버 두 명씩 친밀도와 듀오 보너스, 누적 팬·앵콜 공연 수·다음 공연. '다음 곡 해금하려면?', '듀오 하려면?'에 쓴다."),
        Tool("ao_puzzle", "puzzle",
             "외주 블록 보관함 수량·한도, 다음 블록까지 시간, 멤버별 퍼즐판 채움·분당 보수·효과. '퍼즐 어떻게 채워?'에 쓴다."),
        Tool("ao_scout", "scout",
             "탐색비·계약금, 일반 탐색 최고 등급, 고급 심사 열림 여부, 모의 경매 상태(최소 입찰가·내 입찰·마감). '영입하려면?'에 쓴다."),
    ]
}


class SnapshotExecutor:
    """Returns snapshot sections. Same contract as DirectExecutor/McpExecutor plus the snapshot argument."""

    async def run(self, calls: list[ToolCall], token: str, snapshot: dict[str, Any] | None = None) -> list[ToolResult]:
        out = []
        for c in calls:
            start = time.perf_counter()
            tool = TOOLS.get(c.name)
            if tool is None:
                out.append(ToolResult(c.name, c.args, False, error="unknown tool"))
            elif not snapshot or tool.path not in snapshot:
                out.append(ToolResult(c.name, c.args, False, error="no snapshot"))
            else:
                out.append(ToolResult(c.name, c.args, True, snapshot[tool.path],
                                      ms=(time.perf_counter() - start) * 1000))
        return out
