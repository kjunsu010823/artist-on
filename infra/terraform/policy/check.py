#!/usr/bin/env python3
"""Terraform plan policy check (ADR-017, ADR-019).

Reads `terraform show -json <plan>` output and decides:
  exit 0  pass         nothing forbidden, hourly cost not up by more than 10%
  exit 1  fail         forbidden resource, type outside the allow list, public
                       setting, IMDSv1, missing tags
  exit 3  need_human   no violation, but hourly cost rises by more than 10%
                       (or new spend from zero: the first apply is H1)

Usage: check.py plan.json [--prices ci/prices.json] [--out result.json]
Only the standard library is used, so it runs anywhere CI runs.
"""
from __future__ import annotations

import argparse
import json
import sys
from datetime import datetime, timezone
from pathlib import Path

FORBIDDEN = {
    "aws_nat_gateway": "NAT 게이트웨이 (ADR-006)",
    "aws_lb": "로드 밸런서 (ADR-005, Caddy 사용)",
    "aws_alb": "로드 밸런서 (ADR-005, Caddy 사용)",
    "aws_elb": "로드 밸런서 (ADR-005, Caddy 사용)",
    "aws_eks_cluster": "EKS (ADR-001)",
    "aws_ec2_client_vpn_endpoint": "클라이언트 VPN",
    "aws_rds_cluster": "Aurora (ADR-004)",
    "aws_elasticache_cluster": "ElastiCache (ADR-026)",
    "aws_elasticache_replication_group": "ElastiCache (ADR-026)",
}
EC2_ALLOWED = {"t4g.small", "t4g.medium", "m6g.medium", "m7g.medium", "c7g.large"}
EC2_AI_ALLOWED = {"m7g.large", "t4g.large"}
RDS_ALLOWED = {"db.t4g.micro", "db.t4g.small"}
WORLD = {"0.0.0.0/0", "::/0"}
WORLD_PORTS = {80, 443}  # anything else open to the world fails (T-C2-3)
REQUIRED_TAGS = ("Project", "Env", "Owner", "Expires", "ManagedBy")
UNTAGGABLE = {
    "aws_security_group_rule", "aws_vpc_security_group_ingress_rule",
    "aws_vpc_security_group_egress_rule", "aws_route", "aws_route_table_association",
    "aws_iam_role_policy", "aws_iam_role_policy_attachment", "aws_iam_policy_attachment",
    "aws_eip_association", "aws_s3_bucket_versioning", "aws_s3_bucket_public_access_block",
    "aws_s3_bucket_server_side_encryption_configuration", "aws_s3_bucket_lifecycle_configuration",
    "aws_s3_bucket_policy", "aws_lambda_permission", "aws_sns_topic_subscription",
    "aws_cloudwatch_event_target", "aws_autoscaling_lifecycle_hook", "aws_ssm_parameter",
    "aws_budgets_budget", "aws_ecr_lifecycle_policy", "aws_ce_anomaly_subscription",
    "aws_ce_anomaly_monitor", "aws_main_route_table_association", "aws_iam_instance_profile",
    "aws_db_subnet_group", "aws_db_parameter_group", "aws_launch_template", "aws_iam_openid_connect_provider",
}
HOURS_PER_MONTH = 730.0
COST_THRESHOLD = 0.10


def _one(v):
    """Terraform encodes nested blocks as lists; take the first element."""
    if isinstance(v, list):
        return v[0] if v else {}
    return v or {}


def _tags(values: dict) -> dict:
    return values.get("tags_all") or values.get("tags") or {}


def _is_ai(values: dict) -> bool:
    return _tags(values).get("Role") == "ai"


class Prices:
    def __init__(self, data: dict):
        self.d = data

    def ec2(self, itype: str, spot: bool) -> float:
        row = self.d.get("ec2", {}).get(itype)
        if row is None:
            return 0.0
        if spot and row.get("spot") is not None:
            return float(row["spot"])
        return float(row.get("ondemand", 0.0))

    def rds(self, cls: str) -> float:
        return float(self.d.get("rds", {}).get(cls, 0.0))

    def gb_hour(self, key: str) -> float:
        return float(self.d.get(key, 0.0)) / HOURS_PER_MONTH

    @property
    def ipv4(self) -> float:
        return float(self.d.get("ipv4_hour", 0.0))


def _template_cost(values: dict, prices: Prices, spot: bool | None = None, itype: str | None = None) -> float:
    """One instance from a launch template; spot and type can come from an ASG's mixed instances policy."""
    itype = itype or values.get("instance_type") or ""
    if spot is None:
        spot = bool(_one(values.get("instance_market_options")).get("market_type") == "spot")
    cost = prices.ec2(itype, spot)
    for bdm in values.get("block_device_mappings") or []:
        size = _one(bdm.get("ebs")).get("volume_size") or 0
        cost += size * prices.gb_hour("ebs_gp3_gb_month")
    return cost


def _asg_parts(values: dict) -> tuple[str | None, bool | None, list[str]]:
    """(template name, spot or None = follow the template, instance types from overrides)."""
    mip = _one(values.get("mixed_instances_policy"))
    if not mip:
        return _one(values.get("launch_template")).get("name"), None, []
    dist = _one(mip.get("instances_distribution"))
    spot = (dist.get("on_demand_base_capacity") or 0) == 0 and \
        dist.get("on_demand_percentage_above_base_capacity", 100) == 0
    lt = _one(mip.get("launch_template"))
    name = _one(lt.get("launch_template_specification")).get("launch_template_name")
    types = [o.get("instance_type") for o in lt.get("override") or [] if o.get("instance_type")]
    return name, spot, types


def hourly(rtype: str, values: dict | None, prices: Prices, templates: dict) -> float:
    """Hourly USD for one resource's values (None = absent)."""
    if not values:
        return 0.0
    if rtype == "aws_instance":
        spot = bool(_one(values.get("instance_market_options")).get("market_type") == "spot")
        cost = prices.ec2(values.get("instance_type") or "", spot)
        size = _one(values.get("root_block_device")).get("volume_size") or 0
        cost += size * prices.gb_hour("ebs_gp3_gb_month")
        if values.get("associate_public_ip_address"):
            cost += prices.ipv4
        return cost
    if rtype == "aws_autoscaling_group":
        n = values.get("desired_capacity")
        if n is None:
            n = values.get("max_size") or 0
        name, spot, types = _asg_parts(values)
        if name and name in templates:
            tvals = templates[name]
        elif templates:  # unknown link: charge the dearest template
            tvals = max(templates.values(), key=lambda v: _template_cost(v, prices))
        else:
            return 0.0
        # Diversified spot: price the dearest allowed type, so a plan never looks cheaper than it can be.
        per = max(_template_cost(tvals, prices, spot, t) for t in (types or [None]))
        return n * per
    if rtype == "aws_db_instance":
        cost = prices.rds(values.get("instance_class") or "")
        cost += (values.get("allocated_storage") or 0) * prices.gb_hour("rds_gp3_gb_month")
        if values.get("multi_az"):
            cost *= 2
        return cost
    if rtype == "aws_ebs_volume":
        return (values.get("size") or 0) * prices.gb_hour("ebs_gp3_gb_month")
    if rtype == "aws_eip":
        return prices.ipv4
    return 0.0


def _ports(rule: dict) -> tuple[int, int]:
    lo = rule.get("from_port")
    hi = rule.get("to_port")
    proto = str(rule.get("protocol") or rule.get("ip_protocol") or "")
    if proto in ("-1", "all"):
        return 0, 65535
    return int(lo if lo is not None else 0), int(hi if hi is not None else 65535)


def _world_rule_violation(rule: dict) -> str | None:
    cidrs = set(rule.get("cidr_blocks") or []) | set(rule.get("ipv6_cidr_blocks") or [])
    for key in ("cidr_ipv4", "cidr_ipv6"):
        if rule.get(key):
            cidrs.add(rule[key])
    if not cidrs & WORLD:
        return None
    lo, hi = _ports(rule)
    bad = [p for p in range(lo, hi + 1) if p not in WORLD_PORTS] if hi - lo < 1024 else [lo]
    if bad:
        return f"인터넷 전체에 {lo}-{hi} 포트 개방 (80 · 443만 허용)"
    return None


def check(plan: dict, prices: Prices) -> dict:
    violations: list[dict] = []
    changes = plan.get("resource_changes") or []

    # launch templates by name, for ASG cost (before and after)
    tmpl_before: dict[str, dict] = {}
    tmpl_after: dict[str, dict] = {}
    for rc in changes:
        if rc.get("type") != "aws_launch_template":
            continue
        ch = rc.get("change") or {}
        for vals, out in ((ch.get("before"), tmpl_before), (ch.get("after"), tmpl_after)):
            if vals:
                out[vals.get("name") or rc["address"]] = vals

    before_total = 0.0
    after_total = 0.0
    lines = []
    for rc in changes:
        addr = rc.get("address", "?")
        rtype = rc.get("type", "")
        ch = rc.get("change") or {}
        actions = ch.get("actions") or []
        after = ch.get("after")
        before = ch.get("before")
        b = hourly(rtype, before, prices, tmpl_before)
        a = hourly(rtype, after, prices, tmpl_after)
        before_total += b
        after_total += a
        if a or b:
            lines.append({"address": addr, "before_usd_h": round(b, 5), "after_usd_h": round(a, 5)})
        if actions in (["no-op"], ["read"], ["delete"]) or after is None:
            continue

        def bad(rule: str, why: str):
            violations.append({"address": addr, "rule": rule, "detail": why})

        if rtype in FORBIDDEN:
            bad("forbidden", FORBIDDEN[rtype])
        if rtype == "aws_vpc_endpoint" and (after.get("vpc_endpoint_type") or "Gateway") != "Gateway":
            bad("forbidden", "인터페이스형 VPC 엔드포인트 (ADR-006)")
        if rtype in ("aws_instance", "aws_launch_template"):
            itype = after.get("instance_type")
            allowed = EC2_ALLOWED | (EC2_AI_ALLOWED if _is_ai(after) or _is_ai(
                {"tags": _one(after.get("tag_specifications")).get("tags")}) else set())
            if itype and itype not in allowed:
                bad("allowlist", f"허용 목록 밖 인스턴스 유형 {itype}")
            meta = _one(after.get("metadata_options"))
            if meta.get("http_tokens") != "required":
                bad("imdsv1", "IMDSv2 강제(http_tokens=required)가 아님 (S3)")
        if rtype == "aws_autoscaling_group":
            _, _, types = _asg_parts(after)
            allowed = EC2_ALLOWED | (EC2_AI_ALLOWED if _is_ai(after) or any(
                t.get("key") == "Role" and t.get("value") == "ai" for t in after.get("tag") or []) else set())
            for t in types:
                if t not in allowed:
                    bad("allowlist", f"허용 목록 밖 인스턴스 유형 {t} (ASG 다양화)")
        if rtype == "aws_db_instance":
            cls = after.get("instance_class")
            if cls and cls not in RDS_ALLOWED:
                bad("allowlist", f"허용 목록 밖 RDS 클래스 {cls}")
            if after.get("publicly_accessible"):
                bad("public", "RDS publicly_accessible = true")
        if rtype == "aws_security_group":
            for rule in after.get("ingress") or []:
                why = _world_rule_violation(rule)
                if why:
                    bad("public", why)
        if rtype in ("aws_security_group_rule",) and after.get("type") == "ingress":
            why = _world_rule_violation(after)
            if why:
                bad("public", why)
        if rtype == "aws_vpc_security_group_ingress_rule":
            why = _world_rule_violation(after)
            if why:
                bad("public", why)
        if rtype == "aws_s3_bucket_public_access_block":
            for k in ("block_public_acls", "block_public_policy", "ignore_public_acls", "restrict_public_buckets"):
                if after.get(k) is False:
                    bad("public", f"S3 공개 차단 해제 {k}")
        if rtype.startswith("aws_") and rtype not in UNTAGGABLE and "create" in actions:
            tags = _tags(after)
            missing = [t for t in REQUIRED_TAGS if t not in tags]
            if missing and ("tags" in after or "tags_all" in after):
                bad("tags", "공통 태그 없음: " + ", ".join(missing))

    if before_total > 0:
        increase = (after_total - before_total) / before_total
    else:
        increase = float("inf") if after_total > 0 else 0.0

    if violations:
        result = "fail"
    elif increase > COST_THRESHOLD:
        result = "need_human"
    else:
        result = "pass"
    return {
        "stage": "policy",
        "result": result,
        "metrics": {
            "violations": len(violations),
            "hourly_usd_before": round(before_total, 5),
            "hourly_usd_after": round(after_total, 5),
            "hourly_increase": None if increase == float("inf") else round(increase, 4),
            "new_spend": before_total == 0 and after_total > 0,
            "prices_source": prices.d.get("source", "unknown"),
        },
        "evidence": violations + [{"cost": lines}],
        "at": datetime.now(timezone.utc).isoformat(timespec="seconds"),
    }


EXIT = {"pass": 0, "fail": 1, "need_human": 3}


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("plan")
    ap.add_argument("--prices", default=str(Path(__file__).resolve().parents[3] / "ci" / "prices.json"))
    ap.add_argument("--out")
    args = ap.parse_args(argv)
    plan = json.loads(Path(args.plan).read_text(encoding="utf-8"))
    p = Path(args.prices)
    if not p.exists():
        p = Path(__file__).resolve().parents[3] / "ci" / "prices.estimate.json"
    prices = Prices(json.loads(p.read_text(encoding="utf-8")))
    out = check(plan, prices)
    text = json.dumps(out, ensure_ascii=False, indent=2)
    if args.out:
        Path(args.out).parent.mkdir(parents=True, exist_ok=True)
        Path(args.out).write_text(text + "\n", encoding="utf-8")
    print(f"policy: {out['result']}  violations={out['metrics']['violations']}  "
          f"hourly ${out['metrics']['hourly_usd_before']} -> ${out['metrics']['hourly_usd_after']}")
    for v in out["evidence"]:
        if "rule" in v:
            print(f"  - [{v['rule']}] {v['address']}: {v['detail']}")
    return EXIT[out["result"]]


if __name__ == "__main__":
    sys.exit(main())
