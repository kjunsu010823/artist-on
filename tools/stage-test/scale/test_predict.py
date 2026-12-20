"""predict.py on synthetic results: no Docker, no k6.  python -m unittest tools/stage-test/scale/test_predict.py"""

import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import predict  # noqa: E402

CLOUD = json.loads((Path(__file__).resolve().parent / "cloud.json").read_text(encoding="utf-8"))
LADDER = [40, 80, 160, 240, 320, 400, 480, 560]
META = {"measure_for": 40, "step_s": 30}


def fake(out: Path, c, mst_per_core: int, api_ms: float, db_ms: float, idle: float = 0.02) -> None:
    """k6 summary + log markers + CPU samples for one level, as sweep.sh writes them."""
    rates = [max(1, int(c * r + 0.5)) for r in LADDER]
    measure = max(1, int(c * 60 + 0.5))
    metrics, log, timeline = {}, [], []          # timeline: (start ms, end ms, rps)
    t = 1_000_000
    metrics["http_req_duration{step:measure}"] = {"p(95)": 15.0}
    metrics["http_reqs{step:measure}"] = {"count": measure * 40}
    log.append(f'msg="STEP measure {t}"')
    timeline.append((t, t + 40_000, measure))
    t += 45_000
    for r, per_core in zip(rates, LADDER):
        ok = per_core <= mst_per_core
        metrics[f"http_req_duration{{step:r{r}}}"] = {"p(95)": 20.0 if ok else 900.0, "p(99)": 30.0}
        metrics[f"http_reqs{{step:r{r}}}"] = {"count": r * 30 if ok else int(r * 30 * 0.8)}
        metrics[f"http_req_failed{{step:r{r}}}"] = {"value": 0.0}
        log.append(f'msg="STEP r{r} {t}"')
        timeline.append((t, t + 30_000, r))
        t += 35_000
        if not ok:
            break                                    # STOP_ON_FAIL
    api = db = 0.0
    tsv = []
    for ms in range(1_000_000 - 2000, t + 2000, 500):
        rps = next((x for a, b, x in timeline if a <= ms < b), 0)
        api += (idle + rps * api_ms / 1000) * 0.5 * 1e6
        db += (idle + rps * db_ms / 1000) * 0.5 * 1e6
        tsv.append(f"{ms} {int(api)} {int(db)}")
    (out / f"k6-{c}.json").write_text(json.dumps({"metrics": metrics}))
    (out / f"k6-{c}.log").write_text("\n".join(log))
    (out / f"cpu-{c}.tsv").write_text("\n".join(tsv))
    (out / f"cpu-{c}.json").write_text(json.dumps({"cpus": c, "rates": rates, "api_mem_peak": str(300 * 2**20),
                                                   "db_mem_peak": ""}))


class Predict(unittest.TestCase):
    def run_levels(self, specs, k=None):
        with tempfile.TemporaryDirectory() as d:
            out = Path(d)
            for s in specs:
                fake(out, *s)
            levels = [predict.level(out, str(s[0]), META, CLOUD["slo"]) for s in specs]
            return predict.predict(levels, CLOUD, k)

    def test_idle_and_per_request_cpu_are_separated(self):
        r = self.run_levels([(0.5, 320, 3.0, 2.0, 0.05), (1, 320, 3.0, 2.0, 0.05), (2, 320, 3.0, 2.0, 0.05)])
        self.assertTrue(r["validity"]["valid"], r["validity"])
        self.assertTrue(r["validity"]["mst_checked"])
        for lv in r["levels"]:
            self.assertAlmostEqual(lv["api_ms_per_req"], 3.0, delta=0.1)
            self.assertAlmostEqual(lv["db_idle_cores"], 0.05, delta=0.01)
        self.assertEqual([lv["mst"] for lv in r["levels"]], [160, 320, 640])

    def test_heavy_steps_are_not_fitted(self):
        # 0.5 CPU, 3 ms per request: steps from 80 rps (0.26 cores) up are past half the limit and are left out.
        r = self.run_levels([(0.5, 560, 3.0, 0.5, 0.02), (1, 560, 3.0, 0.5, 0.02)])
        lv = r["levels"][0]
        self.assertGreater(lv["api_heavy_steps"], 0)
        self.assertAlmostEqual(lv["api_ms_per_req"], 3.0, delta=0.1)
        self.assertIn("worst", r)

    def test_sustained_capacity_uses_the_credit_baseline(self):
        r = self.run_levels([(1, 320, 5.6, 5.4, 0.02), (2, 320, 5.6, 5.4, 0.02)])
        s = r["cloud"]["used"]["sustained"]
        # db: (0.2 - 0.02 / 0.5) x 1000 x 0.5 / 5.4 = 14.8 rps; app: (0.4 - 0.1 - 0.04) x 500 / 5.6 = 23.2 rps
        self.assertEqual(s["bottleneck"], "db")
        self.assertAlmostEqual(s["rps"], (0.2 - 0.04) * 500 / 5.4, delta=0.5)
        b = r["cloud"]["used"]["burst"]
        self.assertGreater(b["players"], s["players"] * 5)
        self.assertLess(r["cloud"]["low"]["burst"]["players"], b["players"])
        self.assertGreater(r["cloud"]["high"]["burst"]["players"], b["players"])

    def test_limit_not_reached_is_a_note_not_a_failure(self):
        r = self.run_levels([(1, 10_000, 3.0, 2.0), (2, 10_000, 3.0, 2.0)])
        self.assertTrue(r["validity"]["valid"])
        self.assertFalse(r["validity"]["mst_checked"])
        self.assertTrue(any("not reached" in n for n in r["validity"]["notes"]))

    def test_mst_not_following_cpu_is_invalid(self):
        # A lock or pool limit: doubling CPU does not raise MST.
        r = self.run_levels([(1, 160, 3.0, 2.0), (2, 80, 3.0, 2.0)])
        self.assertFalse(r["validity"]["valid"])
        self.assertIsNone(r["cloud"])

    def test_cpu_per_request_must_stay_put(self):
        r = self.run_levels([(0.5, 320, 9.0, 2.0), (1, 320, 4.5, 2.0), (2, 320, 2.2, 2.0)])
        self.assertFalse(r["validity"]["valid"])
        self.assertTrue(any("api CPU per request" in p for p in r["validity"]["problems"]))

    def test_surplus_cost(self):
        comp = {"app": {"ms": 1.0, "idle": 0.0}, "db": {"ms": 1.0, "idle": 0.0}}
        small = [s for s in predict.surplus(CLOUD, comp, 0.5) if s["peak_ccu"] == 30][0]
        self.assertEqual(small["surplus_usd_worst"], 0.0)
        big = predict.surplus({**CLOUD, "scenarios": [{"name": "x", "peak_ccu": 1000, "peak_hours_per_day": 1,
                                                       "days": 1}]}, {"app": {"ms": 5.6, "idle": 0.02},
                                                                      "db": {"ms": 5.4, "idle": 0.02}}, 0.5)[0]
        self.assertGreater(big["surplus_usd_worst"], 0)
        self.assertFalse(big["fits"])

    def test_report_renders(self):
        r = self.run_levels([(1, 320, 3.0, 2.0), (2, 320, 3.0, 2.0)])
        text = predict.report(r, CLOUD)
        self.assertIn("지속 (추가 요금 없음)", text)
        self.assertIn("유효", text)


if __name__ == "__main__":
    unittest.main()
