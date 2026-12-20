#!/usr/bin/env bash
# One-time database setup on the app node (deploy-cicd 5.3), safe to run on every boot and deploy:
# create or update the application account (music_tycoon schema only, TLS required) with the master account
# from SSM. The application never sees the master password.
set -euo pipefail
SSM_PREFIX=${SSM_PREFIX:-/musictycoon/test}
p() { aws ssm get-parameter --name "$SSM_PREFIX/$1" --with-decryption --query Parameter.Value --output text; }
HOST=$(p app/MUSIC_TYCOON_DB_HOST) DB=$(p app/MUSIC_TYCOON_DB_NAME) APP_USER=$(p app/MUSIC_TYCOON_DB_USER)
APP_PW=$(p app/MUSIC_TYCOON_DB_PASSWORD) MASTER=$(p db/master_user) MASTER_PW=$(p db/master_password)
[[ $APP_USER =~ ^[a-z_]+$ && $DB =~ ^[a-z_]+$ && $APP_PW =~ ^[A-Za-z0-9]+$ ]] || { echo "unexpected DB names" >&2; exit 1; }
# SQL on stdin, not on the command line: passwords stay out of the process list.
docker run --rm -i -e MYSQL_PWD="$MASTER_PW" mysql:8.4 mysql -h "$HOST" -u "$MASTER" --ssl-mode=REQUIRED <<SQL
CREATE USER IF NOT EXISTS '$APP_USER'@'%' IDENTIFIED BY '$APP_PW' REQUIRE SSL;
ALTER USER '$APP_USER'@'%' IDENTIFIED BY '$APP_PW' REQUIRE SSL;
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, DROP, REFERENCES, CREATE TEMPORARY TABLES, LOCK TABLES,
      CREATE VIEW, SHOW VIEW, TRIGGER ON \`$DB\`.* TO '$APP_USER'@'%';
SQL
echo "bootstrap: application account ready"
