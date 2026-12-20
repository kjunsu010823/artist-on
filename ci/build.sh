#!/usr/bin/env bash
# build (ADR-015, deploy-cicd 7.3): api · admin · caddy images, tag = commit SHA (8). Never `latest`.
#   ci/build.sh <sha>                local images for amd64 (MR pipeline, staging)
#   PUSH=1 REGISTRY=<acct>.dkr.ecr.ap-northeast-2.amazonaws.com ci/build.sh <sha>
#                                    linux/arm64 + linux/amd64 to ECR (master pipeline)
# Gradle and npm run once on the runner's own architecture ($BUILDPLATFORM in the Dockerfiles); only the runtime
# stage is per-architecture, so no Gradle under QEMU.
set -euo pipefail
cd "$(dirname "$0")/.."
SHA=${1:?usage: build.sh <sha>}
REGISTRY=${REGISTRY:-}
prefix() { [[ -n $REGISTRY ]] && echo "$REGISTRY/$1" || echo "$1"; }
API=$(prefix musictycoon-api) ADMIN=$(prefix musictycoon-admin) CADDY=$(prefix musictycoon-caddy)
# Caddy changes rarely: tag it by the content of deploy/caddy/Dockerfile so it is rebuilt only when that changes.
CADDY_TAG=c-$(sha256sum deploy/caddy/Dockerfile | cut -c1-12)

if [[ -n ${PUSH:-} ]]; then
  : "${REGISTRY:?REGISTRY is required with PUSH=1}"
  aws ecr get-login-password | docker login --username AWS --password-stdin "${REGISTRY%%/*}" > /dev/null
  docker buildx inspect mt-builder > /dev/null 2>&1 || docker buildx create --name mt-builder --use > /dev/null
  docker buildx use mt-builder
  plat=linux/arm64,linux/amd64
  docker buildx build --platform "$plat" --build-arg GIT_SHA="$SHA" -t "$API:$SHA" --push src/server
  docker buildx build --platform "$plat" -t "$ADMIN:$SHA" --push src/admin
  if ! docker buildx imagetools inspect "$CADDY:$CADDY_TAG" > /dev/null 2>&1; then
    docker buildx build --platform "$plat" -t "$CADDY:$CADDY_TAG" --push deploy/caddy
  fi
  # The node reads it into deploy/.env (deploy.sh write_env); the api/admin tag is the SHA given to deploy.sh.
  aws ssm put-parameter --name "${SSM_PREFIX:-/musictycoon/test}/app/CADDY_IMAGE" --value "$CADDY:$CADDY_TAG" \
    --type String --overwrite > /dev/null
else
  docker build -q --build-arg GIT_SHA="$SHA" -t "$API:$SHA" src/server > /dev/null
  docker build -q -t "$ADMIN:$SHA" src/admin > /dev/null
  docker image inspect "musictycoon-caddy:local" > /dev/null 2>&1 || docker build -q -t musictycoon-caddy:local deploy/caddy > /dev/null
fi
mkdir -p ops
printf 'API_IMAGE=%s\nADMIN_IMAGE=%s\nCADDY_IMAGE=%s\nSHA=%s\n' "$API" "$ADMIN" \
  "$([[ -n ${PUSH:-} ]] && echo "$CADDY:$CADDY_TAG" || echo musictycoon-caddy:local)" "$SHA" > ops/build.env
echo "build: $API:$SHA $ADMIN:$SHA ($([[ -n ${PUSH:-} ]] && echo pushed arm64+amd64 || echo local))"
