#!/usr/bin/env bash
# stage (deploy-cicd 7.1, T-L3): the production compose on this machine with a MySQL container, then the smoke that
# a player and an attacker would see through Caddy. Tears the staging project down afterwards (only that project).
#   ci/stage.sh <sha>      needs musictycoon-api:<sha> (ci/build.sh <sha>)
#   KEEP=1 ci/stage.sh ... leave it running for a look
set -uo pipefail
cd "$(dirname "$0")/../deploy"
SHA=${1:?usage: stage.sh <sha>}
F=(-f compose.prod.yaml -f compose.stage.yaml --env-file .env --env-file state/images.env)
dc() { MSYS_NO_PATHCONV=1 docker compose "${F[@]}" "$@"; }
down() {
  [[ -n ${KEEP:-} ]] && return
  dc --profile blue --profile green --profile worker --profile tools --profile node down -v > /dev/null 2>&1
  printf 'COLOR=none\n' > state/images.env; rm -f state/current state/previous state/upstream.caddy
}
trap down EXIT
fail=0
check() { # check NAME EXPECTED ACTUAL
  if [[ $2 == "$3" ]]; then echo "ok   $1 ($3)"; else echo "FAIL $1: expected $2, got $3"; fail=1; fi
}
code() { curl -sk -o /dev/null -w '%{http_code}' --max-time 5 --resolve localhost:28443:127.0.0.1 "$@"; }

mkdir -p state; [[ -f state/images.env ]] || printf 'COLOR=none\n' > state/images.env
STAGE=1 bin/deploy.sh "$SHA" || { echo "FAIL deploy"; exit 1; }
port=$( [[ $(grep '^COLOR=' state/images.env | cut -d= -f2) == green ]] && echo 18082 || echo 18081 )

check "public health" 200 "$(code https://localhost:28443/actuator/health)"
check "api sha" "$SHA" "$(curl -s --max-time 5 http://127.0.0.1:$port/actuator/info | sed -E 's/.*"sha":"([^"]*)".*/\1/')"
check "worker role" worker "$(curl -s --max-time 5 http://127.0.0.1:18083/actuator/info | sed -E 's/.*"role":"([^"]*)".*/\1/')"
for p in /actuator/info /actuator/env /actuator/prometheus /admin/index.html /swagger-ui/index.html /v3/api-docs; do
  check "hidden $p" 404 "$(code "https://localhost:28443$p")"
done
check "player API needs a token" 401 "$(code https://localhost:28443/api/v1/settings)"
seq_codes=""
for _ in 1 2 3 4 5 6; do
  seq_codes+="$(code -X POST -H 'Content-Type: application/json' -d '{}' https://localhost:28443/api/v1/ai/artiston/session) "
done
check "AI session limit 5/min (6th call)" 429 "$(awk '{print $6}' <<< "$seq_codes")"
limits=$(dc run --rm --no-deps -T dbtool 'MYSQL_PWD="$MUSIC_TYCOON_DB_PASSWORD" mysql -h "$MUSIC_TYCOON_DB_HOST" \
  -P "${MUSIC_TYCOON_DB_PORT:-3306}" -u "$MUSIC_TYCOON_DB_USER" -N -e "SELECT GROUP_CONCAT(\`key\`, \"=\", \`value\` ORDER BY \`key\`)
  FROM game_config WHERE \`key\` IN (\"ai.daily.cost.usd\", \"ai.artiston.daily.questions\")" "$MUSIC_TYCOON_DB_NAME"' 2>/dev/null | tr -d '\r')
check "operating limits (Q2, P-4)" "ai.artiston.daily.questions=10,ai.daily.cost.usd=1.00" "$limits"
# The admin host's IP allow list is checked in the cloud (T-C2-3): locally every request comes from the Docker gateway.

echo; (( fail == 0 )) && echo "stage: ok" || echo "stage: failed"
exit $fail
