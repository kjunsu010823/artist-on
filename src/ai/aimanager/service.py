"""Wires settings, models, store, tools and the graph into one object the HTTP app and the eval runners share."""

from __future__ import annotations

import logging
from dataclasses import dataclass
from typing import Any

from aimanager.corpus.chunker import corpus_hash, load_corpus
from aimanager.corpus.glossary import load_aliases
from aimanager.graph import GraphConfig, ManagerGraph
from aimanager.llm import LLM, ClaudeLLM
from aimanager.memory import ConversationStore
from aimanager.retrieval.embedder import BgeM3Embedder, BgeReranker, Embedder, Reranker
from aimanager.retrieval.search import Searcher, SearchConfig
from aimanager.retrieval.store import ChunkStore, make_client
from aimanager.settings import Settings
from aimanager.tools.executor import DirectExecutor, Executor, McpExecutor
from aimanager.tools.game_api import GameApi
from aimanager.tracing import Tracer

log = logging.getLogger(__name__)


def collection_name(settings: Settings) -> str:
    return f"corpus_{settings.chunking}"


def static_context(settings: Settings) -> str:
    """Glossary and screen map go into the system prompt: small, stable, needed by almost every answer."""
    parts = []
    for name in ("glossary.md", "screens.md"):
        path = settings.corpus_dir / name
        if path.exists():
            parts.append(path.read_text(encoding="utf-8"))
    return "\n\n".join(parts)


@dataclass
class Service:
    settings: Settings
    graph: ManagerGraph
    store: ChunkStore
    memory: ConversationStore
    tracer: Tracer
    corpus_version: str

    def reindex(self) -> dict[str, Any]:
        chunks = load_corpus(self.settings.corpus_dir, self.settings.chunking)
        result = self.store.sync(chunks)
        self.corpus_version = corpus_hash(self.settings.corpus_dir)
        return {**result, "corpus_version": self.corpus_version}


def build(settings: Settings, *, llm: LLM | None = None, embedder: Embedder | None = None,
          reranker: Reranker | None = None, executor: Executor | None = None) -> Service:
    embedder = embedder or BgeM3Embedder(settings.embed_model)
    if reranker is None and settings.rerank:
        reranker = BgeReranker(settings.rerank_model)
    client = make_client(settings.qdrant_url, settings.qdrant_path)
    store = ChunkStore(client, collection_name(settings), embedder)
    searcher = Searcher(store, embedder, reranker, load_aliases(settings.corpus_dir))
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
    llm = llm or ClaudeLLM(settings.ai_effort, settings.ai_fallbacks, api_key=key)
    graph = ManagerGraph(llm, searcher, executor, cfg, static_context(settings))
    service = Service(settings, graph, store, ConversationStore(settings.history_turns, settings.history_ttl_seconds),
                      Tracer(settings.langfuse_public_key, settings.langfuse_secret_key, settings.langfuse_host,
                             settings.user_hash_salt),
                      corpus_hash(settings.corpus_dir))
    return service
