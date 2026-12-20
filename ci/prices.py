#!/usr/bin/env python3
"""Read real Seoul prices from AWS and write ci/prices.json (ADR-019, T-$1).

  prices.py                 query AWS (aws CLI v2 with read-only pricing/ec2 rights)
  prices.py --offline       copy ci/prices.estimate.json (no AWS call; for local runs and tests)

Every value that cannot be read falls back to the estimate and is listed under "fallbacks", so the cost model
always runs and the report says which numbers are still guesses. Standard library only; the aws CLI does the
signing so no SDK is needed.
"""
from __future__ import annotations

import argparse
import json
import shutil
import statistics
import subprocess
import sys
from datetime import datetime, timedelta, timezone
from pathlib import Path

HERE = Path(__file__).resolve().parent
REGION = "ap-northeast-2"


def aws(*args: str) -> dict:
    out = subprocess.run(["aws", *args, "--output", "json"], capture_output=True, text=True, timeout=60)
    if out.returncode != 0:
        raise RuntimeError(out.stderr.strip()[:300])
    return json.loads(out.stdout or "{}")


def _filters(**kv: str) -> list[str]:
    return [f"Type=TERM_MATCH,Field={k},Value={v}" for k, v in kv.items()]


def parse_ondemand(price_list: list[str]) -> float | None:
    """Price List API returns JSON strings; take the hourly (or GB-month) USD of the OnDemand term."""
    for raw in price_list:
        item = json.loads(raw) if isinstance(raw, str) else raw
        for term in (item.get("terms", {}).get("OnDemand") or {}).values():
            for dim in (term.get("priceDimensions") or {}).values():
                usd = float(dim.get("pricePerUnit", {}).get("USD", "0") or 0)
                if usd > 0:
                    return usd
    return None


def get_products(service: str, **filters: str) -> float | None:
    data = aws("pricing", "get-products", "--region", "us-east-1", "--service-code", service,
               "--filters", *_filters(**filters), "--max-results", "10")
    return parse_ondemand(data.get("PriceList") or [])


def spot_median(itype: str, days: int = 7) -> float | None:
    start = (datetime.now(timezone.utc) - timedelta(days=days)).strftime("%Y-%m-%dT%H:%M:%SZ")
    data = aws("ec2", "describe-spot-price-history", "--region", REGION, "--instance-types", itype,
               "--product-descriptions", "Linux/UNIX", "--start-time", start)
    values = [float(p["SpotPrice"]) for p in data.get("SpotPriceHistory") or []]
    return statistics.median(values) if values else None


def placement_score(itype: str) -> int | None:
    data = aws("ec2", "get-spot-placement-scores", "--region", REGION, "--instance-types", itype,
               "--target-capacity", "1", "--region-names", REGION)
    scores = [s.get("Score") for s in data.get("SpotPlacementScores") or [] if s.get("Score") is not None]
    return max(scores) if scores else None


def collect(estimate: dict) -> dict:
    out = json.loads(json.dumps(estimate))
    fallbacks: list[str] = []

    def attempt(label: str, fn, *a, **kw):
        try:
            v = fn(*a, **kw)
        except Exception as e:  # network, rights, throttling: keep the estimate, say so
            fallbacks.append(f"{label}: {e}")
            return None
        if v is None:
            fallbacks.append(f"{label}: no price returned")
        return v

    for itype, row in out["ec2"].items():
        od = attempt(f"ec2 {itype} ondemand", get_products, "AmazonEC2", instanceType=itype, regionCode=REGION,
                     operatingSystem="Linux", tenancy="Shared", preInstalledSw="NA", capacitystatus="Used")
        if od:
            row["ondemand"] = od
        sp = attempt(f"ec2 {itype} spot", spot_median, itype)
        if sp:
            row["spot"] = sp
    for cls in list(out["rds"]):
        v = attempt(f"rds {cls}", get_products, "AmazonRDS", instanceType=cls, regionCode=REGION,
                    databaseEngine="MySQL", deploymentOption="Single-AZ")
        if v:
            out["rds"][cls] = v
    v = attempt("ebs gp3", get_products, "AmazonEC2", productFamily="Storage", volumeApiName="gp3", regionCode=REGION)
    if v:
        out["ebs_gp3_gb_month"] = v
    v = attempt("rds gp3", get_products, "AmazonRDS", productFamily="Database Storage", volumeType="General Purpose-GP3",
                regionCode=REGION, deploymentOption="Single-AZ")
    if v:
        out["rds_gp3_gb_month"] = v
    score = attempt("spot placement t4g.medium", placement_score, "t4g.medium")
    out["spot_placement_score"] = {"t4g.medium": score}
    # Public IPv4 is a published flat $0.005/h (deploy-cicd 4.1, confirmed); kept as is.
    out["source"] = "aws" if not fallbacks else "mixed"
    out["fallbacks"] = fallbacks
    out["at"] = datetime.now(timezone.utc).isoformat(timespec="seconds")
    return out


def main(argv=None) -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--offline", action="store_true")
    ap.add_argument("--out", default=str(HERE / "prices.json"))
    ap.add_argument("--usd-krw", type=float, help="exchange rate (default: the estimate's 1,450)")
    args = ap.parse_args(argv)
    estimate = json.loads((HERE / "prices.estimate.json").read_text(encoding="utf-8"))
    if args.offline:
        data = dict(estimate, fallbacks=["offline: every value is the design estimate"])
    else:
        if not shutil.which("aws"):
            print("aws CLI not found; use --offline for estimates", file=sys.stderr)
            return 1
        data = collect(estimate)
    if args.usd_krw:
        data["usd_krw"] = args.usd_krw
    Path(args.out).write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"prices: source={data['source']} fallbacks={len(data.get('fallbacks', []))} -> {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
