"""Game tools: which Spring GET API each one calls, and how its response is trimmed.

Shared by the MCP server (the public face of these tools) and the direct executor used in tests.
Principle: the server calculates, the AI explains. No tool computes game numbers itself.
"""

from __future__ import annotations

import re
from dataclasses import dataclass
from typing import Any

RANK_NAMES = ["입문", "실무", "숙련", "전문"]


@dataclass(frozen=True)
class Tool:
    name: str
    path: str
    description: str
    needs_genre: bool = False
    query: str = ""


TOOLS: dict[str, Tool] = {
    t.name: t
    for t in [
        Tool("get_agency_status", "/api/v1/hub/hud",
             "잔액, 기획사 레벨·경험치, 진행 중 작업(제작·훈련·일감), 다음 목표 카드. '지금 뭐 해야 돼?', '돈 얼마 있어?'에 쓴다."),
        Tool("get_production_board", "/api/v1/productions/board",
             "장르별 이번 곡과 해금 기준, 멤버별 세션 랭크·상태, 파트 수별 제작비·시간, 평점 계산 상수."),
        Tool("recommend_lineup", "/api/v1/productions/advice",
             "장르 하나의 최고 평점 편성(누가 어느 파트), 예상 평점·매출, 해금 기준 통과 여부와 부족분. "
             "지금 쉬는 멤버 기준(now)과 모두 돌아왔을 때(ifAllFree)를 함께 준다. genre_id가 필요하다.",
             needs_genre=True),
        Tool("get_recent_releases", "/api/v1/productions/releases",
             "최근 발매 5건의 평점, 매출, 연속 발매 감소율, 해금 여부. '왜 매출이 낮아?'에 쓴다.", query="limit=5"),
        Tool("get_member_growth", "/api/v1/trainings",
             "멤버별 세션 랭크·경험치, 다음 랭크까지 남은 경험치, 진행 중 훈련, 훈련 비용·시간."),
        Tool("get_facilities", "/api/v1/facilities", "기획실·연습실·녹음실의 지금 단계와 다음 단계 효과·비용·필요 레벨."),
        Tool("get_gigs", "/api/v1/gigs", "할 수 있는 일감(조건·보상·시간)과 진행 중 일감. 돈이 부족할 때 쓴다."),
        Tool("get_songs", "/api/v1/songs", "곡별 해금 여부와 해금 기준, 다음 해금 곡."),
        Tool("get_auction", "/api/v1/auctions", "지금 경매 회차, 출품 아티스트, 최소 입찰가, 내 입찰 상태, 다음 회차 시각."),
    ]
}

TOOL_NAMES = list(TOOLS)

# Never shown to the AI: asset paths, audio timing, hidden growth data, other players.
_DROP_EXACT = {
    "tempo", "bpm", "limitRank", "limit_rank", "bidder", "bidderId", "stems", "version", "trueEndingAt",
    "agencyName", "email", "accountId", "userId", "googleSub",
}
_DROP_PATTERN = re.compile(r"(audio|stem|cover|fullMix|mixKey|Url|url|Key$)")
_RANK_KEYS = {"rank", "requiredRank", "beforeRank", "afterRank"}


def trim(value: Any) -> Any:
    """Remove hidden or useless fields and add readable rank names next to rank numbers."""
    if isinstance(value, dict):
        out: dict[str, Any] = {}
        for k, v in value.items():
            if k in _DROP_EXACT or _DROP_PATTERN.search(k):
                continue
            out[k] = trim(v)
            if k in _RANK_KEYS and isinstance(v, int) and 0 <= v < len(RANK_NAMES):
                out[k + "Name"] = RANK_NAMES[v]
        return out
    if isinstance(value, list):
        return [trim(v) for v in value]
    return value


def build_path(tool: Tool, args: dict[str, Any]) -> str:
    params = []
    if tool.needs_genre:
        genre = args.get("genre_id")
        if not isinstance(genre, int) or genre <= 0:
            raise ValueError("genre_id must be a positive integer")
        params.append(f"genreId={genre}")
    if tool.query:
        params.append(tool.query)
    return tool.path + ("?" + "&".join(params) if params else "")
