#!/usr/bin/env bash
# RES-01: kill the live api container KILL_AT s into a 30-player mix and time how long until the game answers again.
set -Eeuo pipefail
cd "$(dirname "$0")"
KILL_AT=${KILL_AT:-60}
COLOR=$(cat ../deploy/state/current-color 2>/dev/null || ./stack.sh dc ps --format '{{.Service}}' | grep -o 'api-[a-z]*' | head -1)
./stack.sh auction-open 590 > /dev/null
(
  sleep "$KILL_AT"
  t0=$(date +%s.%N); echo "kill $COLOR $(date +%T.%3N)"
  # A crash, not an operator stop: SIGKILL the JVM from the Docker host (docker kill counts as a manual stop,
  # so the unless-stopped policy would not restart it).
  pid=$(MSYS_NO_PATHCONV=1 docker inspect -f '{{.State.Pid}}' "musictycoon-stage-$COLOR-1")
  MSYS_NO_PATHCONV=1 docker run --rm --pid=host --privileged alpine kill -9 "$pid"
  while :; do
    c=$(curl -s -o /dev/null -w '%{http_code}' --max-time 2 http://127.0.0.1:28088/api/v1/auth/guest -X POST || true)
    [[ $c == 201 ]] && break
    sleep 0.5
    if (( $(date +%s) - ${t0%.*} > 180 )); then echo "RES-01 FAIL no answer in 180 s"; exit 0; fi
  done
  echo "RES-01 answered again after $(python -c "import time;print(round(time.time()-$t0,1))") s ($(date +%T.%3N))"
  MSYS_NO_PATHCONV=1 docker inspect -f 'restarts={{.RestartCount}} status={{.State.Status}} health={{.State.Health.Status}}' "musictycoon-stage-$COLOR-1"
) &
K6_CPUS=${K6_CPUS:-12-15} ./run.sh cc SCENARIO=mix VUS=30 DURATION=${DURATION:-3m} "$@"
wait
