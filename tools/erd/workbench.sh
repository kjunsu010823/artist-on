#!/usr/bin/env bash
# Builds ERD.mwb with MySQL Workbench 8.0 and exports the diagram as Workbench draws it.
# usage (Git Bash, from tools/erd):  bash workbench.sh [positions.json]
#   applies wb_shifts.json if present; writes wb_overlaps.json (lines on top of each other / through tables)
#   needs: MySQL Workbench 8.0 (8.0.47 tested), .dots/full.json from `npm run build`
#   positions.json: table positions from wb_layout.js (default: wb_positions.json)
set -euo pipefail
cd "$(dirname "$0")"
WB="${WB:-/c/Program Files/MySQL/MySQL Workbench 8.0 CE/MySQLWorkbench.exe}"
ROOT="$(cd ../.. && pwd -W)"
HERE="$(pwd -W)"
TMP="$(cd "$(mktemp -d)" && pwd -W)"   # Windows form, readable by Workbench and python
POS="${1:-wb_positions.json}"

python -c "import json; json.dump(json.load(open('.dots/full.json', encoding='utf-8'))['layout'], open(r'$TMP/layout.json', 'w'))"

wait_for() { # file pattern seconds
  for _ in $(seq "$3"); do grep -q "$2" "$1" 2>/dev/null && return 0; sleep 1; done; return 1
}
stop_wb() { # close Workbench and drop its auto-save folders, or the next start asks to recover the model
  taskkill //IM MySQLWorkbench.exe //F >/dev/null 2>&1 || true; sleep 1
  rm -rf "$APPDATA/MySQL/Workbench/"*.mwbd 2>/dev/null || true
}

stop_wb
export ERD_SQL="$ROOT/docs/05-data/schema.sql" ERD_LAYOUT="$TMP/layout.json" ERD_MWB="$TMP/erd-$$.mwb" ERD_LOG="$TMP/build.log"
[ -f "$POS" ] && export ERD_POS="$HERE/$POS"
[ -f wb_shifts.json ] && export ERD_SHIFTS="$HERE/wb_shifts.json"
"$WB" --run-script "$HERE/workbench_build.py" --quit-when-done >/dev/null 2>&1 &
wait_for "$TMP/build.log" "saved\|Traceback" 120 || true
stop_wb
cat "$TMP/build.log"
cp "$TMP/build.log.sizes.json" wb_sizes.json
# a fresh file name each run: Workbench keeps an auto-save folder per model name

export ERD_PNG="$ROOT/docs/05-data/erd/ERD-workbench.png" ERD_SVG="$TMP/diagram.svg" ERD_LOG="$TMP/export.log"
unset ERD_PDF
"$WB" --run-script "$HERE/workbench_export.py" >/dev/null 2>&1 &
wait_for "$TMP/export.log" "done\|Traceback" 120 || true
stop_wb
cat "$TMP/export.log"
cp "$TMP/erd-$$.mwb" ../../ERD.mwb
# check the drawn lines: overlaps and lines through tables (wb_overlaps.json is input for wb_fix.py)
python wb_overlaps.py "$TMP/diagram.svg" wb_sizes.json "$POS" wb_overlaps.json
rm -rf "$TMP"
