#!/usr/bin/env bash
# DEP-01: two blue/green deploys (FIRST then SECOND) while 30 players play. Judged: 5xx 0, connection failures 0.
set -Eeuo pipefail
cd "$(dirname "$0")"
FIRST=${FIRST:?} SECOND=${SECOND:?}
./stack.sh auction-open 590 > /dev/null
(
  sleep 30
  for sha in "$FIRST" "$SECOND"; do
    t0=$(date +%s); echo "deploy $sha start $(date +%T)"
    if ./stack.sh deploy "$sha" > "/tmp/dep01-$sha.log" 2>&1; then r=ok; else r=FAILED; fi
    echo "deploy $sha $r in $(( $(date +%s) - t0 )) s ($(date +%T)), live: $(cat ../deploy/state/current 2>/dev/null)"
    tail -3 "/tmp/dep01-$sha.log"
    sleep 15
  done
) &
K6_CPUS=${K6_CPUS:-12-15} ./run.sh cc SCENARIO=mix VUS=30 DURATION=${DURATION:-5m} "$@"
wait
