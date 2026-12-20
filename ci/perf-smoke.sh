#!/usr/bin/env bash
# perf-smoke T-P0 (ADR-015, ADR-022): 200 rps for 60 s on the staging stack; p95 <= baseline x 1.3 and no errors.
#   ci/perf-smoke.sh <sha>
# The k6 scenario (tools/stage-test/k6/rps.js) and its baseline come with the load tools (decisions-pending P-9);
# until they exist this step reports "skipped" and passes, so it never blocks a merge on a missing tool.
set -uo pipefail
cd "$(dirname "$0")/.."
SHA=${1:?usage: perf-smoke.sh <sha>}
SCRIPT=tools/stage-test/k6/rps.js
BASELINE=tools/stage-test/results/baseline-p0.json
if [[ ! -f $SCRIPT || ! -f $BASELINE ]]; then
  echo "perf-smoke: skipped ($SCRIPT or $BASELINE not there yet, decisions-pending P-9)"
  exit 0
fi
KEEP=1 ci/stage.sh "$SHA" > /dev/null || { echo "perf-smoke: staging failed"; exit 1; }
trap 'cd deploy && MSYS_NO_PATHCONV=1 docker compose -f compose.prod.yaml -f compose.stage.yaml --env-file .env \
  --env-file state/images.env --profile blue --profile green --profile worker down -v > /dev/null 2>&1' EXIT
out=$(mktemp)
MSYS_NO_PATHCONV=1 docker run --rm --network host -v "$PWD/tools/stage-test/k6:/k6:ro" -e RATE=200 -e DURATION=60s \
  -e BASE=https://localhost:28443 grafana/k6:1.4.0 run --quiet --summary-export /dev/stdout /k6/rps.js > "$out" || true
p95=$(python3 -c 'import json,sys; m=json.load(open(sys.argv[1]))["metrics"]; print(m["http_req_duration"]["p(95)"])' "$out")
errors=$(python3 -c 'import json,sys; m=json.load(open(sys.argv[1]))["metrics"]; print(m["http_req_failed"]["value"])' "$out")
base=$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1]))["p95_ms"])' "$BASELINE")
echo "perf-smoke: p95 ${p95} ms (baseline ${base} ms, limit x1.3), error rate ${errors}"
python3 -c 'import sys; p,b,e=map(float,sys.argv[1:]); sys.exit(0 if p <= b*1.3 and e == 0 else 1)' "$p95" "$base" "$errors"
