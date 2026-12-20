#!/usr/bin/env python3
"""14-day cost of the recommended setup from prices.json (deploy-cicd 4.2, ADR-019, T-$1).

  cost_model.py [--prices ci/prices.json] [--app t4g.medium] [--start 2026-12-22] [--days 14] [--out result.json]

exit 0 when the 14-day total (VAT included, KRW) is within the limit (27,000 = 30,000 minus a 10 % buffer),
exit 1 when it is over: the runner then takes the savings order of deploy-cicd 4.4 (only "AI off" automatically).

t4g.small has a free trial (750 on-demand hours a month through 2026-12-31): hours in that window cost 0
when --app t4g.small. Standard library only.
"""
from __future__ import annotations

import argparse
import json
import sys
from datetime import date, datetime, timedelta, timezone
from pathlib import Path

HERE = Path(__file__).resolve().parent
LIMIT_KRW = 27_000
HOURS_PER_MONTH = 730.0
FREE_TRIAL_TYPE = "t4g.small"
FREE_TRIAL_END = date(2026, 12, 31)
FREE_TRIAL_HOURS_PER_MONTH = 750

# deploy-cicd 4.2: fixed parts of the recommended setup
SETUP = {
    "app_disk_gb": 20,
    "eip": 1,
    "rds_class": "db.t4g.micro",
    "rds_storage_gb": 20,
    "misc_usd": 0.15,         # ECR · S3 · Lambda · SNS · Budgets · alarms near the free tier
    "cost_explorer_usd": 0.14,  # one Cost Explorer call a day for 14 days
}


def free_trial_hours(start: date, hours: int) -> int:
    """Hours of the run that fall on or before the end of the free trial (one month, so under 750)."""
    if start > FREE_TRIAL_END:
        return 0
    end_of_trial = datetime.combine(FREE_TRIAL_END + timedelta(days=1), datetime.min.time())
    run_start = datetime.combine(start, datetime.min.time())
    inside = int((end_of_trial - run_start).total_seconds() // 3600)
    return max(0, min(hours, inside, FREE_TRIAL_HOURS_PER_MONTH))


def model(prices: dict, app: str = "t4g.medium", start: date | None = None, days: int = 14, spot: bool = True,
          setup: dict | None = None) -> dict:
    s = dict(SETUP, **(setup or {}))
    hours = days * 24
    row = prices["ec2"][app]
    rate = row["spot"] if spot and row.get("spot") is not None else row["ondemand"]
    free = free_trial_hours(start, hours) if (start and app == FREE_TRIAL_TYPE) else 0
    lines = {
        f"app {app} ({'spot' if spot else 'on-demand'})": (hours - free) * rate,
        "app disk gp3": s["app_disk_gb"] * prices["ebs_gp3_gb_month"] * hours / HOURS_PER_MONTH,
        "public IPv4": s["eip"] * prices["ipv4_hour"] * hours,
        f"rds {s['rds_class']}": prices["rds"][s["rds_class"]] * hours,
        "rds storage gp3": s["rds_storage_gb"] * prices["rds_gp3_gb_month"] * hours / HOURS_PER_MONTH,
        "ecr s3 lambda sns budgets alarms": s["misc_usd"],
        "cost explorer daily": s["cost_explorer_usd"],
    }
    usd = sum(lines.values())
    krw = usd * (1 + prices.get("vat", 0.10)) * prices.get("usd_krw", 1450)
    return {
        "app": app, "spot": spot, "hours": hours, "free_trial_hours": free,
        "lines_usd": {k: round(v, 3) for k, v in lines.items()},
        "usd": round(usd, 2),
        "krw_vat": round(krw),
        "limit_krw": LIMIT_KRW,
        "within": krw <= LIMIT_KRW,
        "prices_source": prices.get("source", "unknown"),
    }


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--prices", default=str(HERE / "prices.json"))
    ap.add_argument("--app", default="t4g.medium")
    ap.add_argument("--start", type=date.fromisoformat)
    ap.add_argument("--days", type=int, default=14)
    ap.add_argument("--on-demand", action="store_true")
    ap.add_argument("--out")
    args = ap.parse_args(argv)
    p = Path(args.prices)
    if not p.exists():
        p = HERE / "prices.estimate.json"
    prices = json.loads(p.read_text(encoding="utf-8"))
    r = model(prices, args.app, args.start, args.days, not args.on_demand)
    r["at"] = datetime.now(timezone.utc).isoformat(timespec="seconds")
    text = json.dumps(r, ensure_ascii=False, indent=2)
    if args.out:
        Path(args.out).parent.mkdir(parents=True, exist_ok=True)
        Path(args.out).write_text(text + "\n", encoding="utf-8")
    print(f"cost: {r['app']} {r['days'] if 'days' in r else args.days}d ${r['usd']} = {r['krw_vat']:,} KRW "
          f"(limit {LIMIT_KRW:,}, prices {r['prices_source']}) -> {'within' if r['within'] else 'OVER'}")
    return 0 if r["within"] else 1


if __name__ == "__main__":
    sys.exit(main())
