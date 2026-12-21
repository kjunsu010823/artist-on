#!/usr/bin/env bash
# RES-04: stop the worker STOP_AT s into k6/res04.js for STOP_FOR s, with gigs fast-forwarded while it is down.
set -Eeuo pipefail
cd "$(dirname "$0")"
STOP_AT=${STOP_AT:-35} STOP_FOR=${STOP_FOR:-180}
./stack.sh config-qa > /dev/null
(
  sleep "$STOP_AT"; echo "worker stop $(date +%T)"; ./stack.sh dc stop worker > /dev/null 2>&1
  ./stack.sh ff-gigs 45 > /dev/null 2>&1; sleep $((STOP_FOR - 45))
  ./stack.sh dc start worker > /dev/null 2>&1; echo "worker start $(date +%T)"
) &
./run.sh res04 WAIT=$((STOP_FOR + 20)) "$@"
wait
