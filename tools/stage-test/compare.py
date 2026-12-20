#!/usr/bin/env python3
"""Before/after verdict for one metric (ADR-022, test plan 6-8, T-A1).

  compare.py --metric mst --higher-better --a 400,410,405 --b 450,455,448
  compare.py --metric p95_ms --a 120,118,125 --b 100,98,103 [--raw-a a.csv --raw-b b.csv]
  compare.py --json case.json      {"metric", "higher_better", "a": [...], "b": [...], "raw_a"?, "raw_b"?}

a = baseline runs, b = candidate runs, in A B A B A B order (pairs are a[i], b[i]).
Verdicts:
  improved   median change beats max(2 x CV, 5 %), every pair moves the same way, and (when raw samples are
             given) the bootstrap 95 % interval of the p95 difference excludes 0          exit 0
  no_change  none of the above                                                            exit 0
  regressed  worse by more than 10 %                                                      exit 1
  unstable   baseline CV above 15 % (S8): measure again before deciding                   exit 3
Standard library only.
"""
from __future__ import annotations

import argparse
import json
import random
import statistics
import sys
from pathlib import Path

CV_UNSTABLE = 0.15
MIN_EFFECT = 0.05
REGRESSION = 0.10
BOOTSTRAP = 2000


def cv(values: list[float]) -> float:
    m = statistics.mean(values)
    return statistics.stdev(values) / m if len(values) > 1 and m else 0.0


def p95(values: list[float]) -> float:
    s = sorted(values)
    return s[min(len(s) - 1, int(round(0.95 * (len(s) - 1))))]


def bootstrap_p95_diff(a: list[float], b: list[float], n: int = BOOTSTRAP, seed: int = 7) -> tuple[float, float]:
    rnd = random.Random(seed)
    diffs = []
    for _ in range(n):
        ra = [a[rnd.randrange(len(a))] for _ in a]
        rb = [b[rnd.randrange(len(b))] for _ in b]
        diffs.append(p95(rb) - p95(ra))
    diffs.sort()
    return diffs[int(0.025 * n)], diffs[int(0.975 * n) - 1]


def judge(a: list[float], b: list[float], higher_better: bool = False,
          raw_a: list[float] | None = None, raw_b: list[float] | None = None) -> dict:
    if len(a) < 2 or len(b) < 2:
        raise ValueError("need at least two runs on each side")
    noise = cv(a)
    ma, mb = statistics.median(a), statistics.median(b)
    change = (mb - ma) / ma if ma else 0.0
    gain = change if higher_better else -change  # > 0 means better
    threshold = max(2 * noise, MIN_EFFECT)
    pairs = list(zip(a, b))
    same_way = all(((y - x) if higher_better else (x - y)) > 0 for x, y in pairs)
    ci = None
    ci_ok = True
    if raw_a and raw_b:
        lo, hi = bootstrap_p95_diff(raw_a, raw_b)
        ci = [round(lo, 4), round(hi, 4)]
        ci_ok = (hi < 0) if not higher_better else (lo > 0)

    if noise > CV_UNSTABLE:
        verdict = "unstable"
    elif gain > threshold and same_way and ci_ok:
        verdict = "improved"
    elif -gain > REGRESSION:
        verdict = "regressed"
    else:
        verdict = "no_change"
    return {
        "verdict": verdict,
        "median_a": ma, "median_b": mb,
        "change": round(change, 4),
        "baseline_cv": round(noise, 4),
        "threshold": round(threshold, 4),
        "pairs_same_direction": same_way,
        "p95_diff_ci95": ci,
    }


EXIT = {"improved": 0, "no_change": 0, "regressed": 1, "unstable": 3}


def _nums(s: str) -> list[float]:
    return [float(x) for x in s.split(",") if x.strip()]


def _raw(path: str | None) -> list[float] | None:
    if not path:
        return None
    out = []
    for line in Path(path).read_text(encoding="utf-8").splitlines():
        cell = line.split(",")[-1].strip()
        try:
            out.append(float(cell))
        except ValueError:
            continue  # header
    return out


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--json")
    ap.add_argument("--metric", default="metric")
    ap.add_argument("--higher-better", action="store_true")
    ap.add_argument("--a")
    ap.add_argument("--b")
    ap.add_argument("--raw-a")
    ap.add_argument("--raw-b")
    args = ap.parse_args(argv)
    if args.json:
        case = json.loads(Path(args.json).read_text(encoding="utf-8"))
        metric, hb = case.get("metric", "metric"), bool(case.get("higher_better"))
        a, b, ra, rb = case["a"], case["b"], case.get("raw_a"), case.get("raw_b")
    else:
        metric, hb = args.metric, args.higher_better
        a, b, ra, rb = _nums(args.a), _nums(args.b), _raw(args.raw_a), _raw(args.raw_b)
    r = judge(a, b, hb, ra, rb)
    r["metric"] = metric
    print(json.dumps(r, ensure_ascii=False))
    return EXIT[r["verdict"]]


if __name__ == "__main__":
    sys.exit(main())
