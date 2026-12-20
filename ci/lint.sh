#!/usr/bin/env bash
# lint (deploy-cicd 7.1): secrets, shell, Dockerfiles, compose, Terraform format, Python syntax. Exit 1 on any error.
# Tools that are not installed are skipped with a note, so the same script runs on a bare PC and on the runner.
set -uo pipefail
cd "$(dirname "$0")/.."
fail=0
step() { printf '\n== %s\n' "$1"; }
bad() { echo "FAIL: $1"; fail=1; }
PY=${PYTHON:-$(command -v python3 || command -v python)}

step "secrets (gitleaks, S7)"
if command -v gitleaks > /dev/null; then
  gitleaks detect --no-banner --redact -v > /dev/null 2>&1 || bad "gitleaks found a secret"
else
  echo "skip: gitleaks not installed here (install it on the runner)"
fi

step "shell syntax"
for f in ci/*.sh deploy/bin/*.sh; do bash -n "$f" || bad "$f"; done
if command -v shellcheck > /dev/null; then shellcheck -S error ci/*.sh deploy/bin/*.sh || bad shellcheck; fi

step "Dockerfiles (hadolint)"
if command -v hadolint > /dev/null; then
  hadolint --failure-threshold error src/server/Dockerfile src/admin/Dockerfile deploy/caddy/Dockerfile || bad hadolint
else
  echo "skip: hadolint not installed"
fi

step "compose (prod + stage)"
(cd deploy && cp -n stage.env.example .env.lint 2>/dev/null; printf 'COLOR=none\n' > .images.lint
 docker compose -f compose.prod.yaml -f compose.stage.yaml --env-file .env.lint --env-file .images.lint config -q) \
  || bad "compose config"
rm -f deploy/.env.lint deploy/.images.lint

step "migrations: expand only (deploy-cicd 7.2 warns on drop / rename / NOT NULL in one deploy)"
base=${CI_MERGE_REQUEST_DIFF_BASE_SHA:-$(git merge-base HEAD origin/master 2>/dev/null || echo HEAD)}
for f in $(git diff --name-only --diff-filter=A "$base" -- 'src/server/src/main/resources/db/migration/*.sql' 2>/dev/null); do
  if grep -Eiq 'DROP[[:space:]]+(COLUMN|TABLE)|RENAME[[:space:]]+(COLUMN|TO)|CHANGE[[:space:]]+COLUMN|MODIFY[[:space:]].*NOT[[:space:]]+NULL' "$f"; then
    echo "WARN: $f has a contracting change; split it over two deploys (expand -> switch -> contract)"
  fi
done

step "terraform fmt"
if command -v terraform > /dev/null && [[ -d infra/terraform ]]; then
  terraform fmt -check -recursive infra/terraform || bad "terraform fmt"
else
  echo "skip: terraform not installed"
fi

step "python syntax (ci, policy, stage-test)"
"$PY" -m py_compile ci/*.py infra/terraform/policy/check.py tools/stage-test/compare.py || bad "python syntax"

echo; (( fail == 0 )) && echo "lint: ok" || echo "lint: failed"
exit $fail
