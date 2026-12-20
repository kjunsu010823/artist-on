#!/usr/bin/env bash
# Gate judge for the automatic runner (deploy-automation 3, ADR-021).
#   ci/gate.sh A0                 human preparation present? (values are never printed, only "there or not")
#   ci/gate.sh A1                 T-A1: gate scripts give the expected answers on known inputs
#   ci/gate.sh policy <plan.json> terraform plan policy + hourly cost change (ADR-017)
#   ci/gate.sh cost [args]        14-day cost model against 27,000 KRW (ADR-019, T-$1)
#   ci/gate.sh compare <case.json> before/after verdict (ADR-022)
# Writes ops/gates/<stage>.json {"stage","result","metrics","evidence","at"} and exits 0 pass / 1 fail / 3 need_human.
# Three failures of the same gate in a row (S1) stop the runner: the result turns into need_human with a note in
# ops/actions.jsonl.
set -Euo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"
STAGE=${1:?usage: gate.sh <A0|A1|policy|cost|compare> [args]}; shift || true
OUT_DIR=ops/gates; mkdir -p "$OUT_DIR"
OUT="$OUT_DIR/$STAGE.json"
PY=${PYTHON:-$(command -v python3 || command -v python)}
SSM_PREFIX=${SSM_PREFIX:-/musictycoon/test}
now() { date -u +%FT%TZ; }

action() { # action KIND DETAIL -> one JSON line in ops/actions.jsonl
  "$PY" -c 'import json,sys; print(json.dumps({"at":sys.argv[1],"stage":sys.argv[2],"kind":sys.argv[3],"detail":sys.argv[4]},ensure_ascii=False))' \
    "$(now)" "$STAGE" "$1" "$2" >> ops/actions.jsonl
}

write() { # write RESULT METRICS_JSON EVIDENCE_JSON
  "$PY" -c 'import json,sys; print(json.dumps({"stage":sys.argv[1],"result":sys.argv[2],"metrics":json.loads(sys.argv[3]),
"evidence":json.loads(sys.argv[4]),"at":sys.argv[5]},ensure_ascii=False,indent=2))' "$STAGE" "$1" "$2" "$3" "$(now)" > "$OUT"
}

secret_scan() { # S7: never keep a result file that holds a secret
  local f=$1
  if command -v gitleaks > /dev/null; then
    gitleaks detect --no-git --no-banner -s "$f" > /dev/null 2>&1 || { echo "secret-like value in $f" >&2; return 1; }
  elif grep -Eq 'AKIA[0-9A-Z]{16}|sk-ant-[A-Za-z0-9_-]{10,}|-----BEGIN [A-Z ]*PRIVATE KEY|glpat-[A-Za-z0-9_-]{10,}' "$f"; then
    echo "secret-like value in $f" >&2; return 1
  fi
}

finish() { # finish EXIT_CODE: S1 streak, secret scan, exit
  local code=$1 streak_file="$OUT_DIR/.$STAGE.fails" streak=0
  if ! secret_scan "$OUT"; then
    rm -f "$OUT"; action stop "S7 secret-like value in the $STAGE result; file removed"; exit 1
  fi
  if (( code == 1 )); then
    streak=$(( $(cat "$streak_file" 2>/dev/null || echo 0) + 1 )); echo "$streak" > "$streak_file"
    if (( streak >= 3 )); then
      action stop "S1 $STAGE failed $streak times in a row"
      "$PY" - "$OUT" <<'EOF'
import json, sys
p = sys.argv[1]; d = json.load(open(p, encoding="utf-8"))
d["result"] = "need_human"; d.setdefault("evidence", []).append({"stop": "S1: three failures in a row"})
json.dump(d, open(p, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
EOF
      code=3
    fi
  else
    rm -f "$streak_file"
  fi
  echo "gate $STAGE: $("$PY" -c 'import json,sys; print(json.load(open(sys.argv[1],encoding="utf-8"))["result"])' "$OUT") -> $OUT"
  exit "$code"
}

case $STAGE in
  A0)
    # Each line: name | command that succeeds when the item is present. Values are not read into the log.
    checks=(
      "aws-identity|aws sts get-caller-identity --output json"
      "cost-explorer|aws ce get-cost-and-usage --time-period Start=$(date -u -d '-2 day' +%F 2>/dev/null || date -u -v-2d +%F),End=$(date -u +%F) --granularity DAILY --metrics UnblendedCost"
      "duckdns-token|aws ssm get-parameter --name $SSM_PREFIX/edge/duckdns_token --query Parameter.Name"
      "alert-webhook|aws ssm get-parameter --name $SSM_PREFIX/app/MUSIC_TYCOON_ALERT_WEBHOOK_URL --query Parameter.Name"
      "admin-allow|aws ssm get-parameter --name $SSM_PREFIX/edge/admin_allow --query Parameter.Name"
      "docker|docker info --format '{{.ServerVersion}}'"
      "decisions|test -s ops/decisions.yaml"
    )
    [[ ${AI_ENABLED:-0} == 1 ]] && checks+=("anthropic-key|aws ssm get-parameter --name $SSM_PREFIX/ai/ANTHROPIC_API_KEY --query Parameter.Name")
    missing=(); present=()
    for c in "${checks[@]}"; do
      name=${c%%|*}; cmd=${c#*|}
      if bash -c "$cmd" > /dev/null 2>&1; then present+=("$name"); else missing+=("$name"); fi
    done
    ev=$("$PY" -c 'import json,sys; print(json.dumps([{"missing":m} for m in sys.argv[1:]]))' "${missing[@]}")
    if (( ${#missing[@]} == 0 )); then result=pass; code=0; else result=need_human; code=3; fi
    write "$result" "{\"present\":${#present[@]},\"missing\":${#missing[@]}}" "$ev"
    (( code == 3 )) && action wait "A0 needs: ${missing[*]}"
    finish "$code"
    ;;
  A1)
    log=$(mktemp)
    if "$PY" -m unittest discover -s ci/tests > "$log" 2>&1; then result=pass; code=0; else result=fail; code=1; fi
    ran=$(grep -Eo 'Ran [0-9]+' "$log" | grep -Eo '[0-9]+' || echo 0)
    failed=$(grep -Ec '^(FAIL|ERROR):' "$log" || true)
    ev=$("$PY" -c 'import json,sys; print(json.dumps([l for l in open(sys.argv[1],encoding="utf-8") if l.startswith(("FAIL:","ERROR:"))]))' "$log")
    rm -f "$log"
    write "$result" "{\"tests\":$ran,\"failed\":$failed}" "$ev"
    finish "$code"
    ;;
  policy)
    plan=${1:?usage: gate.sh policy <plan.json>}
    "$PY" infra/terraform/policy/check.py "$plan" --out "$OUT"; code=$?
    finish "$code"
    ;;
  cost)
    "$PY" ci/cost_model.py --out "$OUT.model" "$@"; code=$?
    metrics=$(cat "$OUT.model" 2>/dev/null || echo '{}'); rm -f "$OUT.model"
    [[ $code == 0 ]] && result=pass || result=fail
    write "$result" "$metrics" "[]"
    (( code == 1 )) && action alert "S5 14-day estimate over 27,000 KRW; savings order deploy-cicd 4.4 (only AI off is automatic)"
    finish "$code"
    ;;
  compare)
    case_file=${1:?usage: gate.sh compare <case.json>}
    verdict=$("$PY" tools/stage-test/compare.py --json "$case_file"); code=$?
    case $code in 0) result=pass ;; 3) result=need_human; action stop "S8 measurement unstable: $case_file" ;; *) result=fail ;; esac
    write "$result" "$verdict" "[]"
    finish "$code"
    ;;
  *)
    echo "unknown stage $STAGE (A0 A1 policy cost compare)" >&2; exit 1 ;;
esac
