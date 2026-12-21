#!/usr/bin/env bash
# UF-11 (qa-test-plan 9.2): ARTIST ON AI session limits through the real HTTPS entry (Caddy rate_limit + server).
#   Caddy: 5 sessions per address per minute, the 6th is 429 from Caddy (no game code).
#   Server: 20 per address per hour (ai_install_issue), the 21st is 429 AI_SESSION_LIMIT.
#   AI is off: a question is 503 AI_UNAVAILABLE and does not use up the install's daily questions.
# Takes up to 5 minutes (it waits out the minute window). Prints PASS/FAIL lines; exit code = failures.
set -uo pipefail
QA=$(cd "$(dirname "$0")" && pwd)
H=https://localhost:28443
R=(--resolve localhost:28443:127.0.0.1)
fails=0
ok() { echo "PASS UF-11 $*"; }
no() { echo "FAIL UF-11 $*"; fails=$((fails + 1)); }
newid() { python -c 'import uuid;print(uuid.uuid4())'; }
session() { # prints "<status> <body>"
  local out
  out=$(curl -sk "${R[@]}" --max-time 10 -w '\n%{http_code}' -X POST "$H/api/v1/ai/artiston/session" \
    -H 'Content-Type: application/json' -d "{\"installId\":\"$(newid)\"}")
  echo "${out##*$'\n'} ${out%$'\n'*}"
}
issued() { "$QA/stack.sh" sql "SELECT COALESCE(MAX(issued),0) FROM ai_install_issue WHERE hour_start = DATE_FORMAT(NOW(), '%Y-%m-%d %H:00:00')"; }

# 1. Minute window: six in a row, the sixth must be Caddy's 429.
codes=() token=""
for i in 1 2 3 4 5 6; do
  r=$(session); codes+=("${r%% *}")
  [[ -z $token && ${r%% *} == 200 ]] && token=$(sed -n 's/.*"token":"\([^"]*\)".*/\1/p' <<< "$r")
  [[ $i == 6 ]] && sixth=$r
done
first5=$(printf '%s ' "${codes[@]:0:5}")
if [[ ${codes[5]} == 429 && $sixth != *AI_SESSION_LIMIT* ]]; then ok "6th in a minute is Caddy 429 (first five: $first5)"
else no "minute window: codes ${codes[*]} sixth=$sixth"; fi

# 2. Question with AI off: 503 AI_UNAVAILABLE, daily questions untouched.
if [[ -n $token ]]; then
  q=$(curl -sk "${R[@]}" --max-time 10 -w ' %{http_code}' -X POST "$H/api/v1/ai/artiston/chat" -H "Authorization: Bearer $token" \
      -H 'Content-Type: application/json' -d '{"message":"\uc774\ubc88 \ud3b8\uc131 \uad1c\ucc2e\uc544?"}')
  used=$("$QA/stack.sh" sql "SELECT COALESCE(SUM(questions),0) FROM ai_install_usage")
  [[ $q == *AI_UNAVAILABLE*503 && $used == 0 ]] && ok "question 503 AI_UNAVAILABLE, questions used $used" || no "question: $q, questions used $used"
else no "no session token to ask with"; fi

# 3. Hour window: keep five per minute until the server says AI_SESSION_LIMIT; then exactly 20 were issued this hour.
limit_hit="" start_hour=$(date +%H)
for round in 1 2 3 4 5 6; do
  sleep 62
  [[ $(date +%H) != "$start_hour" ]] && { no "the hour changed during the test, run again"; break; }
  for i in 1 2 3 4 5; do
    r=$(session)
    if [[ $r == 429*AI_SESSION_LIMIT* ]]; then limit_hit=$r; break 2; fi
  done
done
n=$(issued)
[[ -n $limit_hit && $n == 20 ]] && ok "server limit: AI_SESSION_LIMIT after exactly 20 this hour" || no "hour window: issued=$n last=${limit_hit:-none}"
exit $fails
