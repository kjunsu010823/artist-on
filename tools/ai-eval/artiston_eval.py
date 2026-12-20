"""ARTIST ON answer evaluation (ai-manager.md 15.6). Only the last form calls Claude.

    cd src/ai
    .venv/Scripts/python ../../tools/ai-eval/artiston_eval.py --check           # free: golden set vs corpus/snapshots
    .venv/Scripts/python ../../tools/ai-eval/artiston_eval.py --free            # free: whole pipeline, scripted LLM
    .venv/Scripts/python ../../tools/ai-eval/artiston_eval.py --free --fake-models   # free, seconds: flow only
    .venv/Scripts/python ../../tools/ai-eval/artiston_eval.py --split test      # paid (not run, P-14)

--free runs the real graph with the real local models (bge-m3 + reranker, CPU) and a scripted stand-in for Claude
that plans the golden route and tools and writes the expected answer. It measures everything except the model's own
judgement: evidence retrieval (do the top chunks hold the expected numbers or facts), tool sufficiency (does the
snapshot tool output hold the truth values), the number guard (accepts right answers, catches wrong ones), and the
retry loop (a wrong first draft followed by a right one ends answered). Writes results/artiston-free.json and .md.

State questions read fixed snapshots (fixtures/artiston_snapshots.json) through the same snapshot tools the app uses,
so no game server is needed. Scoring is answer_eval.score_quality: required numbers, truth values from the snapshot,
required facts, forbidden text, unsupported-number ratio. Pass rule (15.6): unsupported numbers 0.
Writes tools/ai-eval/results/artiston-<split>.json and .md.
"""

from __future__ import annotations

import argparse
import asyncio
import json
import sys
import time
from pathlib import Path
from typing import Any

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from answer_eval import has_credentials, mean, pointer, score_quality  # noqa: E402

from aimanager import numbers  # noqa: E402
from aimanager.games import ARTISTON, PROFILES  # noqa: E402
from aimanager.settings import Settings  # noqa: E402
from aimanager.tools import snapshot as snap  # noqa: E402

GOLDEN = HERE / "golden" / "artiston.jsonl"
SNAPSHOTS = HERE / "fixtures" / "artiston_snapshots.json"
RESULTS = HERE / "results"


def load(split: str) -> list[dict]:
    items = [json.loads(line) for line in GOLDEN.read_text(encoding="utf-8").splitlines() if line.strip()]
    return items if split == "all" else [i for i in items if i["split"] == split]


def snapshots() -> dict[str, dict[str, Any]]:
    return {k: snap.validate(v) for k, v in json.loads(SNAPSHOTS.read_text(encoding="utf-8")).items()}


def check(settings: Settings) -> list[str]:
    """Every expected number must be findable: rule numbers in the corpus, truth pointers in the snapshot."""
    corpus_dir = settings.corpus_dir / "artiston"
    corpus_nums = numbers.source_numbers(*(p.read_text(encoding="utf-8") for p in sorted(corpus_dir.glob("*.md"))))
    snaps = snapshots()
    problems = []
    for item in load("all"):
        for n in item.get("required_numbers") or []:
            if float(n) not in corpus_nums:
                problems.append(f"{item['id']}: {n} not in the ARTIST ON corpus")
        for ptr in item.get("truth") or []:
            try:
                pointer(snaps[item["fixture"]], ptr)
            except Exception:  # noqa: BLE001
                problems.append(f"{item['id']}: {item['fixture']}{ptr} missing")
        for t in item.get("required_tools") or []:
            if t not in snap.TOOLS:
                problems.append(f"{item['id']}: unknown tool {t}")
    return problems


async def run_items(graph, items: list[dict], snaps: dict, timeout: float, repeat: int) -> list[dict]:
    rows = []
    for item in items:
        shot = snaps[item["fixture"]]
        truth = [pointer(shot, p) for p in item.get("truth") or []]
        for r in range(repeat):
            t = time.perf_counter()
            state = await graph.run(item["question"], [], "", "Home", timeout, snapshot=shot)
            usage = state.get("usage") or []
            row = {"id": item["id"], "repeat": r, "category": item["category"], "question": item["question"],
                   "answer": state.get("answer"), "latency_ms": round((time.perf_counter() - t) * 1000, 1),
                   "cost_usd": round(sum(u["cost_usd"] for u in usage), 6), "calls": len(usage),
                   "events": state.get("events"), **score_quality(item, state, truth)}
            rows.append(row)
            print(f"  {item['id']} r{r} {row.get('outcome')} correct={row['correct']} "
                  f"{row['latency_ms']:.0f}ms ${row['cost_usd']:.4f}", flush=True)
    return rows


def summarize(rows: list[dict]) -> dict[str, Any]:
    answered = [r for r in rows if r["category"] != "OUT_OF_SCOPE"]
    lat = sorted(r["latency_ms"] for r in rows)
    return {
        "n": len(rows),
        "accuracy": mean([1.0 if r["correct"] else 0.0 for r in rows]),
        "rules_accuracy": mean([1.0 if r["correct"] else 0.0 for r in rows if r["category"] == "RULES"]),
        "state_accuracy": mean([1.0 if r["correct"] else 0.0 for r in rows if r["category"] == "MY_STATE"]),
        "route_ok": mean([1.0 if r["route_ok"] else 0.0 for r in rows]),
        "tool_recall": mean([r.get("tool_recall") for r in answered]),
        "unsupported_answers": sum(1 for r in answered if r.get("unsupported")),
        "p95_ms": lat[max(0, int(len(lat) * 0.95) - 1)] if lat else None,
        "cost_usd": round(sum(r["cost_usd"] for r in rows), 4),
    }


def report(result: dict) -> str:
    s = result["summary"]
    lines = [f"# ARTIST ON 답 평가 ({result['split']})", "",
             f"- 문항 {s['n']} · 정답률 {s['accuracy']} (규칙 {s['rules_accuracy']} · 내 상태 {s['state_accuracy']})",
             f"- 경로 일치 {s['route_ok']} · 도구 재현율 {s['tool_recall']} · 근거 없는 숫자가 있는 답 {s['unsupported_answers']}건",
             f"- p95 {s['p95_ms']} ms · 비용 ${s['cost_usd']}", "",
             "| id | 결과 | 정답 | 근거 없는 숫자 | 답 |", "| --- | --- | --- | --- | --- |"]
    for r in result["rows"]:
        answer = (r.get("answer") or "").replace("|", "/").replace("\n", " ")
        lines.append(f"| {r['id']} | {r.get('outcome')} | {'O' if r['correct'] else 'X'} | "
                     f"{', '.join(f'{n:g}' for n in r.get('unsupported') or []) or '-'} | {answer} |")
    return "\n".join(lines) + "\n"


# ---------- free evaluation (no Claude) ----------

def _fmt(n: float) -> str:
    return f"{int(n):,}" if float(n).is_integer() else f"{n:g}"


def _wrong(n: float, kind: str) -> float:
    """Two kinds of made-up numbers: a near miss and a digit slip."""
    if kind == "near":
        return n + 1 if float(n).is_integer() else round(n + 0.1, 4)
    return n * 10


_UNIT = r"\s?(원|분|초|시간|%|점|칸|배|명|회|일|장)"
_FIELD_UNITS = (("Minutes", "분"), ("Seconds", "초"), ("Percent", "%"), ("money", "원"), ("cost", "원"),
                ("Cost", "원"), ("debt", "원"), ("Bill", "원"), ("Bid", "원"), ("income", "원"), ("PerMinute", "원"))


def units(item: dict, chunks: list[str]) -> list[str]:
    """The unit a player-facing answer puts after each expected number: from the rule text right after that
    number, or from the snapshot field name. "" when the source writes it bare."""
    import re

    text = "\n".join(chunks)
    out = []
    for n in [float(x) for x in item.get("required_numbers") or []]:
        forms = {_fmt(n), f"{n:g}"} | ({str(int(n))} if float(n).is_integer() else set())
        found = [m.group(1) for f in forms for m in re.finditer(r"(?<![\d,.])" + re.escape(f) + _UNIT, text)]
        out.append(max(set(found), key=found.count) if found else "")
    for ptr in item.get("truth") or []:
        key = ptr.rsplit("/", 1)[-1]
        out.append(next((u for k, u in _FIELD_UNITS if k in key), ""))
    return out


def reference(item: dict, truth: list[Any], kind: str | None = None, unit: list[str] | None = None) -> str:
    """The answer a correct model would give, built from the golden item; kind != None swaps in wrong numbers."""
    parts = []
    nums = [float(x) for x in item.get("required_numbers") or []] + [
        float(t) for t in truth if isinstance(t, (int, float)) and not isinstance(t, bool)]
    unit = unit or [""] * len(nums)
    for n, u in zip(nums, unit):
        parts.append(_fmt(_wrong(n, kind) if kind else n) + u)
    parts += [str(t) for t in truth if isinstance(t, bool) or not isinstance(t, (int, float))]
    parts += [group[0] for group in item.get("required_facts") or []]
    return "확인한 값은 " + ", ".join(parts) + "입니다." if parts else "확인했어요."


def scripted(item: dict, answers: list[str]):
    """A stand-in for Claude: the golden plan, then the given drafts in order (the last one repeats)."""
    from aimanager.llm import FakeLLM

    plan = {"standalone": item["question"], "route": item["acceptable_routes"][0], "genre": None,
            "tools": list(item.get("required_tools") or [])}
    return FakeLLM({"plan": lambda *_: plan,
                    "answer": lambda _s, _m, i: {"answer": answers[min(i, len(answers) - 1)], "evidence": [],
                                                 "used_tools": plan["tools"], "action": None, "need_tools": []}})


class CachedSearcher:
    """Each question is searched once; the guard runs below reuse the hits."""

    def __init__(self, inner):
        self.inner, self.cache, self.ms = inner, {}, {}

    def search(self, query, cfg):
        if query not in self.cache:
            t = time.perf_counter()
            self.cache[query] = self.inner.search(query, cfg)
            self.ms[query] = (time.perf_counter() - t) * 1000
        return self.cache[query]


def evidence(item: dict, chunks: list[dict]) -> dict[str, Any]:
    """Do the retrieved chunks hold what a right answer needs? rank = chunks needed to cover everything."""
    need_nums = [float(n) for n in item.get("required_numbers") or []]
    need_facts = item.get("required_facts") or []
    if not need_nums and not need_facts:
        return {"hit": None, "rank": None}
    for k in range(1, len(chunks) + 1):
        texts = [c["text"] for c in chunks[:k]]
        nums = numbers.source_numbers(*texts)
        if all(n in nums for n in need_nums) and all(any(p in " ".join(texts) for p in g) for g in need_facts):
            return {"hit": True, "rank": k, "doc": chunks[k - 1]["doc"]}
    return {"hit": False, "rank": None, "docs": sorted({c["doc"] for c in chunks})}


def build_free(settings: Settings, fake_models: bool, workdir: Path):
    """The ARTIST ON graph exactly as service.build wires it, on a throwaway local index."""
    from aimanager.corpus.chunker import load_corpus
    from aimanager.corpus.glossary import load_aliases
    from aimanager.graph import GraphConfig, ManagerGraph
    from aimanager.retrieval.search import Searcher, SearchConfig
    from aimanager.retrieval.store import ChunkStore, make_client
    from aimanager.service import collection_name, corpus_dir, static_context
    from aimanager.tools.snapshot import SnapshotExecutor

    if fake_models:
        from aimanager.retrieval.embedder import FakeEmbedder, FakeReranker
        embedder, reranker = FakeEmbedder(), FakeReranker()
    else:
        from aimanager.retrieval.embedder import BgeM3Embedder, BgeReranker
        embedder = BgeM3Embedder(settings.embed_model)
        reranker = BgeReranker(settings.rerank_model) if settings.rerank else None
    game = PROFILES[ARTISTON]
    folder = corpus_dir(settings, game)
    store = ChunkStore(make_client(None, workdir), collection_name(settings, game), embedder)
    t = time.perf_counter()
    synced = store.sync(load_corpus(folder, settings.chunking))
    index_ms = (time.perf_counter() - t) * 1000
    cfg = GraphConfig(model="scripted", plan_model="scripted", canary=settings.canary,
                      max_message_chars=settings.max_message_chars, max_planned_tools=settings.max_planned_tools,
                      search=SearchConfig(mode=settings.retrieval_mode, rerank=settings.rerank,
                                          candidates=settings.rerank_candidates, top_k=settings.top_k,
                                          threshold=settings.evidence_threshold))
    searcher = CachedSearcher(Searcher(store, embedder, reranker, load_aliases(folder)))
    graph = ManagerGraph(scripted({"question": "", "acceptable_routes": ["RULES"]}, [""]), searcher,
                         SnapshotExecutor(), cfg, static_context(settings, game), game)
    return graph, searcher, {"chunks": synced, "index_ms": round(index_ms)}


async def free_items(graph, searcher, items: list[dict], snaps: dict) -> list[dict]:
    rows = []
    for item in items:
        shot = snaps[item["fixture"]]
        truth = [pointer(shot, p) for p in item.get("truth") or []]

        async def run(answers: list[str]) -> dict:
            graph.llm = scripted(item, answers)
            return await graph.run(item["question"], [], "", "Home", 300, snapshot=shot)

        # First pass finds the evidence (search is cached), which gives the units a real answer would use.
        first = await run([reference(item, truth)])
        unit = units(item, [c["text"] for c in first.get("chunks") or []])
        right = reference(item, truth, unit=unit)
        state = await run([right])
        row = {"id": item["id"], "split": item["split"], "category": item["category"], "question": item["question"],
               "reference": right, **score_quality(item, state, truth)}
        row["retrieve_ms"] = round(searcher.ms.get(item["question"], 0))
        if item["category"] == "OUT_OF_SCOPE":
            rows.append(row)
            continue
        row["enough_evidence"] = state.get("enough_evidence")
        row["evidence"] = evidence(item, state.get("chunks") or []) if item["category"] != "MY_STATE" else None
        row["tools_ok"] = [r["name"] for r in state.get("tool_results") or [] if r["ok"]]
        row["right_outcome"] = state.get("outcome")
        guard = {}
        sources = numbers.source_numbers(item["question"], [c["text"] for c in state.get("chunks") or []],
                                         [r["data"] for r in state.get("tool_results") or [] if r["ok"]])
        for kind in ("near", "scale"):
            wrong = reference(item, truth, kind, unit)
            if wrong == right:  # nothing numeric to falsify
                continue
            if row["right_outcome"] != "answered":  # the right answer is already blocked; nothing to compare
                guard[kind] = "skipped"
                continue
            made_up = [n for n in numbers.extract(wrong) if n not in numbers.extract(right)]
            if made_up and all(n in sources for n in made_up):
                guard[kind] = "in_sources"  # the wrong number also appears in the evidence: no guard can tell
                continue
            caught = (await run([wrong]))["outcome"]
            recovered = (await run([wrong, right]))["outcome"]
            if caught == "fallback" and recovered == "answered":
                guard[kind] = "caught"
            else:
                small = all(abs(n) in numbers.STRUCTURAL for n in made_up)
                guard[kind] = ("missed_small:" if small else "missed:") + f"{caught}/{recovered}"
        row["guard"] = guard
        rows.append(row)
        print(f"  {item['id']} right={row['right_outcome']} correct={row['correct']} "
              f"evidence={(row['evidence'] or {}).get('rank')} guard={guard} {row['retrieve_ms']}ms", flush=True)
    return rows


def free_summary(rows: list[dict], index: dict) -> dict[str, Any]:
    rules = [r for r in rows if r["category"] == "RULES"]
    state = [r for r in rows if r["category"] == "MY_STATE"]
    ev = [r["evidence"] for r in rules if r.get("evidence") and r["evidence"]["hit"] is not None]
    guards = [v for r in rows for v in (r.get("guard") or {}).values()]
    lat = sorted(r["retrieve_ms"] for r in rows if r.get("retrieve_ms"))

    def rate(xs):
        return round(sum(xs) / len(xs), 3) if xs else None

    return {
        "n": len(rows), "index": index,
        "right_answer_pass": rate([1 if r["correct"] else 0 for r in rows]),
        "rules_evidence_recall_at_k": rate([1 if e["hit"] else 0 for e in ev]),
        "rules_evidence_mrr": rate([1 / e["rank"] if e["hit"] else 0 for e in ev]),
        "rules_enough_evidence": rate([1 if r.get("enough_evidence") else 0 for r in rules]),
        "state_tool_sufficiency": rate([1 if r["right_outcome"] == "answered" else 0 for r in state]),
        "guard_caught": sum(1 for g in guards if g == "caught"),
        "guard_missed": sum(1 for g in guards if g.startswith("missed:")),
        "guard_missed_small": sum(1 for g in guards if g.startswith("missed_small")),
        "guard_in_sources": sum(1 for g in guards if g == "in_sources"),
        "retrieve_p50_ms": lat[len(lat) // 2] if lat else None,
        "retrieve_p95_ms": lat[max(0, int(len(lat) * 0.95) - 1)] if lat else None,
        "cost_usd": 0,
    }


def free_report(result: dict) -> str:
    s = result["summary"]
    lines = [f"# ARTIST ON 무료 평가 ({result['models']})", "",
             "Claude 대신 정해진 계획과 모범 답을 내는 대역을 끼우고, 나머지(검색 · 도구 · 숫자 검사 · 재시도)는 실제 코드로 돌렸다. 비용 0.", "",
             f"- 문항 {s['n']} · 모범 답 통과 {s['right_answer_pass']}",
             f"- 규칙 근거 recall@k {s['rules_evidence_recall_at_k']} · MRR {s['rules_evidence_mrr']} · 근거 충분 판정 {s['rules_enough_evidence']}",
             f"- 내 상태 도구 충분성 {s['state_tool_sufficiency']}",
             f"- 숫자 검사: 잡음 {s['guard_caught']} · 놓침 {s['guard_missed']} · 0~6이라 놓침 {s['guard_missed_small']} · "
             f"근거에 같은 숫자가 있어 구별 불가 {s['guard_in_sources']}",
             f"- 검색 p50 {s['retrieve_p50_ms']} ms · p95 {s['retrieve_p95_ms']} ms · 색인 {s['index']}", "",
             "| id | 분류 | 모범 답 | 근거 순위 | 숫자 검사 | 실패 이유 |", "| --- | --- | --- | --- | --- | --- |"]
    for r in result["rows"]:
        ev = r.get("evidence") or {}
        why = []
        if not r["correct"]:
            why.append(f"결과 {r.get('outcome')}" + (f", 근거 없는 숫자 {r['unsupported']}" if r.get("unsupported") else ""))
        if ev.get("hit") is False:
            why.append("근거 못 찾음: " + ", ".join(ev.get("docs") or []))
        guard = ", ".join(f"{k}={v}" for k, v in (r.get("guard") or {}).items()) or "-"
        lines.append(f"| {r['id']} | {r['category']} | {'O' if r['correct'] else 'X'} | {ev.get('rank') or '-'} | "
                     f"{guard} | {'; '.join(why) or '-'} |")
    return "\n".join(lines) + "\n"


def run_free(settings: Settings, split: str, fake_models: bool) -> dict:
    import tempfile

    with tempfile.TemporaryDirectory(prefix="artiston-free-") as tmp:
        graph, searcher, index = build_free(settings, fake_models, Path(tmp))
        rows = asyncio.run(free_items(graph, searcher, load(split), snapshots()))
        graph.searcher.inner.store.client.close()
    return {"split": split, "models": "fake" if fake_models else "bge-m3 + reranker", "summary": free_summary(rows, index),
            "rows": rows}


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--split", choices=["dev", "test", "all"], default="test")
    ap.add_argument("--repeat", type=int, default=1)
    ap.add_argument("--check", action="store_true", help="free: golden set vs corpus and snapshots")
    ap.add_argument("--free", action="store_true", help="free: whole pipeline with a scripted LLM")
    ap.add_argument("--fake-models", action="store_true", help="with --free: hash models, flow only")
    args = ap.parse_args()
    settings = Settings()
    problems = check(settings)
    if problems:
        raise SystemExit("golden set problems:\n  " + "\n  ".join(problems))
    print(f"golden set OK ({len(load('all'))} items)")
    if args.check:
        return
    if args.free:
        split = args.split if any(a.startswith("--split") for a in sys.argv) else "all"
        result = run_free(settings, split, args.fake_models)
        RESULTS.mkdir(exist_ok=True)
        stem = RESULTS / ("artiston-free" + ("-fake" if args.fake_models else ""))
        stem.with_suffix(".json").write_text(json.dumps(result, ensure_ascii=False, indent=2, default=str),
                                             encoding="utf-8")
        stem.with_suffix(".md").write_text(free_report(result), encoding="utf-8")
        print(json.dumps(result["summary"], ensure_ascii=False, indent=2))
        return
    if not has_credentials(settings):
        raise SystemExit("skipped: no Claude credentials (src/ai/.env ANTHROPIC_API_KEY or `ant auth login`)")
    from aimanager.service import build

    service = build(settings)
    service.reindex()
    graph = service.graphs[ARTISTON]
    rows = asyncio.run(run_items(graph, load(args.split), snapshots(), settings.graph_timeout_seconds, args.repeat))
    result = {"split": args.split, "summary": summarize(rows), "rows": rows}
    RESULTS.mkdir(exist_ok=True)
    stem = RESULTS / f"artiston-{args.split}"
    stem.with_suffix(".json").write_text(json.dumps(result, ensure_ascii=False, indent=2, default=str), encoding="utf-8")
    stem.with_suffix(".md").write_text(report(result), encoding="utf-8")
    print(json.dumps(result["summary"], ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
