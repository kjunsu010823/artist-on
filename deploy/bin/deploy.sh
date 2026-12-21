#!/usr/bin/env bash
# Blue/green deploy on the app node (ADR-014, deploy-cicd 7.2). CI runs it through SSM Run Command:
#   deploy.sh <sha>            production: images from ECR, secrets from SSM
#   STAGE=1 deploy.sh <sha>    local staging (compose.stage.yaml): local images and a MySQL container
#   STAGE=1 EXTRA_COMPOSE=../tools/qa/compose.qa.yaml deploy.sh <sha>   staging plus the QA entry points (qa-test-plan 6)
# Steps: config -> pull -> stop worker -> start new color -> readiness -> smoke -> ANALYZE -> ops limits -> warm-up -> switch Caddy
#        -> stop old color -> start worker -> record. A failure before the switch leaves the old color serving.
set -Eeuo pipefail

SHA=${1:?usage: deploy.sh <git-sha>}
DIR=$(cd "$(dirname "$0")/.." && pwd)
cd "$DIR"
mkdir -p state
FILES=(-f compose.prod.yaml)
[[ -n ${STAGE:-} ]] && FILES+=(-f compose.stage.yaml)
# Staging only: production never reads an extra file.
[[ -n ${STAGE:-} && -n ${EXTRA_COMPOSE:-} ]] && FILES+=(-f "$EXTRA_COMPOSE")
SSM_PREFIX=${SSM_PREFIX:-/musictycoon/test}
READY_TIMEOUT=${READY_TIMEOUT:-180}
WARMUP_SECONDS=${WARMUP_SECONDS:-30}
HTTPS_PORT=${HTTPS_PORT:-$([[ -n ${STAGE:-} ]] && echo 28443 || echo 443)}

# KEY=value lines only; never `source` (a value such as a JDBC query string holds '&').
load_env() { local k v; while IFS='=' read -r k v; do [[ $k =~ ^[A-Z_][A-Z0-9_]*$ ]] && export "$k=$v"; done < "$1"; }
log() { printf '%s %s\n' "$(date -u +%FT%TZ)" "$*" | tee -a state/deploy.log >&2; }
# MSYS_NO_PATHCONV: on Git Bash (local staging on Windows) keep container paths such as /etc/caddy as they are.
# Only here: curl needs the conversion for -o /dev/null. No effect on Linux.
dc() { MSYS_NO_PATHCONV=1 docker compose "${FILES[@]}" --env-file .env --env-file state/images.env "$@"; }
port_of() { case $1 in blue) echo 18081 ;; green) echo 18082 ;; worker) echo 18083 ;; esac; }
setvar() { # setvar KEY VALUE: update state/images.env in place
  local tmp; tmp=$(mktemp)
  grep -v "^$1=" state/images.env > "$tmp" || true
  echo "$1=$2" >> "$tmp"
  cat "$tmp" > state/images.env; rm -f "$tmp"
  export "$1=$2" # load_env exported the old value, and the shell beats --env-file in compose
}

# 1. Configuration. Production reads every parameter under $SSM_PREFIX into .env (mode 600, never committed).
write_env() {
  if [[ -n ${STAGE:-} ]]; then
    [[ -f .env ]] || cp stage.env.example .env
  else
    umask 077
    aws ssm get-parameters-by-path --path "$SSM_PREFIX/app" --recursive --with-decryption \
      --query 'Parameters[].[Name,Value]' --output text | while IFS=$'\t' read -r name value; do
        printf '%s=%s\n' "${name##*/}" "$value"
      done > .env.new
    mv .env.new .env
  fi
  load_env .env
  : "${API_IMAGE:?API_IMAGE missing in config}" "${MUSIC_TYCOON_DB_HOST:?}" "${MUSIC_TYCOON_DB_NAME:?}"
  local opts=${MUSIC_TYCOON_DB_OPTIONS:-connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true&sslMode=REQUIRED}
  grep -q '^MUSIC_TYCOON_DB_URL=' .env || \
    echo "MUSIC_TYCOON_DB_URL=jdbc:mysql://${MUSIC_TYCOON_DB_HOST}:${MUSIC_TYCOON_DB_PORT:-3306}/${MUSIC_TYCOON_DB_NAME}?${opts}" >> .env
  printf '%s' "${MUSIC_TYCOON_METRICS_TOKEN:-}" > state/metrics-token
  [[ -f state/images.env ]] || printf 'COLOR=none\n' > state/images.env
}

pull() {
  local image=$1
  if docker image inspect "$image" > /dev/null 2>&1; then return; fi
  if [[ -n ${STAGE:-} ]]; then log "missing local image $image"; return 1; fi
  if [[ $image == *.dkr.ecr.*.amazonaws.com/* ]]; then
    aws ecr get-login-password | docker login --username AWS --password-stdin "${image%%/*}" > /dev/null
  fi
  docker pull -q "$image" > /dev/null
}

wait_healthy() { # wait_healthy SERVICE
  local id status waited=0
  id=$(dc ps -q "$1")
  while (( waited < READY_TIMEOUT )); do
    status=$(docker inspect -f '{{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}' "$id" 2>/dev/null || echo gone)
    [[ $status == healthy ]] && return 0
    [[ $status == unhealthy || $status == gone ]] && break
    sleep 3; waited=$((waited + 3))
  done
  log "$1 not healthy after ${waited}s ($status)"; dc logs --tail 80 "$1" >&2 || true
  return 1
}

smoke() { # smoke PORT: readiness UP and the version we meant to start
  local base=http://127.0.0.1:$1 body code
  # No `curl | grep -q`: with pipefail, grep closing early can fail the pipeline (SIGPIPE) on a healthy server.
  body=$(curl -fsS --max-time 5 "$base/actuator/health/readiness") || { log "smoke: readiness unreachable"; return 1; }
  [[ $body == *'"UP"'* ]] || { log "smoke: readiness says $body"; return 1; }
  body=$(curl -fsS --max-time 5 "$base/actuator/info") || { log "smoke: info unreachable"; return 1; }
  [[ $body == *"\"sha\":\"$SHA\""* ]] || { log "smoke: info says $body, wanted $SHA"; return 1; }
  # Hidden from the internet, still answering inside: login path must reject an empty body, not crash.
  code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 5 -X POST "$base/api/v1/ai/artiston/session" \
    -H 'Content-Type: application/json' -d '{}') || code="curl-$?"
  [[ $code == 400 ]] || { log "smoke: session without id returned $code"; return 1; }
}

analyze() { # ADR-025: fresh statistics after migrations so the first queries get good plans
  dc run --rm --no-deps -T -e MYSQL_PWD="$MUSIC_TYCOON_DB_PASSWORD" dbtool '
    q="SELECT CONCAT(\"ANALYZE TABLE \`\", table_name, \"\`;\") FROM information_schema.tables
       WHERE table_schema = DATABASE() AND table_type = \"BASE TABLE\""
    mysql -h "$MUSIC_TYCOON_DB_HOST" -P "${MUSIC_TYCOON_DB_PORT:-3306}" -u "$MUSIC_TYCOON_DB_USER" -N -e "$q" "$MUSIC_TYCOON_DB_NAME" \
      | mysql -h "$MUSIC_TYCOON_DB_HOST" -P "${MUSIC_TYCOON_DB_PORT:-3306}" -u "$MUSIC_TYCOON_DB_USER" "$MUSIC_TYCOON_DB_NAME" > /dev/null' \
    && log "analyze: done" || log "analyze: skipped (failed, not fatal)"
}

# ADR-020 · decisions Q2 · P-4: operating limits, written after migrations on every deploy (a value changed by
# hand in the ops console is put back here on the next deploy; change OPS_CONFIG instead). Keys and values are
# checked before they reach SQL.
OPS_CONFIG=${OPS_CONFIG:-"ai.daily.cost.usd=1.00 ai.daily.questions=10 ai.artiston.daily.questions=10"}
ops_config() {
  local sql="" kv k v
  for kv in $OPS_CONFIG; do
    k=${kv%%=*} v=${kv#*=}
    [[ $k =~ ^[a-z][a-z.]*$ && $v =~ ^[0-9]+(\.[0-9]+)?$ ]] || { log "ops_config: bad entry '$kv'"; return 1; }
    sql+="INSERT INTO game_config (\`key\`, \`value\`) VALUES ('$k', '$v') ON DUPLICATE KEY UPDATE \`value\` = VALUES(\`value\`);"
  done
  [[ -n $sql ]] || return 0
  dc run --rm --no-deps -T -e MYSQL_PWD="$MUSIC_TYCOON_DB_PASSWORD" -e SQL="$sql" dbtool '
    mysql -h "$MUSIC_TYCOON_DB_HOST" -P "${MUSIC_TYCOON_DB_PORT:-3306}" -u "$MUSIC_TYCOON_DB_USER" -e "$SQL" "$MUSIC_TYCOON_DB_NAME"' \
    && log "ops_config: $OPS_CONFIG"
}

warm_up() { # ADR-012: JIT and pools warm before players arrive
  local end=$((SECONDS + WARMUP_SECONDS)) base=http://127.0.0.1:$1
  while (( SECONDS < end )); do
    for _ in 1 2 3 4 5; do curl -s -o /dev/null --max-time 2 "$base/actuator/health/readiness" & done
    curl -s -o /dev/null --max-time 2 -X POST "$base/api/v1/ai/artiston/session" -H 'Content-Type: application/json' -d '{}' &
    wait; sleep 0.2
  done
}

switch_to() { # switch_to COLOR: point Caddy at it. Written in place: the file is bind-mounted.
  sed "s/COLOR/$1/" caddy/upstream.caddy.template > state/upstream.caddy.new
  cat state/upstream.caddy.new > state/upstream.caddy; rm -f state/upstream.caddy.new
  if [[ -n $(dc ps -q --status running caddy) ]]; then
    dc exec -T caddy caddy reload --config /etc/caddy/Caddyfile --adapter caddyfile
  else
    dc up -d --no-deps caddy
  fi
}

public_check() { # through Caddy, as a player would
  local i body
  for i in 1 2 3 4 5 6 7 8 9 10; do
    body=$(curl -fsSk --max-time 5 --resolve "$DOMAIN:$HTTPS_PORT:127.0.0.1" "https://$DOMAIN:$HTTPS_PORT/actuator/health") \
      && [[ $body == *'"UP"'* ]] && return 0
    sleep 2
  done
  return 1
}

write_env
load_env state/images.env
# 0. A broken Caddyfile must stop us before anything changes.
[[ -f state/upstream.caddy ]] || sed "s/COLOR/blue/" caddy/upstream.caddy.template > state/upstream.caddy
dc run --rm --no-deps -T caddy caddy validate --config /etc/caddy/Caddyfile --adapter caddyfile > /dev/null 2>&1 \
  || { log "Caddyfile is not valid; nothing changed"; dc run --rm --no-deps -T caddy caddy validate --config /etc/caddy/Caddyfile 2>&1 | tail -3 >&2; exit 1; }

OLD=${COLOR:-none}
NEW=$([[ $OLD == blue ]] && echo green || echo blue)
NEW_PORT=$(port_of "$NEW")
# Same SHA already live and healthy: nothing to do (deploy-automation 6, T-A2).
if [[ $OLD != none && $(cat state/current 2>/dev/null) == "$SHA" ]] && \
   [[ $(docker inspect -f '{{.State.Health.Status}}' "$(dc ps -q "api-$OLD")" 2>/dev/null) == healthy ]]; then
  log "sha=$SHA already live on $OLD, nothing to do"; exit 0
fi
log "start sha=$SHA old=$OLD new=$NEW"
[[ -z ${STAGE:-} ]] && aws ssm put-parameter --name "$SSM_PREFIX/deploy/started" --value "$(date -u +%FT%TZ) $SHA" \
  --type String --overwrite > /dev/null || true # PITR reference point

[[ -n ${STAGE:-} ]] && dc up -d --wait db
pull "$API_IMAGE:$SHA"
[[ -n ${CADDY_IMAGE:-} && $CADDY_IMAGE != *:local ]] && pull "$CADDY_IMAGE"
[[ -n ${ADMIN_IMAGE:-} ]] && { pull "$ADMIN_IMAGE:$SHA" || log "admin image $SHA missing, keeping the old one"; }

# 2. Stop the worker so no job runs in two versions at once. Its unfinished work is completed by the read paths.
WORKER_WAS_RUNNING=$([[ -n $(dc --profile worker ps -q --status running worker) ]] && echo 1 || echo "")
[[ -n $WORKER_WAS_RUNNING ]] && dc --profile worker stop -t 20 worker

NEW_VAR="${NEW^^}_SHA"; NEW_WAS=${!NEW_VAR:-none}
rollback_new() {
  trap - ERR
  log "failed before the switch (line $1, status $2): removing $NEW, $OLD keeps serving"
  dc --profile "$NEW" rm -sf "api-$NEW" > /dev/null 2>&1 || true
  setvar "$NEW_VAR" "$NEW_WAS"
  [[ -n $WORKER_WAS_RUNNING ]] && dc --profile worker start worker || true
  exit 1
}
trap 'rollback_new $LINENO $?' ERR

# 3-4. New color: Flyway runs the (expand-only) migrations at start, then readiness, smoke, statistics, warm-up.
setvar "$NEW_VAR" "$SHA"
dc --profile "$NEW" up -d --no-deps --force-recreate "api-$NEW"
wait_healthy "api-$NEW"
smoke "$NEW_PORT"
analyze
ops_config
warm_up "$NEW_PORT"
log "$NEW ready"

# 5. Switch. From here on the new version serves players; later failures do not roll back (CI verify does).
trap - ERR
switch_to "$NEW"
setvar COLOR "$NEW"
if ! public_check; then
  # Players see errors through Caddy even though the new color passed its own checks: go back while the old one runs.
  if [[ $OLD != none ]]; then
    log "public check failed after the switch: back to $OLD"
    switch_to "$OLD"; setvar COLOR "$OLD"
    dc --profile "$NEW" rm -sf "api-$NEW" > /dev/null 2>&1 || true
    setvar "$NEW_VAR" "$NEW_WAS"
    [[ -n $WORKER_WAS_RUNNING ]] && dc --profile worker start worker || true
  else
    log "public check failed after the switch (first deploy, nothing to go back to)"
  fi
  dc logs --tail 20 caddy >&2 || true
  exit 1
fi

# 6-7. Old color down gracefully, new worker and console up.
[[ $OLD != none ]] && dc --profile "$OLD" stop -t 20 "api-$OLD" && dc --profile "$OLD" rm -f "api-$OLD" > /dev/null
setvar WORKER_SHA "$SHA"
dc --profile worker up -d --no-deps --force-recreate worker
if [[ -n ${ADMIN_IMAGE:-} ]] && docker image inspect "$ADMIN_IMAGE:$SHA" > /dev/null 2>&1; then
  setvar ADMIN_SHA "$SHA"; dc up -d --no-deps admin
fi
[[ -z ${STAGE:-} ]] && dc up -d --no-deps prometheus node-exporter
wait_healthy worker || log "warning: worker not healthy"

# 8. Record.
[[ -f state/current ]] && cp state/current state/previous
echo "$SHA" > state/current
if [[ -z ${STAGE:-} ]]; then
  prev=$(cat state/previous 2>/dev/null || echo none)
  aws ssm put-parameter --name "$SSM_PREFIX/deploy/previous" --value "$prev" --type String --overwrite > /dev/null
  aws ssm put-parameter --name "$SSM_PREFIX/deploy/current" --value "$SHA" --type String --overwrite > /dev/null
fi
log "done sha=$SHA color=$NEW"
