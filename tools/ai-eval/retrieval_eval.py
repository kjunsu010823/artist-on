"""L3 retrieval evaluation (no LLM, no cost): ladder v1 -> v2 -> v3 -> v4 on the retrieval golden set.

    cd src/ai && .venv/Scripts/python ../../tools/ai-eval/retrieval_eval.py --split test

Evidence is matched by quote text (whitespace-insensitive), so fixed-size and heading chunks are scored against the
same answers (H2). Hypotheses H2-H4 are tested with paired statistics and Holm correction over the ones run here.
Writes tools/ai-eval/results/retrieval-<split>.json and .md.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
import re
import statistics
import subprocess
import sys
import time
from dataclasses import dataclass
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from stats import holm, paired_bootstrap_ci, sign_flip_p  # noqa: E402

from aimanager.corpus.chunker import approx_tokens, corpus_hash, load_corpus  # noqa: E402
from aimanager.corpus.glossary import expand, load_aliases  # noqa: E402
from aimanager.retrieval.embedder import BgeM3Embedder, BgeReranker  # noqa: E402
from aimanager.retrieval.search import rrf  # noqa: E402
from aimanager.retrieval.store import ChunkStore, Hit, make_client  # noqa: E402
from aimanager.settings import REPO_ROOT  # noqa: E402

CORPUS = REPO_ROOT / "docs" / "ai-corpus"
GOLDEN = HERE / "golden" / "retrieval.jsonl"
RESULTS = HERE / "results"
K = 4


def norm(text: str) -> str:
    return re.sub(r"\s+", "", text)


@dataclass
class Variant:
    name: str
    chunking: str
    mode: str
    rerank: bool
    candidates: int
    aliases: bool = True


LADDER = [
    Variant("v1", "fixed512", "dense", False, K, aliases=False),
    Variant("v2", "heading", "dense", False, K, aliases=False),
    Variant("v3", "heading", "hybrid", False, K),
    Variant("v4", "heading", "hybrid", True, 20),
]
EXTRA = [
    Variant("v2+alias", "heading", "dense", False, K),
    Variant("v3-sparse-only", "heading", "sparse", False, K),
    Variant("v4-c10", "heading", "hybrid", True, 10),
    # CPU reranking costs about a second per pair, so the live default is picked from smaller pools on dev.
    Variant("v4-c8", "heading", "hybrid", True, 8),
    Variant("v4-c5", "heading", "hybrid", True, 5),
]


def found_groups(groups: list[list[str]], chunks: list[Hit]) -> list[int | None]:
    """For each evidence group, the 1-based rank of the first chunk containing any of its quotes (None if absent)."""
    texts = [norm(c.text) for c in chunks]
    ranks: list[int | None] = []
    for group in groups:
        quotes = [norm(q) for q in group]
        rank = next((i + 1 for i, t in enumerate(texts) if any(q in t for q in quotes)), None)
        ranks.append(rank)
    return ranks


def metrics(groups: list[list[str]], ranked: list[Hit]) -> dict[str, float]:
    ranks = found_groups(groups, ranked)
    at_k = [r is not None and r <= K for r in ranks]
    first = min((r for r in ranks if r is not None), default=None)
    # A chunk is relevant when it brings at least one evidence group not seen higher up. A quote repeated in several
    # chunks (overlapping fixed windows, a table and its config row) counts once, so nDCG stays within 0..1.
    seen: set[int] = set()
    dcg = 0.0
    for i, c in enumerate(ranked[:K]):
        text = norm(c.text)
        new = {g for g, group in enumerate(groups) if g not in seen and any(norm(q) in text for q in group)}
        if new:
            seen |= new
            dcg += 1 / math.log2(i + 2)
    ideal_count = min(K, max(1, len(groups)))
    idcg = sum(1 / math.log2(i + 2) for i in range(ideal_count))
    return {
        "recall": sum(at_k) / len(groups),
        "all_found": float(all(at_k)),
        "mrr": 0.0 if first is None else 1.0 / first,
        "ndcg": dcg / idcg if idcg else 0.0,
        "context_tokens": float(sum(approx_tokens(c.text) for c in ranked[:K])),
    }


def check_golden(items: list[dict], chunks_by_strategy: dict[str, list]) -> list[str]:
    """Every quote must exist in the corpus; otherwise the item is mislabeled."""
    corpus_text = norm("\n".join(p.read_text(encoding="utf-8") for p in CORPUS.glob("*.md")))
    problems = []
    for it in items:
        for group in it["evidence"]:
            if not any(norm(q) in corpus_text for q in group):
                problems.append(f"{it['id']}: quote not in corpus: {group[0][:40]}")
    return problems


def git_head() -> str:
    try:
        return subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], cwd=REPO_ROOT, text=True).strip()
    except Exception:
        return "unknown"


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--split", default="test", choices=["dev", "test", "all"])
    ap.add_argument("--fake", action="store_true", help="hash embedder/reranker (pipeline smoke test only)")
    args = ap.parse_args()

    items = [json.loads(line) for line in GOLDEN.read_text(encoding="utf-8").splitlines() if line.strip()]
    golden_sha = hashlib.sha256(GOLDEN.read_bytes()).hexdigest()[:16]
    if args.split != "all":
        items = [it for it in items if it["split"] == args.split]
    problems = check_golden(items, {})
    if problems:
        print("\n".join(problems))
        raise SystemExit("golden set has quotes that are not in the corpus")

    if args.fake:
        from aimanager.retrieval.embedder import FakeEmbedder, FakeReranker
        embedder, reranker = FakeEmbedder(), FakeReranker()
    else:
        t = time.perf_counter()
        embedder, reranker = BgeM3Embedder(), BgeReranker()
        print(f"models loaded in {time.perf_counter() - t:.0f}s", flush=True)

    aliases = load_aliases(CORPUS)
    client = make_client(None, None)
    stores: dict[str, ChunkStore] = {}
    for strategy in ("fixed512", "heading"):
        chunks = load_corpus(CORPUS, strategy)
        store = ChunkStore(client, f"eval_{strategy}", embedder)
        t = time.perf_counter()
        store.sync(chunks)
        print(f"{strategy}: {len(chunks)} chunks indexed in {time.perf_counter() - t:.0f}s", flush=True)
        stores[strategy] = store

    # Encode each distinct query text once (with and without alias expansion).
    texts = sorted({it["question"] for it in items} | {expand(it["question"], aliases) for it in items})
    t = time.perf_counter()
    enc = dict(zip(texts, embedder.encode(texts)))
    embed_ms = (time.perf_counter() - t) * 1000 / len(texts)
    print(f"{len(texts)} queries encoded ({embed_ms:.0f} ms each)", flush=True)

    # Scores are cached so variants sharing candidates are not rescored, but each pair keeps the time it took to
    # score: a cache hit is charged that time, so every variant reports a cold-rerank latency.
    rerank_cache: dict[tuple[str, str], float] = {}
    rerank_ms: dict[tuple[str, str], float] = {}

    def run(v: Variant, it: dict) -> tuple[list[Hit], float]:
        q = expand(it["question"], aliases) if v.aliases else it["question"]
        e = enc[q]
        store = stores[v.chunking]
        start = time.perf_counter()
        pool = max(v.candidates, K)
        if v.mode == "dense":
            cands = store.dense(e.dense, pool)
        elif v.mode == "sparse":
            cands = store.sparse(e.sparse, pool)
        else:
            cands = rrf([store.dense(e.dense, pool), store.sparse(e.sparse, pool)])[:pool]
        search_ms = (time.perf_counter() - start) * 1000
        rerank_cost = 0.0
        if v.rerank:
            missing = [c for c in cands if (q, c.chunk_id) not in rerank_cache]
            if missing:
                t0 = time.perf_counter()
                scores = reranker.score(q, [c.text for c in missing])
                each = (time.perf_counter() - t0) * 1000 / len(missing)
                for c, s in zip(missing, scores):
                    rerank_cache[(q, c.chunk_id)] = s
                    rerank_ms[(q, c.chunk_id)] = each
            rerank_cost = sum(rerank_ms[(q, c.chunk_id)] for c in cands)
            cands = sorted(cands, key=lambda c: rerank_cache[(q, c.chunk_id)], reverse=True)
            cands = [Hit(**{**c.__dict__, "score": rerank_cache[(q, c.chunk_id)]}) for c in cands]
        return cands, search_ms + rerank_cost + embed_ms

    per_variant: dict[str, list[dict]] = {}
    summary: dict[str, dict] = {}
    for v in LADDER + EXTRA:
        rows = []
        lat = []
        for it in items:
            ranked, ms = run(v, it)
            m = metrics(it["evidence"], ranked[:10])
            m.update({"id": it["id"], "proper_noun": it["proper_noun"],
                      "top1_score": ranked[0].score if ranked else 0.0,
                      "top": [c.section_path for c in ranked[:K]]})
            rows.append(m)
            lat.append(ms)
        per_variant[v.name] = rows
        s = {key: float(np.mean([r[key] for r in rows])) for key in ("recall", "all_found", "mrr", "ndcg", "context_tokens")}
        pn = [r["recall"] for r in rows if r["proper_noun"]]
        s["recall_proper_noun"] = float(np.mean(pn)) if pn else float("nan")
        s["latency_p50_ms"] = float(np.percentile(lat, 50))
        s["latency_p95_ms"] = float(np.percentile(lat, 95))
        summary[v.name] = s
        print(f"{v.name:16s} R@4 {s['recall']:.3f}  PN {s['recall_proper_noun']:.3f}  MRR {s['mrr']:.3f}  "
              f"nDCG@4 {s['ndcg']:.3f}  p50 {s['latency_p50_ms']:.0f}ms", flush=True)

    def arr(name: str, key: str, proper_only: bool = False) -> np.ndarray:
        return np.array([r[key] for r in per_variant[name] if (r["proper_noun"] or not proper_only)])

    tests = {
        "H2": ("v1", "v2", "recall", False, 0.05),
        "H3": ("v2", "v3", "recall", True, 0.10),
        "H4": ("v3", "v4", "ndcg", False, 0.05),
    }
    hyp: dict[str, dict] = {}
    pvals = {}
    for name, (a, b, key, proper, mid) in tests.items():
        x, y = arr(a, key, proper), arr(b, key, proper)
        mean, lo, hi = paired_bootstrap_ci(x, y)
        p = sign_flip_p(x, y, alternative="greater")
        pvals[name] = p
        hyp[name] = {"compare": f"{a} -> {b}", "metric": key + ("@4 (proper noun)" if proper else "@4"),
                     "n": int(len(x)), "a": float(x.mean()), "b": float(y.mean()), "diff": mean,
                     "ci95": [lo, hi], "p_one_sided": p, "min_meaningful": mid,
                     "meets_min": bool(lo > 0 and mean >= mid)}
    for name, h in holm(pvals).items():
        hyp[name].update({"p_holm": h["p_holm"], "significant": bool(h["reject"])})

    # Threshold for "no evidence": distribution of top-1 reranker scores on this split (tune on dev only).
    top1 = sorted(r["top1_score"] for r in per_variant["v4"])
    out = {
        "split": args.split, "n": len(items), "golden_sha256": golden_sha, "corpus_version": corpus_hash(CORPUS),
        "git": git_head(), "models": "fake" if args.fake else "BAAI/bge-m3 + BAAI/bge-reranker-v2-m3 (CPU)",
        "k": K, "summary": summary, "hypotheses": hyp,
        "v4_top1_score_quantiles": {q: float(np.quantile(top1, q)) for q in (0.0, 0.05, 0.1, 0.25, 0.5)},
        "per_item": per_variant,
    }
    RESULTS.mkdir(exist_ok=True)
    suffix = "-fake" if args.fake else ""
    (RESULTS / f"retrieval-{args.split}{suffix}.json").write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    (RESULTS / f"retrieval-{args.split}{suffix}.md").write_text(report(out), encoding="utf-8")
    print(json.dumps(hyp, ensure_ascii=False, indent=1))


def report(out: dict) -> str:
    s = out["summary"]
    lines = [
        f"# 검색 평가 결과 ({out['split']}, {out['n']}문항)",
        "",
        f"- 골든셋 해시 `{out['golden_sha256']}` · 문서 모음 `{out['corpus_version']}` · 커밋 `{out['git']}`",
        f"- 모델: {out['models']} · k = {out['k']}",
        "",
        "| 버전 | 근거 재현율@4 | 고유명사 재현율@4 | 전부 찾음@4 | MRR@10 | nDCG@4 | 문맥 토큰 | 검색 p50 | p95 |",
        "| --- | --- | --- | --- | --- | --- | --- | --- | --- |",
    ]
    for name, m in s.items():
        lines.append(f"| {name} | {m['recall']:.3f} | {m['recall_proper_noun']:.3f} | {m['all_found']:.3f} | {m['mrr']:.3f} | "
                     f"{m['ndcg']:.3f} | {m['context_tokens']:.0f} | {m['latency_p50_ms']:.0f}ms | {m['latency_p95_ms']:.0f}ms |")
    lines += ["", "## 가설 (짝지은 비교, 단측 부호 뒤집기 검정, Holm 보정은 여기서 돌린 H2~H4에만)", "",
              "| 가설 | 비교 | 지표 | 앞 | 뒤 | 차이 [95% CI] | p | p (Holm) | 유의 | 최소 차이 충족 |",
              "| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |"]
    for name, h in out["hypotheses"].items():
        lines.append(f"| {name} | {h['compare']} | {h['metric']} | {h['a']:.3f} | {h['b']:.3f} | "
                     f"{h['diff']:+.3f} [{h['ci95'][0]:+.3f}, {h['ci95'][1]:+.3f}] | {h['p_one_sided']:.4f} | "
                     f"{h['p_holm']:.4f} | {'예' if h['significant'] else '아니오'} | "
                     f"{'예' if h['meets_min'] else '아니오'} (≥{h['min_meaningful']}) |")
    q = out["v4_top1_score_quantiles"]
    lines += ["", f"v4 1위 리랭커 점수 분위: 최소 {q[0.0]:.3f} · 5% {q[0.05]:.3f} · 10% {q[0.1]:.3f} · "
              f"25% {q[0.25]:.3f} · 중앙 {q[0.5]:.3f}", ""]
    return "\n".join(lines)


if __name__ == "__main__":
    main()
