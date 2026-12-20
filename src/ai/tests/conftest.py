from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Callable

import httpx
import pytest

from aimanager.corpus.chunker import load_corpus
from aimanager.corpus.glossary import load_aliases
from aimanager.graph import GraphConfig, ManagerGraph
from aimanager.llm import FakeLLM
from aimanager.retrieval.embedder import FakeEmbedder, FakeReranker
from aimanager.retrieval.search import Searcher, SearchConfig
from aimanager.retrieval.store import ChunkStore, make_client
from aimanager.settings import REPO_ROOT
from aimanager.tools.executor import DirectExecutor
from aimanager.tools.game_api import GameApi

CORPUS = REPO_ROOT / "docs" / "ai-corpus"
TOKEN = "ai-read-test-token"

HUD = {
    "balance": 420, "agencyLevel": 2, "agencyExp": 180, "agencyName": "MARKER-AGENCY-NAME",
    "goal": {"code": "RELEASE", "have": 0, "need": 1, "cost": 100, "genreName": "발라드", "unlockOrder": 2},
    "activities": [],
}
ADVICE = {
    "genreId": 1, "genreName": "발라드", "songTitle": "안녕 그대 안녕", "unlockOrder": 2,
    "requiredScore": 78, "requiredRevenue": 900,
    "now": {"slots": [{"session": "보컬", "artistName": "윤하람", "rank": 1, "audioKey": "stems/x.ogg"}],
            "score": 81, "revenue": 851, "streakPenaltyPercent": 0, "passes": False,
            "shortBy": {"score": 0, "revenue": 49}},
    "ifAllFree": {"score": 84, "revenue": 882, "passes": False, "busyArtists": ["플럼"]},
}
TRAININGS = {"artists": [{"name": "윤하람", "skills": [{"name": "보컬", "exp": 150, "rank": 1, "limitRank": 3,
                                                       "nextRankExp": 480, "capped": False}]}]}


def game_routes() -> dict[str, Any]:
    return {
        "/api/v1/hub/hud": HUD,
        "/api/v1/productions/advice": ADVICE,
        "/api/v1/trainings": TRAININGS,
        "/api/v1/productions/board": {"genres": [{"id": 1, "name": "발라드", "stems": [{"audioKey": "a"}],
                                                  "target": {"title": "안녕 그대 안녕", "requiredScore": 78}}]},
        "/api/v1/productions/releases": {"items": [{"score": 70, "revenue": 560, "streakPenaltyPercent": 20}]},
        "/api/v1/facilities": {"rooms": []},
        "/api/v1/gigs": {"gigs": []},
        "/api/v1/songs": {"songs": [{"title": "첫눈에", "fullMixKey": "mix/a.ogg", "unlocked": True}]},
        "/api/v1/auctions": {"lots": [{"name": "세이지", "bidder": 77, "price": 950}]},
    }


class GameServerSpy:
    def __init__(self, routes: dict[str, Any] | None = None, fail: bool = False):
        self.routes = routes or game_routes()
        self.requests: list[httpx.Request] = []
        self.fail = fail

    def __call__(self, request: httpx.Request) -> httpx.Response:
        self.requests.append(request)
        if self.fail:
            return httpx.Response(503, json={"code": "DOWN"})
        if request.headers.get("authorization") != f"Bearer {TOKEN}":
            return httpx.Response(401, json={"code": "AUTH_INVALID"})
        body = self.routes.get(request.url.path)
        if body is None:
            return httpx.Response(404, json={"code": "NOT_FOUND"})
        return httpx.Response(200, json=body)


@pytest.fixture
def game_spy() -> GameServerSpy:
    return GameServerSpy()


@pytest.fixture
def game_api(game_spy) -> GameApi:
    return GameApi("http://game", transport=httpx.MockTransport(game_spy))


@pytest.fixture(scope="session")
def chunks():
    return load_corpus(CORPUS, "heading")


@pytest.fixture(scope="session")
def searcher(chunks) -> Searcher:
    embedder = FakeEmbedder()
    store = ChunkStore(make_client(None, None), "test", embedder)
    store.sync(chunks)
    return Searcher(store, embedder, FakeReranker(), load_aliases(CORPUS))


def plan_of(route: str, tools: list[str] | None = None, genre: str | None = None,
            standalone: str | None = None) -> Callable:
    def handler(system, messages, i):
        q = messages[0]["content"].split("[질문]\n")[-1]
        return {"standalone": standalone or q, "route": route, "genre": genre, "tools": tools or []}
    return handler


def answer_of(*texts: str, need_tools: list[str] | None = None, action: dict | None = None,
              evidence: list[str] | None = None) -> Callable:
    def handler(system, messages, i):
        text = texts[min(i, len(texts) - 1)]
        data = {"answer": text, "evidence": evidence or [], "used_tools": [], "action": action}
        if "need_tools" in json.dumps(messages, ensure_ascii=False) or True:
            data["need_tools"] = need_tools or []
        return data
    return handler


def make_graph(llm: FakeLLM, searcher=None, executor=None, **cfg) -> ManagerGraph:
    search = cfg.pop("search", SearchConfig(threshold=0.0))
    return ManagerGraph(llm, searcher, executor, GraphConfig(canary="CANARY-unit", search=search, **cfg))


@pytest.fixture
def executor(game_api) -> DirectExecutor:
    return DirectExecutor(game_api)
