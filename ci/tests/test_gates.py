"""T-A1: the gate and verdict scripts give the expected answer on known inputs (deploy-test-plan 10).

Run: python -m unittest discover -s ci/tests   (ci/gate.sh A1 does this)
"""
from __future__ import annotations

import importlib.util
import json
import random
import sys
import unittest
from datetime import date
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def load(name: str, path: Path):
    spec = importlib.util.spec_from_file_location(name, path)
    mod = importlib.util.module_from_spec(spec)
    sys.modules[name] = mod
    spec.loader.exec_module(mod)
    return mod


compare = load("compare", ROOT / "tools/stage-test/compare.py")
check = load("check", ROOT / "infra/terraform/policy/check.py")
cost_model = load("cost_model", ROOT / "ci/cost_model.py")
prices_mod = load("prices", ROOT / "ci/prices.py")
ESTIMATE = json.loads((ROOT / "ci/prices.estimate.json").read_text(encoding="utf-8"))
PRICES = check.Prices(ESTIMATE)

TAGS = {"Project": "musictycoon", "Env": "test", "Owner": "junsu", "Expires": "2027-01-10", "ManagedBy": "terraform"}


def rc(rtype, name, after, before=None, actions=None):
    return {"address": f"{rtype}.{name}", "type": rtype, "name": name,
            "change": {"actions": actions or (["create"] if before is None else ["update"]),
                       "before": before, "after": after}}


def app_instance(itype="t4g.medium", **extra):
    v = {"instance_type": itype, "tags_all": dict(TAGS), "metadata_options": [{"http_tokens": "required"}],
         "instance_market_options": [{"market_type": "spot"}], "root_block_device": [{"volume_size": 20}]}
    v.update(extra)
    return v


def rds(cls="db.t4g.micro", **extra):
    v = {"instance_class": cls, "allocated_storage": 20, "publicly_accessible": False, "multi_az": False,
         "tags_all": dict(TAGS)}
    v.update(extra)
    return v


def plan(*changes):
    return {"format_version": "1.2", "resource_changes": list(changes)}


class CompareVerdicts(unittest.TestCase):
    def test_same_distribution_is_no_change(self):
        r = compare.judge([400, 404, 398], [401, 399, 403], higher_better=True)
        self.assertEqual(r["verdict"], "no_change")

    def test_ten_percent_shift_is_improved(self):
        r = compare.judge([400, 404, 398], [440, 445, 437], higher_better=True)
        self.assertEqual(r["verdict"], "improved")

    def test_lower_is_better_latency(self):
        self.assertEqual(compare.judge([120, 118, 122], [100, 101, 99])["verdict"], "improved")
        self.assertEqual(compare.judge([100, 101, 99], [120, 118, 122])["verdict"], "regressed")

    def test_cv_twenty_percent_is_unstable(self):
        r = compare.judge([300, 420, 360], [450, 455, 448], higher_better=True)
        self.assertGreater(r["baseline_cv"], 0.15)
        self.assertEqual(r["verdict"], "unstable")
        self.assertEqual(compare.EXIT[r["verdict"]], 3)

    def test_mixed_pairs_are_not_improved(self):
        # median better by 10 %, but one pair went the other way
        r = compare.judge([400, 404, 398], [440, 395, 445], higher_better=True)
        self.assertFalse(r["pairs_same_direction"])
        self.assertNotEqual(r["verdict"], "improved")

    def test_bootstrap_interval_must_exclude_zero(self):
        rnd = random.Random(1)
        a = [rnd.gauss(100, 10) for _ in range(400)]
        same = [rnd.gauss(100, 10) for _ in range(400)]
        faster = [rnd.gauss(80, 8) for _ in range(400)]
        self.assertEqual(compare.judge([120, 118, 122], [100, 101, 99], raw_a=a, raw_b=faster)["verdict"], "improved")
        self.assertNotEqual(compare.judge([120, 118, 122], [100, 101, 99], raw_a=a, raw_b=same)["verdict"], "improved")


class PolicyCheck(unittest.TestCase):
    def run_plan(self, p):
        out = check.check(p, PRICES)
        return out["result"], out

    def baseline(self):
        """The recommended setup already applied: no change in cost."""
        return [rc("aws_instance", "app", app_instance(), app_instance(), ["no-op"]),
                rc("aws_db_instance", "db", rds(), rds(), ["no-op"])]

    def test_clean_plan_passes(self):
        res, out = self.run_plan(plan(*self.baseline(),
                                      rc("aws_ssm_parameter", "x", {"name": "/musictycoon/test/app/x"})))
        self.assertEqual(res, "pass", out["evidence"])
        self.assertEqual(check.EXIT[res], 0)

    def test_nat_gateway_fails(self):
        res, out = self.run_plan(plan(*self.baseline(), rc("aws_nat_gateway", "nat", {"tags_all": dict(TAGS)})))
        self.assertEqual(res, "fail")
        self.assertEqual(check.EXIT[res], 1)
        self.assertEqual(out["evidence"][0]["rule"], "forbidden")

    def test_interface_endpoint_fails_gateway_passes(self):
        self.assertEqual(self.run_plan(plan(*self.baseline(), rc("aws_vpc_endpoint", "s3",
                         {"vpc_endpoint_type": "Gateway", "tags_all": dict(TAGS)})))[0], "pass")
        self.assertEqual(self.run_plan(plan(*self.baseline(), rc("aws_vpc_endpoint", "ssm",
                         {"vpc_endpoint_type": "Interface", "tags_all": dict(TAGS)})))[0], "fail")

    def test_instance_type_outside_allow_list_fails(self):
        res, _ = self.run_plan(plan(rc("aws_instance", "big", app_instance("m7g.xlarge"))))
        self.assertEqual(res, "fail")

    def test_ai_types_need_the_ai_role_tag(self):
        plain = app_instance("m7g.large")
        tagged = app_instance("m7g.large", tags_all=dict(TAGS, Role="ai"))
        self.assertIn("allowlist", [e.get("rule") for e in check.check(plan(rc("aws_instance", "a", plain)), PRICES)["evidence"]])
        self.assertNotIn("allowlist", [e.get("rule") for e in check.check(plan(rc("aws_instance", "a", tagged)), PRICES)["evidence"]])

    def test_public_rds_fails(self):
        res, out = self.run_plan(plan(rc("aws_db_instance", "db", rds(publicly_accessible=True), rds())))
        self.assertEqual(res, "fail")
        self.assertIn("public", [e.get("rule") for e in out["evidence"]])

    def test_rds_class_outside_allow_list_fails(self):
        self.assertEqual(self.run_plan(plan(rc("aws_db_instance", "db", rds("db.m7g.large"))))[0], "fail")

    def test_ssh_or_mysql_open_to_the_world_fails_https_passes(self):
        def sg(port_from, port_to, cidr="0.0.0.0/0"):
            return {"ingress": [{"from_port": port_from, "to_port": port_to, "protocol": "tcp", "cidr_blocks": [cidr]}],
                    "tags_all": dict(TAGS)}
        base = self.baseline()
        self.assertEqual(self.run_plan(plan(*base, rc("aws_security_group", "ssh", sg(22, 22))))[0], "fail")
        self.assertEqual(self.run_plan(plan(*base, rc("aws_security_group", "db", sg(3306, 3306))))[0], "fail")
        self.assertEqual(self.run_plan(plan(*base, rc("aws_security_group", "web", sg(443, 443))))[0], "pass")
        self.assertEqual(self.run_plan(plan(*base, rc("aws_security_group", "ssh_me", sg(22, 22, "203.0.113.7/32"))))[0], "pass")
        rule = {"type": "ingress", "from_port": 0, "to_port": 65535, "protocol": "-1", "cidr_blocks": ["0.0.0.0/0"]}
        self.assertEqual(self.run_plan(plan(*base, rc("aws_security_group_rule", "all", rule)))[0], "fail")

    def test_imdsv1_fails(self):
        v = app_instance(metadata_options=[{"http_tokens": "optional"}])
        self.assertIn("imdsv1", [e.get("rule") for e in check.check(plan(rc("aws_instance", "a", v)), PRICES)["evidence"]])

    def test_missing_tags_fail(self):
        v = app_instance(tags_all={"Project": "musictycoon"})
        self.assertIn("tags", [e.get("rule") for e in check.check(plan(rc("aws_instance", "a", v)), PRICES)["evidence"]])

    def test_cost_increase_over_ten_percent_needs_a_human(self):
        # t4g.medium spot -> c7g.large spot (allowed type, but the hourly cost roughly doubles)
        res, out = self.run_plan(plan(rc("aws_instance", "app", app_instance("c7g.large"), app_instance()),
                                      rc("aws_db_instance", "db", rds(), rds(), ["no-op"])))
        self.assertEqual(res, "need_human", out)
        self.assertEqual(check.EXIT[res], 3)
        self.assertGreater(out["metrics"]["hourly_increase"], 0.10)

    def test_small_cost_change_passes(self):
        bigger_disk = app_instance(root_block_device=[{"volume_size": 24}])
        res, out = self.run_plan(plan(rc("aws_instance", "app", bigger_disk, app_instance()),
                                      rc("aws_db_instance", "db", rds(), rds(), ["no-op"])))
        self.assertEqual(res, "pass", out)

    def test_first_apply_is_new_spend_and_needs_a_human(self):
        res, out = self.run_plan(plan(rc("aws_instance", "app", app_instance()), rc("aws_db_instance", "db", rds())))
        self.assertEqual(res, "need_human")
        self.assertTrue(out["metrics"]["new_spend"])

    def test_asg_uses_its_launch_template_price(self):
        lt = {"name": "mt-app", "instance_type": "t4g.medium", "metadata_options": [{"http_tokens": "required"}],
              "instance_market_options": [{"market_type": "spot"}], "block_device_mappings": []}
        asg = {"desired_capacity": 1, "launch_template": [{"name": "mt-app"}], "tags_all": dict(TAGS)}
        two = dict(asg, desired_capacity=2)
        res, out = self.run_plan(plan(rc("aws_launch_template", "app", lt, lt, ["no-op"]),
                                      rc("aws_autoscaling_group", "app", two, asg)))
        self.assertEqual(res, "need_human")
        self.assertAlmostEqual(out["metrics"]["hourly_usd_after"], 2 * out["metrics"]["hourly_usd_before"], places=5)

    def test_diversified_spot_asg_prices_the_dearest_override_as_spot(self):
        lt = {"name": "mt-app", "instance_type": "t4g.medium", "metadata_options": [{"http_tokens": "required"}],
              "block_device_mappings": [{"ebs": [{"volume_size": 20}]}]}
        mip = [{"instances_distribution": [{"on_demand_base_capacity": 0, "on_demand_percentage_above_base_capacity": 0}],
                "launch_template": [{"launch_template_specification": [{"launch_template_name": "mt-app"}],
                                     "override": [{"instance_type": "t4g.medium"}, {"instance_type": "m7g.medium"}]}]}]
        asg = {"desired_capacity": 1, "mixed_instances_policy": mip, "tags_all": dict(TAGS)}
        out = check.check(plan(rc("aws_launch_template", "app", lt, lt, ["no-op"]),
                               rc("aws_autoscaling_group", "app", asg, asg, ["no-op"])), PRICES)
        disk = 20 * ESTIMATE["ebs_gp3_gb_month"] / 730
        self.assertAlmostEqual(out["metrics"]["hourly_usd_after"], ESTIMATE["ec2"]["m7g.medium"]["spot"] + disk, places=5)
        self.assertEqual(out["result"], "pass")
        big = dict(asg, mixed_instances_policy=[dict(mip[0], launch_template=[dict(mip[0]["launch_template"][0],
                   override=[{"instance_type": "c7g.4xlarge"}])])])
        self.assertIn("allowlist", [e.get("rule") for e in
                      check.check(plan(rc("aws_autoscaling_group", "app", big)), PRICES)["evidence"]])

    def test_deletes_are_not_policed(self):
        res, _ = self.run_plan(plan(*self.baseline(), rc("aws_nat_gateway", "old", None, {"tags_all": dict(TAGS)}, ["delete"])))
        self.assertEqual(res, "pass")


class CostModel(unittest.TestCase):
    def test_recommended_matches_design_table(self):
        r = cost_model.model(ESTIMATE)
        self.assertAlmostEqual(r["usd"], 17.12, places=2)  # deploy-cicd 4.2
        self.assertTrue(27_000 < r["krw_vat"] < 27_500)
        self.assertFalse(r["within"])  # recorded as P-11: the recommended setup is 300 won over the buffer line

    def test_free_trial_from_december_22(self):
        r = cost_model.model(ESTIMATE, app="t4g.small", start=date(2026, 12, 22))
        self.assertEqual(r["free_trial_hours"], 240)
        self.assertTrue(20_000 < r["krw_vat"] < 22_000)  # design: about 21,000
        self.assertTrue(r["within"])

    def test_no_free_trial_in_january(self):
        self.assertEqual(cost_model.model(ESTIMATE, app="t4g.small", start=date(2027, 1, 5))["free_trial_hours"], 0)


class PriceParsing(unittest.TestCase):
    def test_ondemand_price_from_price_list(self):
        item = {"terms": {"OnDemand": {"X.Y": {"priceDimensions": {"X.Y.Z": {
            "unit": "Hrs", "pricePerUnit": {"USD": "0.0416000000"}}}}}}}
        self.assertAlmostEqual(prices_mod.parse_ondemand([json.dumps(item)]), 0.0416)
        self.assertIsNone(prices_mod.parse_ondemand([]))


if __name__ == "__main__":
    unittest.main()
