#!/bin/bash
# ab.sh <label> : fresh stack, run pilot with fixed rates, save k6 log + stats + digest
set -e
L=$1
docker compose down -v >/dev/null 2>&1 || true
docker compose up -d --wait >/dev/null 2>&1
./stats.sh > stats-$L.csv 2>&1 & SP=$!
MSYS_NO_PATHCONV=1 docker run --rm --name mtbench-k6 -v "$(pwd -W 2>/dev/null || pwd):/w" -w /w -e RATES=${RATES:-150,250,350,450} -e STEP=40 grafana/k6 run pilot.js > k6-$L.log 2>&1 || true
kill $SP
docker exec mtbench-db-1 mysql -uroot -pbench_root -N -e "SELECT ROUND(SUM(SUM_TIMER_WAIT)/1e12,2), SUM(COUNT_STAR) FROM performance_schema.events_statements_summary_by_digest WHERE SCHEMA_NAME='music_tycoon'" 2>/dev/null > digest-$L.txt
grep -E "step:r|http_reqs" k6-$L.log | head -12
cat digest-$L.txt
