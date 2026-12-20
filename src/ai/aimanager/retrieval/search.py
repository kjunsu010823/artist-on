"""Retrieval pipeline: alias expansion -> dense / sparse / hybrid (RRF) -> optional rerank -> top k.

Every stage is a switch so the improvement ladder (v1 dense ... v4 rerank) runs on the same code.
"""

from __future__ import annotations

import time
from dataclasses import dataclass, field

from aimanager.corpus.glossary import expand
from aimanager.retrieval.embedder import Embedder, Reranker
from aimanager.retrieval.store import ChunkStore, Hit

RRF_K = 60


def rrf(rankings: list[list[Hit]], k: int = RRF_K) -> list[Hit]:
    """Reciprocal rank fusion: score = sum 1/(k + rank). Uses ranks only, so dense and sparse scales never mix."""
    scores: dict[str, float] = {}
    first: dict[str, Hit] = {}
    for ranking in rankings:
        for rank, hit in enumerate(ranking, start=1):
            scores[hit.chunk_id] = scores.get(hit.chunk_id, 0.0) + 1.0 / (k + rank)
            first.setdefault(hit.chunk_id, hit)
    fused = sorted(scores, key=lambda cid: scores[cid], reverse=True)
    return [Hit(**{**first[cid].__dict__, "score": scores[cid]}) for cid in fused]


@dataclass
class SearchConfig:
    mode: str = "hybrid"  # dense | sparse | hybrid
    rerank: bool = True
    candidates: int = 10
    top_k: int = 4
    threshold: float = 0.05
    expand_aliases: bool = True


@dataclass
class SearchResult:
    query: str
    hits: list[Hit]
    candidates: list[Hit]
    enough_evidence: bool
    timings_ms: dict[str, float] = field(default_factory=dict)


class Searcher:
    def __init__(self, store: ChunkStore, embedder: Embedder, reranker: Reranker | None, aliases: dict[str, str]):
        self.store = store
        self.embedder = embedder
        self.reranker = reranker
        self.aliases = aliases

    def search(self, query: str, cfg: SearchConfig) -> SearchResult:
        t: dict[str, float] = {}
        start = time.perf_counter()
        q = expand(query, self.aliases) if cfg.expand_aliases else query
        enc = self.embedder.encode([q])[0]
        t["embed"] = (time.perf_counter() - start) * 1000

        s = time.perf_counter()
        pool = max(cfg.candidates, cfg.top_k)
        if cfg.mode == "dense":
            cands = self.store.dense(enc.dense, pool)
        elif cfg.mode == "sparse":
            cands = self.store.sparse(enc.sparse, pool)
        elif cfg.mode == "hybrid":
            cands = rrf([self.store.dense(enc.dense, pool), self.store.sparse(enc.sparse, pool)])[:pool]
        else:
            raise ValueError(f"unknown mode {cfg.mode}")
        t["search"] = (time.perf_counter() - s) * 1000

        if cfg.rerank and self.reranker is not None and cands:
            s = time.perf_counter()
            scores = self.reranker.score(q, [h.text for h in cands])
            ranked = sorted(zip(cands, scores), key=lambda x: x[1], reverse=True)
            hits = [Hit(**{**h.__dict__, "score": sc}) for h, sc in ranked]
            t["rerank"] = (time.perf_counter() - s) * 1000
            enough = bool(hits) and hits[0].score >= cfg.threshold
        else:
            hits = cands
            enough = bool(hits)
        return SearchResult(q, hits[: cfg.top_k], cands, enough, t)
