"""Wires settings, models, store, tools and the graph into one object the HTTP app and the eval runners share."""

from __future__ import annotations

import logging
from dataclasses import dataclass, field
from pathlib import Path
from typing import Any

from aimanager.corpus.chunker import corpus_hash, load_corpus
from aimanager.corpus.glossary import load_aliases
from aimanager.games import MUSICTYCOON, PROFILES, GameProfile
from aimanager.graph import GraphConfig, ManagerGraph
from aimanager.llm import LLM, ClaudeLLM
from aimanager.memory import ConversationStore
from aimanager.retrieval.embedder import BgeM3Embedder, BgeReranker, Embedder, Reranker
from aimanager.retrieval.search import Searcher, SearchConfig
from aimanager.retrieval.store import ChunkStore, make_client
from aimanager.settings import Settings
from aimanager.tools.executor import DirectExecutor, Executor, McpExecutor
from aimanager.tools.game_api import GameApi
from aimanager.tools.snapshot import SnapshotExecutor
from aimanager.tracing import Tracer

log = logging.getLogger(__name__)


def collection_name(settings: Settings, game: GameProfile | None = None) -> str:
    suffix = game.collection_suffix if game else ""
    return f"corpus_{settings.chunking}{suffix}"


def corpus_dir(settings: Settings, game: GameProfile | None = None) -> Path:
    sub = game.corpus_subdir if game else ""
    return settings.corpus_dir / sub if sub else settings.corpus_dir


def static_context(settings: Settings, game: GameProfile | None = None) -> str:
    """Glossary and screen map go into the system prompt: small, stable, needed by almost every answer."""
    parts = []
    for name in ("glossary.md", "screens.md"):
        path = corpus_dir(settings, game) / name
        if path.exists():
            parts.append(path.read_text(encoding="utf-8"))
    return "\n\n".join(parts)


@dataclass
class Service:
    """`graph`, `store` and `corpus_version` are the online game's (kept for the eval runners).
    Every game, the online one included, is in `graphs`, `stores` and `versions`."""

    settings: Settings
    graph: ManagerGraph
    store: ChunkStore
    memory: ConversationStore
    tracer: Tracer
    corpus_version: str
    graphs: dict[str, ManagerGraph] = field(default_factory=dict)
    stores: dict[str, ChunkStore] = field(default_factory=dict)
    versions: dict[str, str] = field(default_factory=dict)

    def __post_init__(self) -> None:
        self.graphs.setdefault(MUSICTYCOON, self.graph)
        self.stores.setdefault(MUSICTYCOON, self.store)
        self.versions.setdefault(MUSICTYCOON, self.corpus_version)

    def reindex(self) -> dict[str, Any]:
        out: dict[str, Any] = {}
        for key, store in self.stores.items():
            folder = corpus_dir(self.settings, PROFILES[key])
            result = store.sync(load_corpus(folder, self.settings.chunking))
            self.versions[key] = corpus_hash(folder)
            if key == MUSICTYCOON:
                out.update(result)
            else:
                out[key] = {**result, "corpus_version": self.versions[key]}
        self.corpus_version = self.versions[MUSICTYCOON]
        return {**out, "corpus_version": self.corpus_version}


def build(settings: Settings, *, llm: LLM | None = None, embedder: Embedder | None = None,
          reranker: Reranker | None = None, executor: Executor | None = None) -> Service:
    embedder = embedder or BgeM3Embedder(settings.embed_model)
    if reranker is None and settings.rerank:
        reranker = BgeReranker(settings.rerank_model)
    client = make_client(settings.qdrant_url, settings.qdrant_path)
    if executor is None:
        mcp_url = getattr(settings, "mcp_url", None)
        executor = McpExecutor(mcp_url) if mcp_url else DirectExecutor(GameApi(settings.game_api_base))
    cfg = GraphConfig(
        model=settings.ai_model, plan_model=settings.ai_plan_model,
        answer_max_tokens=settings.ai_answer_max_tokens, plan_max_tokens=settings.ai_plan_max_tokens,
        max_message_chars=settings.max_message_chars, max_planned_tools=settings.max_planned_tools,
        canary=settings.canary,
        banned_words=tuple(w.strip() for w in settings.banned_words.split(",") if w.strip()),
        search=SearchConfig(mode=settings.retrieval_mode, rerank=settings.rerank,
                            candidates=settings.rerank_candidates, top_k=settings.top_k,
                            threshold=settings.evidence_threshold),
    )
    key = settings.anthropic_api_key.get_secret_value() if settings.anthropic_api_key else None
    llm = llm or ClaudeLLM(settings.ai_effort, settings.ai_fallbacks, cache=settings.ai_prompt_cache, api_key=key,
                           base_url=settings.anthropic_base_url)
    graphs: dict[str, ManagerGraph] = {}
    stores: dict[str, ChunkStore] = {}
    versions: dict[str, str] = {}
    for key in games_enabled(settings):
        game = PROFILES[key]
        folder = corpus_dir(settings, game)
        store = ChunkStore(client, collection_name(settings, game), embedder)
        searcher = Searcher(store, embedder, reranker, load_aliases(folder))
        game_executor = SnapshotExecutor() if game.uses_snapshot else executor
        graphs[key] = ManagerGraph(llm, searcher, game_executor, cfg, static_context(settings, game), game)
        stores[key] = store
        versions[key] = corpus_hash(folder)
    service = Service(settings, graphs[MUSICTYCOON], stores[MUSICTYCOON],
                      ConversationStore(settings.history_turns, settings.history_ttl_seconds),
                      Tracer(settings.langfuse_public_key, settings.langfuse_secret_key, settings.langfuse_host,
                             settings.user_hash_salt),
                      versions[MUSICTYCOON], graphs, stores, versions)
    return service


def games_enabled(settings: Settings) -> list[str]:
    """The online game is always on. Others are on when their rules folder exists and the setting lists them."""
    keys = [MUSICTYCOON]
    for key in (k.strip() for k in settings.ai_games.split(",")):
        if key in PROFILES and key not in keys and corpus_dir(settings, PROFILES[key]).is_dir():
            keys.append(key)
    return keys
