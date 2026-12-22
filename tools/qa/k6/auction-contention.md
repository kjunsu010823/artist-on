# Rolling-auction contention QA

This workload is dedicated to the 20-second rolling auction introduced on the
five-agency demo branch. It must run against a fresh local dev-fixture server and
the isolated MySQL container named `artiston-auction-load-db`, schema
`auction_load`, API port 18087. It does not point at the phone or remote server.

## Reproduce

1. Build the exact server source under test with `src/server/gradlew.bat bootJar`.
2. Start MySQL 8.4 on localhost:13317, using a locally chosen password with
   database `auction_load` and the application's database user. Set
   `AUCTION_LOAD_MYSQL_PASSWORD` in the shell for the QA driver to query the
   dedicated container as root.
3. Start the JAR with `MUSIC_TYCOON_DB_URL` pointing to that database,
   `MUSIC_TYCOON_DB_USER` and `MUSIC_TYCOON_DB_PASSWORD` for its application
   user, `MUSIC_TYCOON_DEV_FIXTURES=true`, and `PORT=18087`.
4. Install k6 and Python requests if not already installed.
5. Run `python tools/qa/k6/auction-contention.py --out D:/qa/auction-contention`.
   The driver rejects a nonempty agency table. It creates 100 QA guests,
   reschedules only a scheduled test round, reserves budget via the API and
   invokes k6 with a temporary token file that is removed after each burst.

## Scope

Each VU first reads the board and then sends its bid at a shared wall-clock
time. Scenarios use 10, 50, 100 users (12 bursts, every 5 seconds), the next lot
with 99 users, and 100 users starting 900 ms before the auction cutoff.
Checks compare successful bids, expected 409 conflicts, unexpected statuses,
budget return, wallet/ledger conservation, TOP rows, winner uniqueness and
award mail rows. The second lot is also tested against the first winner.

Results include duration percentiles, dispatch offset, a k6 all-HTTP rate
(including board queries and planned waits), and MySQL cumulative row-lock
deltas. The run is a local contention test. It does not establish maximum
production throughput or cross-node behavior. Multiple simultaneously open
rounds are excluded from the game's rolling-round rule.
