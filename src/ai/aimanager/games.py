"""One AI service, two games (ai-manager.md 15.2 AI-1).

Each game has its own rules folder, Qdrant collection, prompts, tools and screen names. Search, the graph, number
checks, tracing and evaluation are shared. Keeping the collections apart means one game's rules can never be
retrieved for the other (an ARTIST ON unlock needs a release index, the online game needs revenue).
"""

from __future__ import annotations

from dataclasses import dataclass, field

from aimanager.tools import registry, snapshot
from aimanager.tools.registry import Tool

MUSICTYCOON = "musictycoon"
ARTISTON = "artiston"


@dataclass(frozen=True)
class GameProfile:
    key: str
    corpus_subdir: str  # "" = docs/ai-corpus itself
    collection_suffix: str
    plan_prompt: str
    answer_prompt: str
    tools: dict[str, Tool]
    link_targets: tuple[str, ...]
    genre_ids: dict[str, int] = field(default_factory=dict)
    uses_snapshot: bool = False
    refuse_text: str = ""
    fallback_text: str = ""
    unknown_text: str = "그 내용은 제가 가진 게임 자료에서 찾지 못했어요. 다른 말로 다시 물어봐 주시겠어요?"
    unavailable_text: str = "지금은 매니저가 잠시 자리를 비웠어요. 잠시 뒤에 다시 물어봐 주세요."


PROFILES: dict[str, GameProfile] = {
    MUSICTYCOON: GameProfile(
        key=MUSICTYCOON, corpus_subdir="", collection_suffix="",
        plan_prompt="plan.md", answer_prompt="manager.md", tools=registry.TOOLS,
        link_targets=("Production", "Training", "Facilities", "Recruit", "Gig", "Auction", "Showcase", "Mail"),
        genre_ids={"BALLAD": 1, "RNB": 2},
        refuse_text="저는 음악 타이쿤 게임 안의 일만 도와 드릴 수 있어요. 발매, 멤버, 시설, 경매에 대해 물어봐 주세요.",
        fallback_text="정확한 숫자를 확인하지 못했어요. 홈 화면의 다음 목표 카드를 먼저 확인해 주세요.",
    ),
    ARTISTON: GameProfile(
        key=ARTISTON, corpus_subdir="artiston", collection_suffix="_artiston",
        plan_prompt="plan_artiston.md", answer_prompt="manager_artiston.md", tools=snapshot.TOOLS,
        link_targets=("Home", "Build", "People", "Office", "Scout", "Auction", "Puzzle", "Studio", "Music",
                      "Money", "Mail", "Options"),
        uses_snapshot=True,
        refuse_text="저는 ARTIST ON 게임 안의 일만 도와 드릴 수 있어요. 멤버, 시설, 퍼즐, 발매, 영입에 대해 물어봐 주세요.",
        fallback_text="지금 게임 상태를 받지 못했어요. 앱을 다시 열고 물어봐 주세요.",
    ),
}


def profile(key: str) -> GameProfile:
    try:
        return PROFILES[key]
    except KeyError as e:
        raise ValueError(f"unknown game: {key}") from e
