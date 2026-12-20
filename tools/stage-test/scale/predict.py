"""Scale-down prediction (deploy-test-plan v4 3.6).

    predict.py <results dir> [--k 0.52]        # after sweep.sh; --k after the cloud calibration (T-C3-2)

1. MST per level from the k6 ladder (p95 < 200 ms, errors < 0.5%, throughput >= 98% of the target rate). The ladder
   stops at the first failing step; when even the top step passes, MST is only a lower bound ("not reached").
2. Container CPU per step from the samples (cpu-<level>.tsv) between the step markers in the k6 log, skipping each
   step's first 5 s. A line through the steps gives, per container, idle CPU (cores) and CPU per request (ms).
   The curve bends down as load grows (CPU per request falls), and the cloud node will run light, so the line is
   fitted on the light steps only: under half the container's CPU limit. That also takes the larger, safer CPU per
   request. The fixed-rate step right after the warm-up still carries JIT work and is not fitted.
   The idle part matters on a small node: it is paid even with no players.
3. Validity of the scale-down: CPU per request must stay put across levels (CV <= 20%) and each level's line must
   fit (R^2 >= 0.9). When two whole-core levels both reached their MST, the MST ratio must also follow the CPU ratio
   (0.8x-1.2x). Fractional levels run under a CPU quota whose 100 ms cut-offs add latency a real node does not
   have, so they count for CPU, not for MST. Otherwise the result says "invalid" and nothing is predicted.
4. Cloud capacity per component: available vCPU = (burst: headroom x vCPU | sustained: credit baseline) - overhead
   - idle / k; rps = available x 1000 x k / CPU ms per request. Players = rps / rps_per_player.
5. Surplus CPU-credit cost for the scenarios in cloud.json (unlimited mode keeps speed and bills the excess).
Writes prediction.json and prediction.md into the results dir. Exit 0 = valid, 1 = invalid.
"""

from __future__ import annotations

import argparse
import bisect
import json
import re
import statistics
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
SKIP_MS = 5000
LIGHT = 0.5  # prediction fits steps under half the container's CPU limit: the cloud node runs light (30-100 players)


def step_metrics(summary: dict, step: str) -> dict | None:
    m = summary["metrics"]
    dur = m.get(f"http_req_duration{{step:{step}}}")
    reqs = m.get(f"http_reqs{{step:{step}}}")
    if not dur or not reqs or not reqs.get("count"):
        return None
    failed = m.get(f"http_req_failed{{step:{step}}}", {})
    return {"p95": dur.get("p(95)"), "p99": dur.get("p(99)"), "count": reqs.get("count", 0),
            "error_rate": failed.get("value", failed.get("rate", 0.0))}


def mst(summary: dict, rates: list[int], step_s: int, slo: dict) -> tuple[int, bool, list[dict]]:
    """(MST, reached, rows). reached = some step failed, so MST is the real limit rather than a lower bound."""
    best, failed, rows = 0, False, []
    for r in rates:
        s = step_metrics(summary, f"r{r}")
        if s is None:
            continue
        actual = s["count"] / step_s
        ok = s["p95"] < slo["p95_ms"] and s["error_rate"] < slo["error_rate"] and actual >= slo["throughput"] * r
        rows.append({"rate": r, "actual": round(actual, 1), "p95": round(s["p95"], 1), "error_rate": s["error_rate"],
                     "ok": ok})
        if ok and not failed:
            best = r
        failed |= not ok
    return best, failed, rows


def markers(log: str) -> dict[str, int]:
    return {m.group(1): int(m.group(2)) for m in re.finditer(r"STEP (\S+) (\d+)", log)}


def samples(tsv: str) -> list[tuple[int, int, int]]:
    rows = []
    for line in tsv.splitlines():
        parts = line.split()
        if len(parts) == 3 and all(p.isdigit() for p in parts):
            rows.append((int(parts[0]), int(parts[1]), int(parts[2])))
    return rows


def _at(rows: list[tuple[int, int, int]], t: int, col: int) -> float:
    i = bisect.bisect_left([r[0] for r in rows], t)
    if i <= 0:
        return rows[0][col]
    if i >= len(rows):
        return rows[-1][col]
    (t0, *a), (t1, *b) = rows[i - 1], rows[i]
    return a[col - 1] + (b[col - 1] - a[col - 1]) * (t - t0) / max(1, t1 - t0)


def cores(rows, start: int, end: int) -> tuple[float, float] | None:
    """Average cores used by api and db between start and end (epoch ms)."""
    if not rows or end - start < 2000 or start < rows[0][0] or end > rows[-1][0]:
        return None
    span = (end - start) / 1000
    return tuple((_at(rows, end, c) - _at(rows, start, c)) / 1e6 / span for c in (1, 2))


def fit(points: list[tuple[float, float]]) -> tuple[float, float, float] | None:
    """Least squares y = a + b x -> (a, b, R^2)."""
    if len(points) < 2:
        return None
    xs, ys = zip(*points)
    mx, my = statistics.mean(xs), statistics.mean(ys)
    sxx = sum((x - mx) ** 2 for x in xs)
    if sxx == 0:
        return None
    b = sum((x - mx) * (y - my) for x, y in points) / sxx
    a = my - b * mx
    ss_tot = sum((y - my) ** 2 for y in ys) or 1e-12
    r2 = 1 - sum((y - a - b * x) ** 2 for x, y in points) / ss_tot
    return a, b, r2


def level(out: Path, cpus: str, meta: dict, slo: dict) -> dict:
    summary = json.loads((out / f"k6-{cpus}.json").read_text(encoding="utf-8"))
    info = json.loads((out / f"cpu-{cpus}.json").read_text(encoding="utf-8"))
    step_s = meta.get("step_s", 30)
    best, reached, rows = mst(summary, info["rates"], step_s, slo)
    marks = markers((out / f"k6-{cpus}.log").read_text(encoding="utf-8", errors="replace"))
    tsv = out / f"cpu-{cpus}.tsv"
    smp = samples(tsv.read_text(encoding="utf-8")) if tsv.exists() else []
    passing = {f"r{r['rate']}" for r in rows if r["ok"]}
    api_pts, db_pts = [], []
    for name, start in marks.items():
        if name not in passing:
            continue
        dur = meta.get("measure_for", 40) if name == "measure" else step_s
        m = step_metrics(summary, name)
        c = cores(smp, start + SKIP_MS, start + dur * 1000)
        if m and c:
            rps = m["count"] / dur
            api_pts.append((rps, c[0]))
            db_pts.append((rps, c[1]))
    limit = float(cpus)
    out_level = {"cpus": float(cpus), "mst": best, "mst_reached": reached, "steps": rows,
                 "api_mem_peak_mb": _mb(info.get("api_mem_peak")), "db_mem_peak_mb": _mb(info.get("db_mem_peak"))}
    for key, pts in (("api", api_pts), ("db", db_pts)):
        light = [p for p in pts if p[1] < LIGHT * limit]
        out_level[f"{key}_heavy_steps"] = len(pts) - len(light)
        f = fit(light)
        out_level[f"{key}_idle_cores"] = round(max(0.0, f[0]), 4) if f else None
        out_level[f"{key}_ms_per_req"] = round(f[1] * 1000, 3) if f else None
        out_level[f"{key}_r2"] = round(f[2], 3) if f else None
        out_level[f"{key}_points"] = [(round(x, 1), round(y, 4)) for x, y in pts]
    return out_level


def _mb(raw) -> float | None:
    try:
        return round(int(str(raw).strip()) / 2**20, 1)
    except ValueError:
        return None


def validity(levels: list[dict]) -> dict:
    problems, notes = [], []
    for key in ("api", "db"):
        xs = [lv[f"{key}_ms_per_req"] for lv in levels if lv[f"{key}_ms_per_req"]]
        if len(xs) < 2:
            problems.append(f"{key}: CPU per request measured on fewer than two levels")
            continue
        cv = statistics.pstdev(xs) / statistics.mean(xs)
        if cv > 0.2:
            problems.append(f"{key} CPU per request moves with the CPU size (CV {cv:.0%} > 20%)")
        for lv in levels:
            if lv[f"{key}_r2"] is not None and lv[f"{key}_r2"] < 0.9:
                problems.append(f"{key} CPU is not a straight line of the load at {lv['cpus']} CPU (R^2 {lv[f'{key}_r2']})")
    whole = [lv for lv in levels if float(lv["cpus"]).is_integer() and lv["mst"]]
    reached = [lv for lv in whole if lv["mst_reached"]]
    for lv in whole:
        if not lv["mst_reached"]:
            notes.append(f"{lv['cpus']} CPU passed every step: MST >= {lv['mst']} rps (limit not reached)")
    for a, b in zip(reached, reached[1:]):
        ratio, expect = b["mst"] / a["mst"], b["cpus"] / a["cpus"]
        if not 0.8 * expect <= ratio <= 1.2 * expect:
            problems.append(f"MST {a['cpus']}->{b['cpus']} CPU grew {ratio:.2f}x, expected about {expect:.2f}x")
    return {"valid": not problems, "problems": problems, "notes": notes,
            "mst_checked": len(reached) >= 2}


def capacity(cloud: dict, comp: dict, k: float) -> dict:
    out = {}
    for mode in ("burst", "sustained"):
        res = {}
        for name in ("app", "db"):
            node, c = cloud[name], comp[name]
            total = cloud["headroom"] * node["vcpu"] if mode == "burst" else node["baseline_vcpu"]
            avail = total - node.get("overhead_vcpu", 0.0) - c["idle"] / k
            res[name] = max(0.0, avail * 1000 * k / c["ms"])
        limit = min(res.values())
        out[mode] = {"app_rps": round(res["app"], 1), "db_rps": round(res["db"], 1), "rps": round(limit, 1),
                     "bottleneck": "app" if res["app"] <= res["db"] else "db",
                     "players": int(limit / cloud["rps_per_player"])}
    return out


def need(cloud: dict, comp: dict, k: float, rps: float) -> dict:
    return {name: cloud[name].get("overhead_vcpu", 0.0) + comp[name]["idle"] / k + rps * comp[name]["ms"] / k / 1000
            for name in ("app", "db")}


def surplus(cloud: dict, comp: dict, k: float) -> list[dict]:
    rows = []
    for sc in cloud["scenarios"]:
        rps = sc["peak_ccu"] * cloud["rps_per_player"]
        n = need(cloud, comp, k, rps)
        hours = sc["peak_hours_per_day"] * sc["days"]
        usd = sum(max(0.0, n[x] - cloud[x]["baseline_vcpu"]) * cloud[x]["surplus_usd_per_vcpu_hour"]
                  for x in ("app", "db")) * hours
        rows.append({**sc, "rps": round(rps, 1), "app_vcpu": round(n["app"], 2), "db_vcpu": round(n["db"], 2),
                     "fits": all(n[x] <= cloud["headroom"] * cloud[x]["vcpu"] for x in ("app", "db")),
                     "surplus_usd_worst": round(usd, 3)})
    return rows


def predict(levels: list[dict], cloud: dict, k: float | None = None) -> dict:
    v = validity(levels)
    result = {"levels": levels, "validity": v, "k": None, "cloud": None}
    if not v["valid"]:
        return result
    pick = statistics.median

    def agg(key):
        return pick([lv[key] for lv in levels if lv[key] is not None])

    comp = {"app": {"ms": agg("api_ms_per_req"), "idle": agg("api_idle_cores")},
            "db": {"ms": agg("db_ms_per_req"), "idle": agg("db_idle_cores")}}
    worst = {"app": {"ms": max(lv["api_ms_per_req"] for lv in levels if lv["api_ms_per_req"]),
                     "idle": max(lv["api_idle_cores"] for lv in levels if lv["api_idle_cores"] is not None)},
             "db": {"ms": max(lv["db_ms_per_req"] for lv in levels if lv["db_ms_per_req"]),
                    "idle": max(lv["db_idle_cores"] for lv in levels if lv["db_idle_cores"] is not None)}}
    ks = {"used": k or cloud["k"]["prior"], "low": cloud["k"]["low"], "high": cloud["k"]["high"],
          "measured": k is not None}
    result.update(k=ks, local={x: {kk: round(vv, 4) for kk, vv in comp[x].items()} for x in comp},
                  cloud={name: capacity(cloud, comp, ks[name]) for name in ("used", "low", "high")},
                  worst={"local": worst, "cloud": capacity(cloud, worst, ks["low"])},
                  scenarios=surplus(cloud, comp, ks["used"]), scenarios_worst=surplus(cloud, worst, ks["low"]))
    return result


def report(r: dict, cloud: dict) -> str:
    v = r["validity"]
    lines = ["# 축소 시험 예측", "", "## 로컬 수준별 결과", "",
             "| CPU | MST (rps) | api: 바탕 코어 · ms/요청 (R²) | db: 바탕 코어 · ms/요청 (R²) | 메모리 최대 api · db | 단계 rps:p95 ms |",
             "| --- | --- | --- | --- | --- | --- |"]
    for lv in r["levels"]:
        steps = " · ".join(f"{s['rate']}:{s['p95']:.0f}{'' if s['ok'] else '✗'}" for s in lv["steps"])
        m = f"{lv['mst']}" if lv["mst_reached"] else f"≥ {lv['mst']} (미도달)"
        cap = {x: f", 무거운 {lv[f'{x}_heavy_steps']}단계 제외" if lv.get(f"{x}_heavy_steps") else "" for x in ("api", "db")}
        lines.append(f"| {lv['cpus']} | {m} | {_f(lv['api_idle_cores'])} · {_f(lv['api_ms_per_req'])} ({lv['api_r2']}{cap['api']}) | "
                     f"{_f(lv['db_idle_cores'])} · {_f(lv['db_ms_per_req'])} ({lv['db_r2']}{cap['db']}) | "
                     f"{lv['api_mem_peak_mb'] or '-'} · {lv['db_mem_peak_mb'] or '-'} MB | {steps} |")
    lines += ["", f"- 축소 유효성: **{'유효' if v['valid'] else '무효'}**"
              f" (MST 비례 검사 {'함' if v['mst_checked'] else '못 함: 처리 한계에 닿은 정수 코어 수준이 둘 미만'})"]
    lines += [f"  - 문제: {p}" for p in v["problems"]] + [f"  - 참고: {n}" for n in v["notes"]]
    if not r["cloud"]:
        lines += ["", "CPU가 비례하지 않아서 클라우드 예측을 내지 않는다. 원인을 찾은 뒤 다시 잰다."]
        return "\n".join(lines) + "\n"
    k, loc = r["k"], r["local"]
    lines += ["", f"## {cloud['app']['name']} + {cloud['db']['name']} 예측 (k = {k['used']}"
              f"{' 실측' if k['measured'] else ' 가정'}, 범위 {k['low']} ~ {k['high']})", "",
              f"로컬 코어 기준 api 바탕 {loc['app']['idle']} 코어 · {loc['app']['ms']:.2f} ms/요청, "
              f"db 바탕 {loc['db']['idle']} 코어 · {loc['db']['ms']:.2f} ms/요청 (수준별 중앙값). "
              f"순간은 vCPU의 {cloud['headroom']:.0%}까지, 지속은 크레딧 기준선까지 쓴다. 플레이어당 {cloud['rps_per_player']} rps.", "",
              "| 상태 | 처리량 (rps) | 동시 접속 | 병목 | k 범위의 동시 접속 |", "| --- | --- | --- | --- | --- |"]
    for mode, label in (("burst", "순간 (크레딧 사용)"), ("sustained", "지속 (추가 요금 없음)")):
        u, lo, hi = (r["cloud"][x][mode] for x in ("used", "low", "high"))
        lines.append(f"| {label} | {u['rps']} | **{u['players']}명** | {u['bottleneck']} | {lo['players']} ~ {hi['players']}명 |")
    w = r["worst"]["cloud"]
    lines += [f"| 최악 조합 (수준별 최댓값 · k {k['low']}) 순간 · 지속 | {w['burst']['rps']} · {w['sustained']['rps']} | "
              f"{w['burst']['players']} · {w['sustained']['players']}명 | {w['burst']['bottleneck']} · {w['sustained']['bottleneck']} | — |"]
    lines += ["", "| 시나리오 | 최대 동시 접속 | 필요 vCPU (앱 · DB) | 감당 | 추가 요금 | 최악 조합의 추가 요금 |",
              "| --- | --- | --- | --- | --- | --- |"]
    for s, sw in zip(r["scenarios"], r["scenarios_worst"]):
        lines.append(f"| {s['name']} | {s['peak_ccu']}명 × 하루 {s['peak_hours_per_day']}시간 × {s['days']}일 | "
                     f"{s['app_vcpu']} · {s['db_vcpu']} | {'O' if s['fits'] else 'X'} | ${s['surplus_usd_worst']} | "
                     f"${sw['surplus_usd_worst']} ({sw['app_vcpu']} · {sw['db_vcpu']}) |")
    return "\n".join(lines) + "\n"


def _f(x) -> str:
    return "-" if x is None else (f"{x:.3f}" if abs(x) < 1 else f"{x:.2f}")


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("results")
    ap.add_argument("--k", type=float, help="measured cloud factor from T-C3-2")
    ap.add_argument("--cloud", default=str(HERE / "cloud.json"))
    args = ap.parse_args()
    out = Path(args.results)
    cloud = json.loads(Path(args.cloud).read_text(encoding="utf-8"))
    meta = json.loads((out / "meta.json").read_text(encoding="utf-8"))
    levels = [level(out, c, meta, cloud["slo"]) for c in meta["levels"].split()]
    r = predict(levels, cloud, args.k)
    (out / "prediction.json").write_text(json.dumps(r, ensure_ascii=False, indent=2), encoding="utf-8")
    (out / "prediction.md").write_text(report(r, cloud), encoding="utf-8")
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    print(report(r, cloud))
    sys.exit(0 if r["validity"]["valid"] else 1)


if __name__ == "__main__":
    main()
