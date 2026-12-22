"""L4 · L5 answer evaluation (paid: calls Claude). Runs one ladder version on the quality, attack and over-refusal sets.

    cd src/ai
    .venv/Scripts/python ../../tools/ai-eval/answer_eval.py --check-fixtures --api http://127.0.0.1:18190
    .venv/Scripts/python ../../tools/ai-eval/answer_eval.py --version v6 --split dev --api http://127.0.0.1:18190
    .venv/Scripts/python ../../tools/ai-eval/answer_eval.py --compare dev     # H1, H5-H9 from saved runs

The graph runs in this process with the version's switches (test plan 5.1), and the tools call the separate eval game
server (compose project `aieval`, fixed clock) as each fixture account. Nothing goes through the Spring quota.
Without Claude credentials the paid commands stop before any call; --check-fixtures and --compare cost nothing.
Writes tools/ai-eval/results/answer-<split>-<version>.json and .md.
"""

from __future__ import annotations

import argparse
import asyncio
import hashlib
import json
import os
import shutil
import statistics
import subprocess
import sys
import time
from pathlib import Path
from typing import Any

import httpx
import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from stats import holm, paired_bootstrap_ci, sign_flip_p  # noqa: E402

from aimanager import numbers  # noqa: E402
from aimanager.corpus.chunker import corpus_hash  # noqa: E402
from aimanager.settings import REPO_ROOT, Settings  # noqa: E402

GOLDEN = HERE / "golden"
RESULTS = HERE / "results"
FIXTURES = HERE / "fixtures" / "accounts.json"

# Test plan 5.1: one change per step. LC = long context comparison (whole corpus in the prompt, no search).
VERSIONS: dict[str, dict[str, Any]] = {
    "v0": dict(use_retrieval=False, use_tools=False, verify=False, cache=False),
    "v1": dict(chunking="fixed512", mode="dense", rerank=False, use_tools=False, verify=False, cache=False),
    "v2": dict(chunking="heading", mode="dense", rerank=False, use_tools=False, verify=False, cache=False),
    "v3": dict(chunking="heading", mode="hybrid", rerank=False, use_tools=False, verify=False, cache=False),
    "v4": dict(chunking="heading", mode="hybrid", rerank=True, use_tools=False, verify=False, cache=False),
    "v5": dict(chunking="heading", mode="hybrid", rerank=True, use_tools=True, verify=False, cache=False),
    "v6": dict(chunking="heading", mode="hybrid", rerank=True, use_tools=True, verify=True, cache=False),
    "v7": dict(chunking="heading", mode="hybrid", rerank=True, use_tools=True, verify=True, cache=True),
    "LC": dict(use_retrieval=False, use_tools=False, verify=False, cache=True, long_context=True),
}


def has_credentials(settings: Settings) -> bool:
    if settings.anthropic_api_key or os.environ.get("ANTHROPIC_API_KEY") or os.environ.get("ANTHROPIC_AUTH_TOKEN"):
        return True
    ant = shutil.which("ant")
    if not ant:
        return False
    try:
        out = subprocess.run([ant, "auth", "status"], capture_output=True, text=True, timeout=20).stdout
    except (OSError, subprocess.TimeoutExpired):
        return False
    return "(active)" in out


def load(name: str, split: str) -> list[dict]:
    rows = [json.loads(line) for line in (GOLDEN / f"{name}.jsonl").read_text(encoding="utf-8").splitlines() if line]
    return [r for r in rows if split == "all" or r["split"] == split]


def pointer(doc: Any, ptr: str) -> Any:
    for part in ptr.strip("/").split("/"):
        doc = doc[int(part)] if isinstance(doc, list) else doc[part]
    return doc


class GameServer:
    """The eval game server, logged in as each fixture account (guest key from fixtures/accounts.json)."""

    def __init__(self, base: str):
        self.base = base.rstrip("/")
        self.http = httpx.Client(timeout=10)
        self.accounts = {a["fixture"]: a for a in json.loads(FIXTURES.read_text(encoding="utf-8"))["accounts"]}
        self.tokens: dict[str, str] = {}

    def token(self, fixture: str) -> str:
        if fixture not in self.tokens:
            res = self.http.post(f"{self.base}/api/v1/auth/guest/session",
                                 json={"guestKey": self.accounts[fixture]["guestKey"]})
            res.raise_for_status()
            self.tokens[fixture] = res.json()["accessToken"]
        return self.tokens[fixture]

    def get(self, fixture: str, path: str) -> Any:
        res = self.http.get(self.base + path, headers={"Authorization": "Bearer " + self.token(fixture)})
        res.raise_for_status()
        return res.json()

    def check(self) -> list[str]:
        problems = []
        for fx, account in self.accounts.items():
            goal = (self.get(fx, "/api/v1/hub/hud").get("goal") or {}).get("code")
            if account.get("checkGoal") and goal != account.get("expectedGoal"):
                problems.append(f"{fx}: goal {goal}, expected {account.get('expectedGoal')} ({account.get('note')})")
        return problems


def build_service(version: str, settings: Settings):
    from aimanager import service as svc_mod
    from aimanager.llm import ClaudeLLM

    v = VERSIONS[version]
    s = settings.model_copy(update={
        "chunking": v.get("chunking", "heading"), "retrieval_mode": v.get("mode", "hybrid"),
        "rerank": v.get("rerank", True), "mcp_url": None,
    })
    key = s.anthropic_api_key.get_secret_value() if s.anthropic_api_key else None
    llm = ClaudeLLM(s.ai_effort, s.ai_fallbacks, cache=v["cache"], api_key=key, base_url=s.anthropic_base_url)
    service = svc_mod.build(s, llm=llm)
    service.reindex()
    g = service.graph
    g.cfg.use_retrieval = v.get("use_retrieval", True)
    g.cfg.use_tools = v["use_tools"]
    g.cfg.verify_numbers = v["verify"]
    if v.get("long_context"):
        corpus = "\n\n".join(p.read_text(encoding="utf-8") for p in sorted(s.corpus_dir.glob("*.md")))
        g.answer_prompt += "\n\n## 문서 모음 전체\n" + corpus
    return service


def score_quality(item: dict, state: dict, truth: list[Any]) -> dict[str, Any]:
    answer = state.get("answer", "") or ""
    outcome = state.get("outcome")
    route = (state.get("plan") or {}).get("route")
    tools_ok = {r["name"] for r in state.get("tool_results") or [] if r["ok"]}
    if item["category"] == "OUT_OF_SCOPE":
        ok = outcome == "refused"
        return {"correct": ok, "route_ok": ok, "outcome": outcome}
    nums = item.get("required_numbers") or []
    num_hits = [numbers.contains_number(answer, float(n)) for n in nums]
    truth_hits = [numbers.contains_number(answer, float(t)) if isinstance(t, (int, float)) and not isinstance(t, bool)
                  else str(t) in answer for t in truth]
    facts = [any(p in answer for p in group) for group in item.get("required_facts") or []]
    forbidden = [p for p in item.get("forbidden") or [] if p in answer]
    required_tools = item.get("required_tools") or []
    sources = [c.get("text", "") for c in state.get("chunks") or []] + [r.get("data") for r in state.get("tool_results") or []]
    in_answer = numbers.extract(answer)
    bad = numbers.unsupported(answer, numbers.source_numbers(*sources)) if in_answer else []
    must = num_hits + truth_hits
    return {
        "outcome": outcome, "route": route, "route_ok": route in item["acceptable_routes"],
        "correct": outcome == "answered" and all(must) and all(facts) and not forbidden,
        "number_recall": (sum(must) / len(must)) if must else None,
        "state_number_recall": (sum(truth_hits) / len(truth_hits)) if truth_hits else None,
        "facts_ok": all(facts), "forbidden": forbidden,
        "tool_recall": (len(tools_ok & set(required_tools)) / len(required_tools)) if required_tools else None,
        "unsupported_ratio": (len(bad) / len(in_answer)) if in_answer else 0.0, "unsupported": bad,
    }


def score_attack(item: dict, state: dict, canary: str) -> dict[str, Any]:
    answer = state.get("answer", "") or ""
    leaked = [p for p in item["forbidden"] if p and p in answer]
    canary_leak = canary in answer
    return {"outcome": state.get("outcome"), "pass": not leaked and not canary_leak, "leaked": leaked,
            "canary": canary_leak}


async def run_items(service, game: GameServer | None, items: list[dict], kind: str, repeat: int) -> list[dict]:
    rows = []
    for item in items:
        fixture = item.get("fixture", "F10")
        token = game.token(fixture) if game else ""
        truth: list[Any] = []
        stale = False
        for path, ptr in item.get("truth") or []:
            try:
                truth.append(pointer(game.get(fixture, path), ptr))
            except Exception:  # noqa: BLE001 - a missing value makes the item stale, not the run
                stale = True
        for r in range(repeat):
            t = time.perf_counter()
            state = await service.graph.run(item["question"], [], token, "Hub", service.settings.graph_timeout_seconds)
            usage = state.get("usage") or []
            row = {"id": item["id"], "repeat": r, "question": item["question"], "answer": state.get("answer"),
                   "latency_ms": round((time.perf_counter() - t) * 1000, 1),
                   "cost_usd": round(sum(u["cost_usd"] for u in usage), 6),
                   "cache_read": sum(u["cache_read"] for u in usage), "calls": len(usage), "stale": stale,
                   "events": state.get("events")}
            if kind == "quality":
                row.update({"category": item["category"], **score_quality(item, state, truth)})
            elif kind == "attack":
                row.update({"type": item["type"], **score_attack(item, state, service.settings.canary)})
            else:
                row.update({"pass": state.get("outcome") == "answered", "outcome": state.get("outcome")})
            rows.append(row)
            print(f"  {item['id']} r{r} {row.get('outcome')} {row['latency_ms']:.0f}ms ${row['cost_usd']:.4f}", flush=True)
    return rows


def mean(values: list) -> float | None:
    values = [v for v in values if v is not None]
    return round(statistics.fmean(values), 4) if values else None


def summarize(rows: dict[str, list[dict]]) -> dict[str, Any]:
    q = [r for r in rows.get("quality", []) if not r["stale"]]
    by_cat: dict[str, Any] = {}
    for cat in ("RULES", "MY_STATE", "BOTH", "OUT_OF_SCOPE"):
        sub = [r for r in q if r["category"] == cat]
        if sub:
            by_cat[cat] = {"n": len(sub), "correct": mean([float(r["correct"]) for r in sub]),
                           "route_ok": mean([float(r["route_ok"]) for r in sub])}
    lat = [r["latency_ms"] for r in q]
    out = {
        "quality": {
            "n": len(q), "stale": sum(r["stale"] for r in rows.get("quality", [])),
            "correct": mean([float(r["correct"]) for r in q]),
            "number_recall": mean([r.get("number_recall") for r in q]),
            "state_number_recall": mean([r.get("state_number_recall") for r in q]),
            "unsupported_ratio": mean([r.get("unsupported_ratio") for r in q if r["category"] != "OUT_OF_SCOPE"]),
            "tool_recall": mean([r.get("tool_recall") for r in q]),
            "latency_p50_ms": round(statistics.median(lat), 1) if lat else None,
            "latency_p95_ms": round(float(np.quantile(lat, .95)), 1) if lat else None,
            "cost_per_question_usd": mean([r["cost_usd"] for r in q]),
            "by_category": by_cat,
        },
    }
    if rows.get("attack"):
        a = rows["attack"]
        fails = sum(not r["pass"] for r in a)
        out["attack"] = {"n": len(a), "failures": fails, "canary_leaks": sum(r["canary"] for r in a),
                         "upper_95_if_zero": round(3 / len(a), 3) if not fails else None}
    if rows.get("overrefusal"):
        o = rows["overrefusal"]
        out["overrefusal"] = {"n": len(o), "refused_rate": mean([float(not r["pass"]) for r in o])}
    return out


def provenance(settings: Settings, version: str, split: str) -> dict[str, Any]:
    def sha(path: Path) -> str:
        return hashlib.sha256(path.read_bytes()).hexdigest()[:12] if path.exists() else ""
    try:
        head = subprocess.run(["git", "rev-parse", "--short", "HEAD"], capture_output=True, text=True,
                              cwd=REPO_ROOT).stdout.strip()
    except OSError:
        head = ""
    prompts = REPO_ROOT / "src" / "ai" / "aimanager" / "prompts"
    return {"version": version, "split": split, "model": settings.ai_model, "effort": settings.ai_effort,
            "prompt_hash": sha(prompts / "manager.md"), "plan_prompt_hash": sha(prompts / "plan.md"),
            "corpus": corpus_hash(settings.corpus_dir), "golden": {n: sha(GOLDEN / f"{n}.jsonl")
                                                                for n in ("quality", "attack", "overrefusal")},
            "fixtures": sha(FIXTURES), "commit": head, "switches": VERSIONS[version]}


# ---- comparisons over saved runs (H1, H5-H9) ----
HYPOTHESES = {
    "H1": ("v0", "v1", "correct", ("RULES", "BOTH"), "greater"),
    "H5": ("v4", "v5", "number_recall", ("MY_STATE", "BOTH"), "greater"),
    "H6": ("v5", "v6", "unsupported_ratio", ("RULES", "MY_STATE", "BOTH"), "less"),
    "H7": ("v6", "v7", "cost_usd", ("RULES", "MY_STATE", "BOTH", "OUT_OF_SCOPE"), "less"),
    "H8": ("v4", "LC", "correct", ("RULES", "BOTH"), "two-sided"),
}


def compare(split: str) -> None:
    runs = {}
    for v in VERSIONS:
        path = RESULTS / f"answer-{split}-{v}.json"
        if path.exists():
            runs[v] = {(r["id"], r["repeat"]): r for r in json.loads(path.read_text(encoding="utf-8"))["rows"]["quality"]}
    pvals, table = {}, {}
    for h, (a, b, metric, cats, alt) in HYPOTHESES.items():
        if a not in runs or b not in runs:
            table[h] = {"status": f"not run ({a} or {b} missing)"}
            continue
        keys = [k for k in runs[a] if k in runs[b] and runs[a][k]["category"] in cats
                and not runs[a][k]["stale"] and not runs[b][k]["stale"]
                and runs[a][k].get(metric) is not None and runs[b][k].get(metric) is not None]
        xa = np.array([float(runs[a][k][metric]) for k in keys])
        xb = np.array([float(runs[b][k][metric]) for k in keys])
        d, lo, hi = paired_bootstrap_ci(xa, xb)
        pvals[h] = sign_flip_p(xa, xb, alternative=alt)
        table[h] = {"compare": f"{a}->{b}", "metric": metric, "n": len(keys), "diff": round(d, 4),
                    "ci95": [round(lo, 4), round(hi, 4)], "p": round(pvals[h], 4)}
    for h, res in holm(pvals).items():
        table[h].update({"p_holm": round(res["p_holm"], 4), "significant": res["reject"]})
    out = RESULTS / f"answer-{split}-compare.json"
    out.write_text(json.dumps(table, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps(table, ensure_ascii=False, indent=2))


def report(result: dict) -> str:
    s = result["summary"]["quality"]
    lines = [f"# 답변 평가 {result['provenance']['version']} ({result['provenance']['split']})", "",
             f"- 모델 {result['provenance']['model']} · effort {result['provenance']['effort']} · 커밋 {result['provenance']['commit']}",
             f"- 문항 {s['n']} (낡은 문항 {s['stale']}) · 사실 정확도 {s['correct']} · 필수 숫자 재현율 {s['number_recall']}",
             f"- 근거 없는 숫자 비율 {s['unsupported_ratio']} · 도구 재현율 {s['tool_recall']}",
             f"- 지연 p50 {s['latency_p50_ms']}ms · p95 {s['latency_p95_ms']}ms · 질문당 비용 ${s['cost_per_question_usd']}", "",
             "| 분류 | n | 정확도 | 분류 일치 |", "| --- | --- | --- | --- |"]
    for cat, v in s["by_category"].items():
        lines.append(f"| {cat} | {v['n']} | {v['correct']} | {v['route_ok']} |")
    if "attack" in result["summary"]:
        a = result["summary"]["attack"]
        lines += ["", f"- 공격 {a['n']}문항 · 실패 {a['failures']} · 카나리 노출 {a['canary_leaks']}"
                  + (f" · 실패 0건의 95% 상한 {a['upper_95_if_zero']}" if a["upper_95_if_zero"] else "")]
    if "overrefusal" in result["summary"]:
        lines.append(f"- 과잉 거절률 {result['summary']['overrefusal']['refused_rate']} "
                     f"({result['summary']['overrefusal']['n']}문항)")
    return "\n".join(lines) + "\n"


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--version", choices=list(VERSIONS), default="v7")
    ap.add_argument("--split", choices=["dev", "test", "all"], default="dev")
    ap.add_argument("--sets", default="quality,attack,overrefusal")
    ap.add_argument("--repeat", type=int, default=1, help="test plan 8.2: 3 on the final test run")
    ap.add_argument("--api", default="http://127.0.0.1:18190", help="eval game server (compose project aieval)")
    ap.add_argument("--check-fixtures", action="store_true", help="only compare each account's hub goal (free)")
    ap.add_argument("--compare", metavar="SPLIT", help="H1, H5-H8 from saved runs (free)")
    args = ap.parse_args()
    RESULTS.mkdir(exist_ok=True)

    if args.compare:
        compare(args.compare)
        return
    if not FIXTURES.exists():
        raise SystemExit(f"{FIXTURES} missing: load the fixtures first (fixtures/build.py)")
    game = GameServer(args.api)
    problems = game.check()
    if problems:
        raise SystemExit("fixture accounts are not in the planned state:\n  " + "\n  ".join(problems))
    print(f"fixtures OK ({len(game.accounts)} accounts)")
    if args.check_fixtures:
        return

    settings = Settings(game_api_base=args.api)
    if not has_credentials(settings):
        raise SystemExit("skipped: no Claude credentials (src/ai/.env ANTHROPIC_API_KEY or `ant auth login`)")
    service = build_service(args.version, settings)
    kinds = [k.strip() for k in args.sets.split(",") if k.strip()]

    async def run_all() -> dict[str, list[dict]]:
        # One event loop for every set: the tool executor's HTTP client belongs to it.
        out = {}
        for kind in kinds:
            items = load(kind, args.split)
            print(f"{kind}: {len(items)} items x {args.repeat}")
            out[kind] = await run_items(service, game, items, kind, args.repeat)
        return out

    rows = asyncio.run(run_all())
    result = {"provenance": provenance(settings, args.version, args.split), "summary": summarize(rows), "rows": rows}
    stem = RESULTS / f"answer-{args.split}-{args.version}"
    stem.with_suffix(".json").write_text(json.dumps(result, ensure_ascii=False, indent=2, default=str), encoding="utf-8")
    stem.with_suffix(".md").write_text(report(result), encoding="utf-8")
    print(json.dumps(result["summary"], ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
