#!/usr/bin/env bash
# test (deploy-cicd 7.1): server (Testcontainers MySQL 8.4, ArchUnit), admin console, AI service, gate scripts.
#   ci/test.sh [server|admin|ai|gates]...   default: all
set -euo pipefail
cd "$(dirname "$0")/.."
PY=${PYTHON:-$(command -v python3 || command -v python)}
parts=("$@"); (( ${#parts[@]} )) || parts=(server admin ai gates)
for part in "${parts[@]}"; do
  echo "== $part"
  case $part in
    server) (cd src/server && ./gradlew --no-daemon -q test) ;;
    admin) (cd src/admin && npm ci --no-audit --no-fund --silent && npm test --silent) ;;
    ai)
      # The AI tests need no API key or model download: they use fakes (src/ai/tests).
      (cd src/ai
       [[ -d .venv ]] || "$PY" -m venv .venv
       P=$([[ -x .venv/bin/python ]] && echo .venv/bin/python || echo .venv/Scripts/python)
       "$P" -m pip install -q -e '.[dev]'
       "$P" -m pytest -q tests) ;;
    gates) "$PY" -m unittest discover -s ci/tests ;;
    *) echo "unknown part $part" >&2; exit 2 ;;
  esac
done
echo "test: ok"
