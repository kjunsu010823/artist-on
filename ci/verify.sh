#!/usr/bin/env bash
# verify (deploy-cicd 7.1): after a deploy, as players see it. On failure deploy the previous SHA (automatic rollback).
#   ci/verify.sh <sha>
# Checks: public health through the domain, the live api answers with this SHA (on the node: /actuator/info is not
# public), and over 5 minutes the 5xx share stays under 0.1 % (Prometheus on the node).
set -uo pipefail
cd "$(dirname "$0")/.."
SHA=${1:?usage: verify.sh <sha>}
[[ -f ops/deployed ]] || { echo "verify: nothing was deployed in this pipeline"; exit 0; }
. ci/ssm.sh
WATCH_SECONDS=${WATCH_SECONDS:-300}
fail() { echo "verify: $1"; rollback; exit 1; }
rollback() {
  local prev; prev=$(ssm_param deploy/previous 2>/dev/null || echo none)
  if [[ $prev == none || -z $prev || $prev == "$SHA" ]]; then echo "verify: no previous SHA to go back to"; return; fi
  echo "verify: rolling back to $prev"
  FORCE=1 ci/deploy.sh "$prev" || echo "verify: rollback failed, see the node"
}

DOMAIN=$(ssm_param app/DOMAIN) # SSM names under app/ are the .env keys (deploy.sh write_env)
body=$(curl -fsS --max-time 10 "https://$DOMAIN/actuator/health") || fail "public health unreachable"
[[ $body == *'"UP"'* ]] || fail "public health says $body"

info=$(ssm_run 60 'cd /opt/musictycoon/deploy && c=$(sed -n "s/^COLOR=//p" state/images.env)
port=$([ "$c" = green ] && echo 18082 || echo 18081); curl -fsS --max-time 5 http://127.0.0.1:$port/actuator/info') \
  || fail "could not read the live version"
[[ $info == *"\"sha\":\"$SHA\""* ]] || fail "live version is $info, wanted $SHA"

sleep "$WATCH_SECONDS"
ratio=$(ssm_run 60 "curl -fsS --max-time 5 http://127.0.0.1:19090/api/v1/query --data-urlencode \
'query=sum(rate(http_server_requests_seconds_count{status=~\"5..\"}[5m])) / clamp_min(sum(rate(http_server_requests_seconds_count[5m])), 1e-9)'" \
  | python3 -c 'import json,sys; r=json.load(sys.stdin)["data"]["result"]; print(r[0]["value"][1] if r else 0)') \
  || fail "could not read the 5xx share"
python3 -c 'import sys; sys.exit(0 if float(sys.argv[1]) < 0.001 else 1)' "$ratio" || fail "5xx share $ratio over 0.1 %"
echo "verify: ok (sha $SHA, 5xx share $ratio)"
