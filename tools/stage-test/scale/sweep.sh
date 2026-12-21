#!/usr/bin/env bash
# Scale-down sweep (deploy-test-plan v4, 3.6): the same request mix at several CPU sizes on this PC.
# api and db get the same CPU size (LEVELS); k6 runs at the same time in its own container on other cores.
#   tools/stage-test/scale/sweep.sh [out_dir]
#   LEVELS="0.5 1 2"  API_IMAGE=musictycoon-api:<sha> (ci/build.sh)  K6_SET=12-15  PYTHON=python3
# A whole number N pins N whole cores with no quota. A fraction is a CPU quota on one core: the kernel cuts the
# container off inside each 100 ms period, which a real 2-vCPU node does not do, so fractional levels show extra
# latency (judge them on CPU per request, not on p95).
# Per level: fresh stack -> warm-up 60 s (JIT) -> fixed-rate step 40 s -> rate ladder that stops at the first failing
# step (MST). Container CPU is sampled twice a second the whole time; predict.py splits it per step into idle CPU and
# CPU per request, fits the levels and predicts the cloud node. Takes 3 to 7 minutes per level.
set -euo pipefail
orig=$(pwd)
cd "$(dirname "$0")"
here=$(pwd -W 2>/dev/null || pwd)
OUT=${1:-../results/$(date +%F)-scale}
case $OUT in /*) ;; *) OUT="$orig/$OUT" ;; esac
mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd); out_w=$(cd "$OUT" && (pwd -W 2>/dev/null || pwd))
LEVELS=${LEVELS:-"0.5 1 2"}
LADDER=${LADDER:-"40 80 160 240 320 400 480 560"}   # rps per whole core, scaled by the level; stops at the first miss
MEASURE_PER_CORE=${MEASURE_PER_CORE:-60}
MEASURE_FOR=40
STEP_S=30
export API_IMAGE=${API_IMAGE:-musictycoon-api:$(git rev-parse --short=12 HEAD)}
API_POOL=${API_POOL:-2,3,4,5}; DB_POOL=${DB_POOL:-6,7,8,9}
K6_SET=${K6_SET:-12-15}
PYTHON=${PYTHON:-python3}
case $PYTHON in /*) ;; */*) PYTHON="$orig/$PYTHON" ;; esac
docker image inspect "$API_IMAGE" > /dev/null 2>&1 || { echo "sweep: no image $API_IMAGE (run ci/build.sh first)"; exit 1; }
DC="docker compose -p mtscale -f compose.yaml"
SAMPLER=
cleanup() { [[ -n $SAMPLER ]] && kill "$SAMPLER" 2> /dev/null; docker rm -f mtscale-k6 > /dev/null 2>&1 || true
            $DC down -v > /dev/null 2>&1 || true; }
trap cleanup EXIT

stat_of() { MSYS_NO_PATHCONV=1 docker exec "mtscale-$1-1" cat "/sys/fs/cgroup/$2" 2> /dev/null || true; }
usec() { stat_of "$1" cpu.stat | awk '/^usage_usec/{print $2}'; }
scale() { awk -v c="$1" -v r="$2" 'BEGIN{v=int(c*r+0.5); print (v<1?1:v)}'; }
cores() { awk -v c="$1" 'BEGIN{n=int(c); if (n<c) n++; print n}'; }           # 0.5 -> 1, 2 -> 2
first() { echo "$2" | cut -d, -f"1-$1"; }

cat > "$OUT/meta.json" <<JSON
{"date": "$(date -Iseconds)", "commit": "$(git rev-parse HEAD)", "image": "$API_IMAGE", "levels": "$LEVELS",
 "ladder_per_core": "$LADDER", "api_pool": "$API_POOL", "db_pool": "$DB_POOL", "k6_set": "$K6_SET", "warm_s": 60,
 "measure_per_core": $MEASURE_PER_CORE, "measure_for": $MEASURE_FOR, "step_s": $STEP_S, "host": "$(uname -sr)"}
JSON

for c in $LEVELS; do
  n=$(cores "$c")
  export API_CPUS=$c DB_CPUS=$c API_SET=$(first "$n" "$API_POOL") DB_SET=$(first "$n" "$DB_POOL")
  echo "== level $c CPU (api $API_SET, db $DB_SET, k6 $K6_SET)"
  $DC down -v > /dev/null 2>&1 || true
  $DC up -d --wait > /dev/null 2>&1 || { $DC logs --tail 30; exit 1; }
  rates=$(for r in $LADDER; do scale "$c" "$r"; done | paste -sd, -)
  # Container CPU twice a second (one short `cat` inside each container: well under 1% of a core).
  ( while :; do echo "$(date +%s%3N) $(usec api) $(usec db)"; sleep 0.5; done ) > "$OUT/cpu-$c.tsv" &
  SAMPLER=$!
  MSYS_NO_PATHCONV=1 docker run --name mtscale-k6 --network mtscale_default --cpuset-cpus "$K6_SET" \
    -e GOMAXPROCS=4 -e BASE=http://api:8080 -e USERS=100 -e STEP=$STEP_S -e STOP_ON_FAIL=1 \
    -e WARM="$(scale "$c" 60)" -e WARM_FOR=60 -e MEASURE="$(scale "$c" "$MEASURE_PER_CORE")" -e MEASURE_FOR=$MEASURE_FOR \
    -e RATES="$rates" -v "$here/../k6:/k6:ro" -v "$out_w:/out" \
    grafana/k6:1.4.0 run --quiet --summary-export "/out/k6-$c.json" /k6/rps.js > "$OUT/k6-$c.log" 2>&1 || true
  # QA-D-007: the export carries setup_data, here 100 player tokens. Results are committed, so drop it.
  "$PYTHON" -c 'import json,sys; p=sys.argv[1]; d=json.load(open(p)); d.pop("setup_data",None); json.dump(d,open(p,"w"),indent=4)' "$OUT/k6-$c.json" || true
  kill "$SAMPLER" 2> /dev/null; SAMPLER=
  docker rm mtscale-k6 > /dev/null
  printf '{"cpus": %s, "rates": [%s], "api_mem_peak": "%s", "db_mem_peak": "%s"}\n' \
    "$c" "$rates" "$(stat_of api memory.peak)" "$(stat_of db memory.peak)" > "$OUT/cpu-$c.json"
  echo "   ladder $rates rps done"
done
"$PYTHON" predict.py "$OUT"
