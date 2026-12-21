#!/usr/bin/env bash
# Routing and edge security checks against the QA staging stack (qa-test-plan 9.1 · 9.9).
#   checks.sh smk02 | sec02 | sec03 | sec04 | sec05 | all
# Each check prints "PASS|FAIL <id> <detail>" lines; the exit code is the number of failed lines.
set -uo pipefail
QA=$(cd "$(dirname "$0")" && pwd)
H=https://localhost:28443
R=(--resolve localhost:28443:127.0.0.1 --resolve admin.localhost:28443:127.0.0.1)
fails=0
ok() { echo "PASS $*"; }
no() { echo "FAIL $*"; fails=$((fails + 1)); }
code() { curl -sk "${R[@]}" -o /dev/null -w '%{http_code}' --max-time 10 "$@"; }
expect() { # expect ID WANTED(regex) curl-args...
  local id=$1 want=$2; shift 2
  local got; got=$(code "$@")
  [[ $got =~ ^($want)$ ]] && ok "$id $* -> $got" || no "$id $* -> $got (want $want)"
}

smk02() {
  expect SMK-02 200 "$H/actuator/health"
  expect SMK-02 '200|201' -X POST "$H/api/v1/auth/guest"
  expect SMK-02 200 "https://admin.localhost:28443/"
  expect SMK-02 404 "$H/admin/"
  expect SMK-02 404 "$H/swagger-ui/index.html"
  expect SMK-02 308 "http://127.0.0.1:28080/"
  expect SMK-02 200 "http://127.0.0.1:28088/actuator/health"   # QA HTTP entry
  expect SMK-02 200 "http://127.0.0.1:28089/actuator/health"   # the same through Toxiproxy edge_http
}

sec02() {
  for p in /actuator/prometheus /actuator/env /actuator/info /v3/api-docs /swagger-ui.html; do
    expect SEC-02 '403|404' -X GET "$H$p"
  done
  # The development fixtures must be off, not only behind login: ask with a real player token.
  local t; t=$(curl -sk "${R[@]}" -X POST "$H/api/v1/auth/guest" | sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p')
  expect SEC-02 '403|404' -X POST "$H/api/v1/dev/agency" -H "Authorization: Bearer $t"
  expect SEC-02 '403|404' -X GET "$H/api/v1/dev/agency" -H "Authorization: Bearer $t"
  expect SEC-02 '403|404' -X POST "$H/admin/api/auth/login" -H 'Content-Type: application/json' -d '{}'
}

sec03() {
  # The staging allow list is every private range, so "outside" does not exist locally. Narrow it to an address
  # nobody has, recreate Caddy, expect 403 for the console, then put the default back.
  (cd "$QA/../../deploy" && ADMIN_ALLOW=10.255.255.1/32 "$QA/stack.sh" dc up -d --no-deps caddy > /dev/null 2>&1)
  sleep 3
  expect SEC-03 403 "https://admin.localhost:28443/"
  expect SEC-03 200 "$H/actuator/health"   # the game itself is not affected
  (cd "$QA/../../deploy" && "$QA/stack.sh" dc up -d --no-deps caddy > /dev/null 2>&1)
  sleep 3
  expect SEC-03 200 "https://admin.localhost:28443/"
}

sec04() {
  local h; h=$(curl -sk "${R[@]}" -D - -o /dev/null --max-time 10 "$H/actuator/health" | tr -d '\r')
  grep -qi '^strict-transport-security: max-age=' <<< "$h" && ok "SEC-04 HSTS" || no "SEC-04 HSTS missing"
  grep -qi '^x-content-type-options: nosniff' <<< "$h" && ok "SEC-04 nosniff" || no "SEC-04 nosniff missing"
  if grep -qi '^server:' <<< "$h"; then no "SEC-04 Server header: $(grep -i '^server:' <<< "$h")"; else ok "SEC-04 no Server header"; fi
  h=$(curl -sk "${R[@]}" -D - -o /dev/null --max-time 10 -X POST "$H/api/v1/auth/guest" | tr -d '\r')
  grep -qi '^strict-transport-security:' <<< "$h" && ok "SEC-04 HSTS on API" || no "SEC-04 HSTS missing on API"
}

sec05() {
  # The ARTIST ON session limit counts per client address (ai_install_issue). Three sessions with three different
  # forged X-Forwarded-For values must all be counted on one address, not on three.
  local before after rows issued c n=0
  before=$("$QA/stack.sh" sql "SELECT COUNT(*), COALESCE(SUM(issued),0) FROM ai_install_issue")
  for ip in 203.0.113.7 198.51.100.9 192.0.2.44; do
    c=$(code -X POST "$H/api/v1/ai/artiston/session" -H 'Content-Type: application/json' -H "X-Forwarded-For: $ip" \
      -H "X-Real-IP: $ip" -d "{\"installId\":\"$(python -c 'import uuid;print(uuid.uuid4())')\"}")
    [[ $c == 200 ]] && n=$((n + 1))
  done
  after=$("$QA/stack.sh" sql "SELECT COUNT(*), COALESCE(SUM(issued),0) FROM ai_install_issue")
  rows=$(( $(cut -f1 <<< "$after") - $(cut -f1 <<< "$before") ))
  issued=$(( $(cut -f2 <<< "$after") - $(cut -f2 <<< "$before") ))
  if (( n == 3 && issued == 3 && rows <= 1 )); then ok "SEC-05 forged X-Forwarded-For ignored (3 sessions, $issued counted, new address rows $rows)"
  else no "SEC-05 sessions ok=$n counted=$issued new address rows=$rows (want 3, 3, <=1)"; fi
}

neg03() {
  # Body limits live at the public entry (Caddy request_body 1MB): a 2 MB JSON must stop there.
  local t f; t=$(curl -sk "${R[@]}" -X POST "$H/api/v1/auth/guest" | sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p')
  f=$(mktemp); python -c "print('{\"sfxVolume\":1,\"bgmVolume\":1,\"pad\":\"' + 'x'*2*1024*1024 + '\"}')" > "$f"
  expect NEG-03 413 -X PUT "$H/api/v1/settings" -H "Authorization: Bearer $t" -H 'Content-Type: application/json' --data-binary "@$f"
  rm -f "$f"
  expect NEG-03 415 -X PUT "$H/api/v1/settings" -H "Authorization: Bearer $t" -H 'Content-Type: text/plain' -d hello
}

case ${1:-all} in
  smk02) smk02 ;; neg03) neg03 ;; sec02) sec02 ;; sec03) sec03 ;; sec04) sec04 ;; sec05) sec05 ;;
  all) smk02; sec02; sec04; sec05; sec03 ;;
  *) sed -n '2,4p' "$0"; exit 2 ;;
esac
exit $fails
