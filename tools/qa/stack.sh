#!/usr/bin/env bash
# QA staging stack helper (qa-test-plan 6, TW-01 · TW-06). Git Bash or Linux, from anywhere.
#   stack.sh up <sha>         db + toxiproxy + webhook, then a blue/green deploy of musictycoon-api:<sha>
#   stack.sh deploy <sha>     another blue/green deploy (DEP-01/02)
#   stack.sh sql "<query>"    run SQL as the app user (tab-separated output)
#   stack.sh invariants       ledger invariants; exit 1 when any check has violations
#   stack.sh config-qa        test timings (TW-06): short production and training
#   stack.sh auction-open <s> move the next scheduled auction round so it is open now and closes in <s> seconds
#   stack.sh config-restore   put the timings back to the migration defaults
#   stack.sh level-account <n> new guest agency at level n with 10,000 currency; prints its guest key (UF-05)
#   stack.sh ff-gigs <seconds>  for that long, move running gigs' end to now every 3 s (gig lengths are fixed, 10+ min)
#   stack.sh dc <args>        docker compose with the stage + QA files
#   stack.sh down             stop and delete the stack and its volumes
set -Eeuo pipefail
QA=$(cd "$(dirname "$0")" && pwd)
DEPLOY=$(cd "$QA/../../deploy" && pwd)

FILES=(-f compose.prod.yaml -f compose.stage.yaml -f ../tools/qa/compose.qa.yaml)
dc() { (cd "$DEPLOY" && touch state/images.env && MSYS_NO_PATHCONV=1 docker compose "${FILES[@]}" --env-file .env --env-file state/images.env "$@"); }

sql() {
  dc exec -T -e MYSQL_PWD=stage-db-password db mysql -u music_tycoon -N -B music_tycoon -e "$1"
}

# Defaults from the migrations (V*__*.sql). config-restore writes these back.
DEFAULTS=(production.minutes=3,4,5,6 production.tutorial.seconds=10 training.seconds=300
          auction.hours=0,9,14,19 auction.duration.seconds=600 auction.extend.seconds=30)

set_config() { # key=value ...
  local s="" kv
  for kv in "$@"; do s+="INSERT INTO game_config (\`key\`,\`value\`) VALUES ('${kv%%=*}','${kv#*=}') ON DUPLICATE KEY UPDATE \`value\`=VALUES(\`value\`);"; done
  sql "$s"
}

case ${1:-} in
  up)
    SHA=${2:?usage: stack.sh up <sha>}
    [[ -f $DEPLOY/.env ]] || cp "$DEPLOY/stage.env.example" "$DEPLOY/.env"
    dc up -d --wait db
    dc up -d toxiproxy webhook
    (cd "$DEPLOY" && STAGE=1 EXTRA_COMPOSE=../tools/qa/compose.qa.yaml bin/deploy.sh "$SHA")
    ;;
  deploy)
    (cd "$DEPLOY" && STAGE=1 EXTRA_COMPOSE=../tools/qa/compose.qa.yaml bin/deploy.sh "${2:?sha}")
    ;;
  sql) sql "${2:?query}" ;;
  invariants)
    out=$(dc exec -T -e MYSQL_PWD=stage-db-password db mysql -u music_tycoon -N -B music_tycoon < "$QA/../stage-test/invariants.sql")
    echo "$out"
    awk '$2 > 0 { bad = 1 } END { exit bad }' <<< "$out"
    ;;
  config-qa)
    # Production 1 minute per part count, training 30 s. The auction length stays: the schema fixes a round at
    # 600 s + 30 s per extension (ck_auction_round_duration) and the console locks both keys, so use auction-open.
    set_config production.minutes=1,1,1,1 training.seconds=30
    sql "SELECT \`key\`, \`value\` FROM game_config WHERE \`key\` IN ('production.minutes','training.seconds')"
    ;;
  auction-open)
    # Keeps closes_at - opens_at = 600 + 30 * extend_count, so the constraint holds; the worker opens it within 3 s.
    left=${2:?seconds until it closes}
    sql "UPDATE auction_round SET opens_at = TIMESTAMPADD(SECOND, $left - 600 - 30 * extend_count, NOW()),
           closes_at = TIMESTAMPADD(SECOND, $left, NOW()), notice_sent_at = NULL
         WHERE status = 'SCHEDULED' ORDER BY opens_at LIMIT 1"
    sleep 5
    sql "SELECT id, opens_at, closes_at, status, extend_count FROM auction_round ORDER BY id DESC LIMIT 3"
    ;;
  level-account)
    lvl=${2:?level}; E=http://127.0.0.1:28088
    j=$(curl -s -X POST $E/api/v1/auth/guest)
    key=$(sed -n 's/.*"guestKey":"\([^"]*\)".*/\1/p' <<< "$j"); tok=$(sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p' <<< "$j")
    uid=$(sed -n 's/.*"userId":\([0-9]*\).*/\1/p' <<< "$j")
    curl -s -o /dev/null -X POST $E/api/v1/agency -H "Authorization: Bearer $tok" -H 'Content-Type: application/json' \
      -d "{\"name\":\"L$RANDOM$RANDOM\"}"
    exp=$(sql "SELECT SUBSTRING_INDEX(SUBSTRING_INDEX(\`value\`, ',', $lvl), ',', -1) FROM game_config WHERE \`key\` = 'agency.level.exp'")
    sql "UPDATE agency SET level = $lvl, exp = $exp WHERE user_id = $uid"
    adm=$(curl -s -X POST $E/admin/api/auth/login -H 'Content-Type: application/json' -d '{"loginId":"admin","password":"stage-admin-1234"}' \
      | sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p')
    curl -s -o /dev/null -X POST "$E/admin/api/users/$uid/grant" -H "Authorization: Bearer $adm" -H 'Content-Type: application/json' \
      -d '{"amount":10000,"reason":"QA level account"}'
    sleep 1 # the grant is a mail: claim it
    curl -s -o /dev/null -X POST $E/api/v1/mail/claim-all -H "Authorization: Bearer $tok"
    echo "$key"
    ;;
  ff-gigs)
    end=$((SECONDS + ${2:?seconds}))
    while (( SECONDS < end )); do
      sql "UPDATE gig_assignment SET started_at = TIMESTAMPADD(SECOND, -TIMESTAMPDIFF(SECOND, NOW(), ends_at), started_at), ends_at = NOW()
           WHERE status = 'IN_PROGRESS' AND ends_at > NOW()" > /dev/null 2>&1 || true
      sleep 3
    done
    ;;
  config-restore) set_config "${DEFAULTS[@]}" ;;
  dc) shift; dc "$@" ;;
  down) dc --profile blue --profile green --profile worker --profile tools down -v --remove-orphans
        printf 'COLOR=none\n' > "$DEPLOY/state/images.env"; rm -f "$DEPLOY/state/current" "$DEPLOY/state/previous" "$DEPLOY/state/upstream.caddy" ;;
  *) sed -n '2,11p' "$0"; exit 2 ;;
esac
