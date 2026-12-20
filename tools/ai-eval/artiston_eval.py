"""ARTIST ON answer evaluation (ai-manager.md 15.6). Paid: calls Claude, except --check.

    cd src/ai
    .venv/Scripts/python ../../tools/ai-eval/artiston_eval.py --check           # free: golden set vs corpus/snapshots
    .venv/Scripts/python ../../tools/ai-eval/artiston_eval.py --split test      # paid: 22 questions, about 44 calls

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
from aimanager.games import ARTISTON  # noqa: E402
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


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--split", choices=["dev", "test", "all"], default="test")
    ap.add_argument("--repeat", type=int, default=1)
    ap.add_argument("--check", action="store_true", help="free: golden set vs corpus and snapshots")
    args = ap.parse_args()
    settings = Settings()
    problems = check(settings)
    if problems:
        raise SystemExit("golden set problems:\n  " + "\n  ".join(problems))
    print(f"golden set OK ({len(load('all'))} items)")
    if args.check:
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
