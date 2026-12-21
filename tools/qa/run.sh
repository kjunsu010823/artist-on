#!/usr/bin/env bash
# Runs one QA k6 suite in the stage network, then the ledger invariants (qa-test-plan 4.1, TW-04).
#   run.sh <suite> [KEY=value ...]     suite = file name in tools/qa/k6 without .js
# Output: tools/qa/results/<date>/<suite>-<HHMMSS>/ with k6.log, cases.txt, summary.json, invariants.txt.
# Exit code: k6's (thresholds or a crash) or 9 when an invariant has violations.
set -uo pipefail
QA=$(cd "$(dirname "$0")" && pwd)
SUITE=${1:?usage: run.sh <suite> [KEY=value ...]}; shift
OUT="$QA/results/$(date +%F)/$SUITE-$(date +%H%M%S)"
mkdir -p "$OUT"
envs=()
for kv in "$@"; do envs+=(-e "$kv"); done
win() { if command -v cygpath > /dev/null; then cygpath -m "$1"; else echo "$1"; fi; }
echo "suite=$SUITE out=$OUT $*"
MSYS_NO_PATHCONV=1 docker run --rm --network musictycoon-stage_default \
  ${K6_CPUS:+--cpuset-cpus "$K6_CPUS"} \
  -v "$(win "$QA/k6"):/scripts:ro" -v "$(win "$OUT"):/out" \
  -e OUT=/out "${envs[@]}" grafana/k6:1.4.0 run --quiet /scripts/"$SUITE".js 2>&1 | tee "$OUT/k6.log"
status=${PIPESTATUS[0]}
"$QA/stack.sh" invariants > "$OUT/invariants.txt" 2>&1 || status=9
echo "--- invariants"; cat "$OUT/invariants.txt"
grep -c '^FAIL' "$OUT/cases.txt" 2> /dev/null | sed 's/^/failed checks: /'
echo "exit=$status"
exit $status
