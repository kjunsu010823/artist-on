#!/usr/bin/env bash
# deploy (ADR-014/015/021): ship deploy/ for this SHA to S3, then run deploy/bin/deploy.sh on the app node via SSM.
#   ci/deploy.sh <sha>            only inside a deploy window (ops/decisions.yaml q5, default 10-11 and 15-16 KST)
#   FORCE=1 ci/deploy.sh <sha>    outside the window (rollbacks, a human's choice)
# Exit 0 deployed (or already live), 1 failed (the node kept or restored the old color), 3 waiting for a window.
set -euo pipefail
cd "$(dirname "$0")/.."
SHA=${1:?usage: deploy.sh <sha>}
. ci/ssm.sh

in_window() {
  local now windows w
  now=$(TZ=Asia/Seoul date +%H:%M)
  windows=$(sed -nE 's/^q5_deploy_windows: *\[(.*)\].*/\1/p' ops/decisions.yaml 2>/dev/null | tr -d '" ' | tr ',' ' ')
  [[ -n $windows ]] || windows="10:00-11:00 15:00-16:00"
  for w in $windows; do [[ ! $now < ${w%-*} && $now < ${w#*-} ]] && return 0; done
  return 1
}
if [[ -z ${FORCE:-} ]] && ! in_window; then
  echo "deploy: outside the deploy window ($(TZ=Asia/Seoul date +%H:%M) KST); waiting for the next one"
  exit 3
fi

BUCKET=$(ssm_param infra/artifact_bucket)
bundle=$(mktemp -d)/deploy-$SHA.tgz
tar -czf "$bundle" --exclude='deploy/.env' --exclude='deploy/state' deploy tools/stage-test/invariants.sql
aws s3 cp --only-show-errors "$bundle" "s3://$BUCKET/deploy/deploy-$SHA.tgz"

# On the node: unpack next to the live state (state/ and .env stay), then the blue/green script.
rm -f ops/deployed
set +e
out=$(ssm_run 900 "set -e
mkdir -p /opt/musictycoon && cd /opt/musictycoon
aws s3 cp --only-show-errors s3://$BUCKET/deploy/deploy-$SHA.tgz /tmp/deploy.tgz
tar -xzf /tmp/deploy.tgz && rm -f /tmp/deploy.tgz
cd deploy && bin/bootstrap.sh && bin/deploy.sh $SHA" 2>&1)
rc=$?
set -e
echo "$out"
(( rc == 0 )) || exit 1
# verify runs only when something changed (a scheduled run on a live SHA is "nothing to do").
grep -q 'nothing to do' <<< "$out" || { mkdir -p ops; echo "$SHA" > ops/deployed; }
