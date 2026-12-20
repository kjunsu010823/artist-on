"""Embedding and reranking models.

bge-m3 gives a dense vector and sparse lexical weights from one forward pass, so hybrid search needs one model.
Real models load lazily (about 2.3 GB each); tests use the hash-based fakes below.
"""

from __future__ import annotations

import hashlib
import math
import re
from dataclasses import dataclass
from typing import Protocol


@dataclass
class Encoded:
    dense: list[float]
    sparse: dict[int, float]


class Embedder(Protocol):
    dim: int

    def encode(self, texts: list[str]) -> list[Encoded]: ...


class Reranker(Protocol):
    def score(self, query: str, passages: list[str]) -> list[float]: ...


class BgeM3Embedder:
    dim = 1024

    def __init__(self, model_name: str = "BAAI/bge-m3", batch_size: int = 8):
        from FlagEmbedding import BGEM3FlagModel

        self._model = BGEM3FlagModel(model_name, use_fp16=False, devices="cpu")
        self._batch = batch_size

    def encode(self, texts: list[str]) -> list[Encoded]:
        out = self._model.encode(
            texts, batch_size=self._batch, max_length=1024, return_dense=True, return_sparse=True,
            return_colbert_vecs=False,
        )
        result = []
        for dense, weights in zip(out["dense_vecs"], out["lexical_weights"]):
            sparse = {int(k): float(v) for k, v in weights.items() if float(v) > 0}
            result.append(Encoded([float(x) for x in dense], sparse))
        return result


class BgeReranker:
    def __init__(self, model_name: str = "BAAI/bge-reranker-v2-m3"):
        from FlagEmbedding import FlagReranker

        self._model = FlagReranker(model_name, use_fp16=False, devices="cpu")

    def score(self, query: str, passages: list[str]) -> list[float]:
        if not passages:
            return []
        scores = self._model.compute_score([[query, p] for p in passages], normalize=True, max_length=1024)
        if isinstance(scores, float):
            scores = [scores]
        return [float(s) for s in scores]


# ---------- deterministic fakes for tests ----------

_TOKEN = re.compile(r"[0-9A-Za-z]+|[가-힣]")


def _tokens(text: str) -> list[str]:
    toks = _TOKEN.findall(text.lower())
    # Korean: character bigrams work as a cheap lexical unit
    bigrams = [a + b for a, b in zip(toks, toks[1:]) if len(a) == 1 and len(b) == 1]
    return toks + bigrams


def _hash(token: str, mod: int) -> int:
    return int(hashlib.md5(token.encode()).hexdigest(), 16) % mod


class FakeEmbedder:
    """Bag-of-tokens hashed into a small vector; overlapping words give similar vectors."""

    dim = 64

    def encode(self, texts: list[str]) -> list[Encoded]:
        out = []
        for text in texts:
            vec = [0.0] * self.dim
            sparse: dict[int, float] = {}
            for t in _tokens(text):
                vec[_hash(t, self.dim)] += 1.0
                key = _hash(t, 250_000)
                sparse[key] = sparse.get(key, 0.0) + 1.0
            norm = math.sqrt(sum(v * v for v in vec)) or 1.0
            out.append(Encoded([v / norm for v in vec], sparse))
        return out


class FakeReranker:
    """Fraction of query tokens present in the passage."""

    def score(self, query: str, passages: list[str]) -> list[float]:
        q = set(_tokens(query))
        return [len(q & set(_tokens(p))) / (len(q) or 1) for p in passages]
