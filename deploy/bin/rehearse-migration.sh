#!/usr/bin/env bash
# Migration rehearsal (ADR-024, T-L9, deploy-cicd 6.2 I7): copy of real data -> new Flyway -> ANALYZE -> invariants.
#   rehearse-migration.sh <sha> --dump FILE[.gz]       restore a mysqldump into a throwaway MySQL
#   rehearse-migration.sh <sha> --from-stage           dump the local staging DB (musictycoon-stage) first
#   rehearse-migration.sh <sha> --rds-snapshot ID      production: snapshot -> temporary RDS (costs ~$0.03; after H1)
# Options: --out FILE (result JSON, default state/rehearsal-<sha>.json)
# Result JSON: {sha, source, restore_s, flyway_s, flyway_applied, analyze_s, duration_s, violations, checks, rows,
#               needs_window}. needs_window = Flyway took longer than 5 minutes: deploy.sh must turn the maintenance
# switch on and use a split window (T-L9-3).
# Exit 0 when the migration ran and every invariant holds, 1 otherwise. It only creates and removes its own
# containers (mtrehearse-*) and, in RDS mode, the instance it restored (mtrehearse-<sha>).
set -Eeuo pipefail
SHA=${1:?usage: rehearse-migration.sh <sha> (--dump FILE | --from-stage | --rds-snapshot ID) [--out FILE]}; shift
DIR=$(cd "$(dirname "$0")/.." && pwd); cd "$DIR"
ROOT=$(cd .. && pwd)
SOURCE="" DUMP="" SNAPSHOT="" OUT=""
while (( $# )); do
  case $1 in
    --dump) SOURCE=dump; DUMP=$2; shift 2 ;;
    --from-stage) SOURCE=stage; shift ;;
    --rds-snapshot) SOURCE=rds; SNAPSHOT=$2; shift 2 ;;
    --out) OUT=$2; shift 2 ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
done
[[ -n $SOURCE ]] || { echo "give --dump, --from-stage or --rds-snapshot" >&2; exit 2; }
mkdir -p state; OUT=${OUT:-state/rehearsal-$SHA.json}
INVARIANTS=$ROOT/tools/stage-test/invariants.sql
NET=mtrehearse-net DB=mtrehearse-db APP=mtrehearse-app
WINDOW_LIMIT_S=${WINDOW_LIMIT_S:-300}

log() { printf '%s %s\n' "$(date -u +%FT%TZ)" "$*" >&2; }
d() { MSYS_NO_PATHCONV=1 docker "$@"; } # Git Bash: keep container paths
load_env() { local k v; while IFS='=' read -r k v; do [[ $k =~ ^[A-Z_][A-Z0-9_]*$ ]] && export "$k=$v"; done < "$1"; }
[[ -f .env ]] || { echo "deploy/.env missing (run deploy.sh once, or copy stage.env.example)" >&2; exit 2; }
load_env .env
: "${API_IMAGE:?}" "${MUSIC_TYCOON_DB_NAME:?}" "${MUSIC_TYCOON_DB_USER:?}" "${MUSIC_TYCOON_DB_PASSWORD:?}"
IMAGE=$API_IMAGE:$SHA
RDS_ID=mtrehearse-$(echo "$SHA" | tr -cd 'a-z0-9-' | cut -c1-40)

cleanup() {
  d rm -f "$APP" "$DB" > /dev/null 2>&1 || true
  d network rm "$NET" > /dev/null 2>&1 || true
  if [[ $SOURCE == rds ]] && aws rds describe-db-instances --db-instance-identifier "$RDS_ID" > /dev/null 2>&1; then
    log "deleting temporary RDS $RDS_ID"
    aws rds delete-db-instance --db-instance-identifier "$RDS_ID" --skip-final-snapshot --delete-automated-backups > /dev/null || true
  fi
  rm -f "${TMP_DUMP:-}"
}
trap cleanup EXIT

d image inspect "$IMAGE" > /dev/null 2>&1 || { [[ $IMAGE == *.dkr.ecr.* ]] && d pull -q "$IMAGE" > /dev/null; } \
  || { echo "image $IMAGE not found" >&2; exit 1; }
d network create "$NET" > /dev/null

T0=$SECONDS
if [[ $SOURCE == rds ]]; then
  # Production path (ADR-024): same subnet group and security group as the real database, never public.
  SUBNETS=$(aws ssm get-parameter --name "${SSM_PREFIX:-/musictycoon/test}/infra/db_subnet_group" --query Parameter.Value --output text)
  SG=$(aws ssm get-parameter --name "${SSM_PREFIX:-/musictycoon/test}/infra/db_security_group" --query Parameter.Value --output text)
  log "restoring $SNAPSHOT to $RDS_ID (db.t4g.micro)"
  aws rds restore-db-instance-from-db-snapshot --db-instance-identifier "$RDS_ID" --db-snapshot-identifier "$SNAPSHOT" \
    --db-instance-class db.t4g.micro --db-subnet-group-name "$SUBNETS" --vpc-security-group-ids "$SG" \
    --no-publicly-accessible --no-multi-az \
    --tags Key=Project,Value=musictycoon Key=Env,Value=test Key=Owner,Value=junsu Key=ManagedBy,Value=rehearsal \
           "Key=Expires,Value=$(date -u -d '+1 day' +%F 2>/dev/null || date -u -v+1d +%F)" > /dev/null
  aws rds wait db-instance-available --db-instance-identifier "$RDS_ID"
  DB_HOST=$(aws rds describe-db-instances --db-instance-identifier "$RDS_ID" --query 'DBInstances[0].Endpoint.Address' --output text)
  DB_OPTS=${MUSIC_TYCOON_DB_OPTIONS:-connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true&sslMode=REQUIRED}
  APP_NET=host
  mysql_q() { d run --rm -i --network host -e MYSQL_PWD="$MUSIC_TYCOON_DB_PASSWORD" mysql:8.4 \
    mysql -h "$DB_HOST" -u "$MUSIC_TYCOON_DB_USER" "$@" "$MUSIC_TYCOON_DB_NAME"; }
else
  if [[ $SOURCE == stage ]]; then
    TMP_DUMP=$(mktemp); DUMP=$TMP_DUMP
    log "dumping the staging database"
    d exec musictycoon-stage-db-1 sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction \
      --set-gtid-purged=OFF --no-tablespaces "$MYSQL_DATABASE"' > "$DUMP"
  fi
  [[ -s $DUMP ]] || { echo "dump $DUMP is empty or missing" >&2; exit 1; }
  ROOT_PW=$(od -An -N12 -tx1 /dev/urandom | tr -d ' \n')
  # tmpfs: a throwaway copy, and restores run several times faster than on the Docker disk.
  d run -d --name "$DB" --network "$NET" --tmpfs /var/lib/mysql:rw,size=2g \
    -e MYSQL_ROOT_PASSWORD="$ROOT_PW" -e MYSQL_DATABASE="$MUSIC_TYCOON_DB_NAME" \
    -e MYSQL_USER="$MUSIC_TYCOON_DB_USER" -e MYSQL_PASSWORD="$MUSIC_TYCOON_DB_PASSWORD" mysql:8.4 > /dev/null
  for _ in $(seq 1 90); do
    d exec -e MYSQL_PWD="$ROOT_PW" "$DB" mysql -uroot -e 'SELECT 1' "$MUSIC_TYCOON_DB_NAME" > /dev/null 2>&1 && break; sleep 2
  done
  log "restoring $(du -h "$DUMP" | cut -f1) dump"
  if [[ $DUMP == *.gz ]]; then gzip -dc "$DUMP"; else cat "$DUMP"; fi \
    | d exec -i -e MYSQL_PWD="$ROOT_PW" "$DB" mysql -uroot "$MUSIC_TYCOON_DB_NAME"
  DB_HOST=$DB
  DB_OPTS="connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true&sslMode=DISABLED&allowPublicKeyRetrieval=true"
  APP_NET=$NET
  mysql_q() { d exec -i -e MYSQL_PWD="$ROOT_PW" "$DB" mysql -uroot "$@" "$MUSIC_TYCOON_DB_NAME"; }
fi
RESTORE_S=$((SECONDS - T0))

# Flyway runs inside the real image with the prod profile, so the rehearsal uses the exact settings of a deploy.
log "starting $IMAGE against the copy (Flyway)"
T1=$SECONDS
d run -d --name "$APP" --network "$APP_NET" --env-file .env \
  -e SPRING_PROFILES_ACTIVE=prod -e MUSIC_TYCOON_ROLE=rehearsal \
  -e "MUSIC_TYCOON_DB_URL=jdbc:mysql://$DB_HOST:3306/$MUSIC_TYCOON_DB_NAME?$DB_OPTS" "$IMAGE" > /dev/null
FLYWAY_LINE="" STATUS=running
for _ in $(seq 1 600); do
  logs=$(d logs "$APP" 2>&1 || true)
  FLYWAY_LINE=$(grep -Eo 'Successfully applied [0-9]+ migrations?[^)]*\)|Schema .* is up to date\. No migration necessary\.' <<< "$logs" | tail -1 || true)
  if grep -q 'Started MusicTycoonApplication' <<< "$logs"; then STATUS=ok; break; fi
  if [[ $(d inspect -f '{{.State.Running}}' "$APP" 2>/dev/null) != true ]]; then STATUS=failed; break; fi
  sleep 1
done
FLYWAY_S=$((SECONDS - T1))
APPLIED=$(grep -Eo 'applied [0-9]+' <<< "$FLYWAY_LINE" | grep -Eo '[0-9]+' || echo 0)
# Flyway's own clock when it printed one ("execution time 00:03.323s"), otherwise wall time to start-up.
if [[ $FLYWAY_LINE =~ execution\ time\ ([0-9]+):([0-9]+)\.([0-9]+)s ]]; then
  FLYWAY_S=$(( 10#${BASH_REMATCH[1]} * 60 + 10#${BASH_REMATCH[2]} + 1 ))
fi
if [[ $STATUS != ok ]]; then
  log "the app did not start on the copy ($STATUS)"; d logs --tail 40 "$APP" >&2 || true
fi
d rm -f "$APP" > /dev/null 2>&1 || true

VIOLATIONS=-1 CHECKS="{}" ROWS="{}" ANALYZE_S=0
if [[ $STATUS == ok ]]; then
  T2=$SECONDS
  mysql_q -N -e "SELECT CONCAT('ANALYZE TABLE \`', table_name, '\`;') FROM information_schema.tables
                 WHERE table_schema = DATABASE() AND table_type = 'BASE TABLE'" | mysql_q > /dev/null
  ANALYZE_S=$((SECONDS - T2))
  if CHECK_ROWS=$(mysql_q -N < "$INVARIANTS"); then
    VIOLATIONS=$(awk -F'\t' '{s += $2} END {print s + 0}' <<< "$CHECK_ROWS")
  else
    log "invariants query failed"; CHECK_ROWS=""; VIOLATIONS=-1
  fi
  CHECKS=$(awk -F'\t' 'BEGIN{printf "{"} NR>1{printf ","} {printf "\"%s\":%d", $1, $2} END{printf "}"}' <<< "$CHECK_ROWS")
  COUNT_SQL=$(mysql_q -N -e "SET SESSION group_concat_max_len = 1048576; SELECT GROUP_CONCAT(CONCAT('SELECT ''', table_name, ''', COUNT(*) FROM \`', table_name, '\`')
                              SEPARATOR ' UNION ALL ') FROM information_schema.tables
                              WHERE table_schema = DATABASE() AND table_type = 'BASE TABLE'")
  ROWS=$( (mysql_q -N -e "$COUNT_SQL" || true) | awk -F'\t' 'BEGIN{printf "{"} NR>1{printf ","} {printf "\"%s\":%d", $1, $2} END{printf "}"}')
  [[ -n $CHECK_ROWS ]] || CHECKS="{}"
fi

DURATION_S=$((SECONDS - T0))
NEEDS_WINDOW=$([[ $FLYWAY_S -gt $WINDOW_LIMIT_S ]] && echo true || echo false)
cat > "$OUT" <<EOF
{"sha":"$SHA","source":"$SOURCE","app_started":$([[ $STATUS == ok ]] && echo true || echo false),
 "restore_s":$RESTORE_S,"flyway_s":$FLYWAY_S,"flyway_applied":$APPLIED,"analyze_s":$ANALYZE_S,"duration_s":$DURATION_S,
 "violations":$VIOLATIONS,"checks":$CHECKS,"needs_window":$NEEDS_WINDOW,"rows":$ROWS,
 "at":"$(date -u +%FT%TZ)"}
EOF
log "rehearsal: started=$STATUS applied=$APPLIED flyway=${FLYWAY_S}s violations=$VIOLATIONS needs_window=$NEEDS_WINDOW -> $OUT"
[[ $STATUS == ok && $VIOLATIONS == 0 ]]
