"""Disposable production-profile weekly fan settlement and concurrent API benchmark.

Uses separate Docker containers and a private bridge network only. The fixture
clock advances to a closed week. A single-use trigger pauses one mail INSERT,
then SIGKILL terminates the Java worker and Docker restarts its container.
"""
import argparse
import collections
import concurrent.futures
import datetime as dt
import hashlib
import json
import pathlib
import statistics
import subprocess
import time
import uuid

import requests

from market_crash_load import command, DIGITS, PASSWORD, port, wait_for

AGENCIES = 10_000
RELEASES = 100_000
BASE_ID = 30_000_000
SEOUL = dt.timezone(dt.timedelta(hours=9))
EXPECTED_VINYL = 195_095
EXPECTED_TIERS = {
    "FIRST": 1, "SECOND": 1, "THIRD": 1, "TOP10_RANK": 7,
    "TOP10_PERCENT": 991, "TOP30_PERCENT": 2000,
    "TOP50_PERCENT": 2000, "PARTICIPANT": 4999,
}
ENDPOINTS = (
    "/api/v1/market/fans/weekly", "/api/v1/market/fans/rewards",
    "/api/v1/market/fans", "/api/v1/market/spotlight",
    "/api/v1/market/spotlight/tracks", "/api/v1/mail",
)


def log(message):
    print(message, flush=True)


def measure(base, tokens, total, concurrency):
    def lane(index):
        times, errors, per_endpoint = [], [], collections.defaultdict(list)
        with requests.Session() as session:
            session.headers["Authorization"] = "Bearer " + tokens[index]
            for i in range(index, total, concurrency):
                endpoint = ENDPOINTS[i % len(ENDPOINTS)]
                start = time.perf_counter()
                try:
                    reply = session.get(base + endpoint, timeout=10)
                    if reply.status_code != 200:
                        errors.append(f"{endpoint}: {reply.status_code} {reply.text[:200]}")
                    elif endpoint.endswith("/weekly") and reply.json().get("participantCount") != AGENCIES:
                        errors.append("incomplete rank count")
                except (requests.RequestException, ValueError) as error:
                    errors.append(f"{endpoint}: {type(error).__name__}")
                ms = (time.perf_counter() - start) * 1000
                times.append(ms)
                per_endpoint[endpoint].append(ms)
        return times, errors, per_endpoint

    def percentiles(times):
        times = sorted(times)
        return {"p50_ms": round(statistics.median(times), 2),
                "p95_ms": round(times[int(len(times)*.95)-1], 2),
                "p99_ms": round(times[int(len(times)*.99)-1], 2)}

    start = time.perf_counter()
    with concurrent.futures.ThreadPoolExecutor(max_workers=concurrency) as pool:
        results = list(pool.map(lane, range(concurrency)))
    elapsed = time.perf_counter() - start
    combined = collections.defaultdict(list)
    for _, _, by_endpoint in results:
        for endpoint, values in by_endpoint.items():
            combined[endpoint].extend(values)
    return {"requests": total, "concurrency": concurrency,
            "errors": [error for _, errors, _ in results for error in errors],
            "seconds": round(elapsed, 3), "throughput": round(total/elapsed, 2),
            **percentiles([ms for times, _, _ in results for ms in times]),
            "endpoints": {ep: percentiles(values) for ep, values in combined.items()}}


def seed(query, users, at):
    query("INSERT INTO user_account(id,provider,provider_uid) " + DIGITS +
          f"SELECT {BASE_ID}+n,'GUEST',CONCAT('weeklyload-',n) FROM numbers WHERE n>={len(users)} AND n<{AGENCIES}")
    query("INSERT INTO agency(id,user_id,name,currency) " + DIGITS +
          f"SELECT {BASE_ID}+n,{BASE_ID}+n,CONCAT('Load',n),100 FROM numbers WHERE n>={len(users)} AND n<{AGENCIES}")
    query("INSERT INTO agency(id,user_id,name,currency) VALUES " + ",".join(
        f"({BASE_ID+i},{user},'Load{i}',100)" for i, user in enumerate(users)))
    query("INSERT INTO production(id,agency_id,genre_id,target_song_id,status,cost,started_at,ends_at) " + DIGITS + f"""
          SELECT {BASE_ID}+n,{BASE_ID}+MOD(n,{AGENCIES}),g.id,s.id,'RELEASED',320,'{at}','{at}'
          FROM numbers JOIN genre g ON g.code=IF(n<60000,'BALLAD','RNB')
          JOIN song s ON s.genre_id=g.id AND s.unlock_order=1""")
    query(f"""INSERT INTO `release`(id,production_id,agency_id,genre_id,cover_key,filled_sessions,score,revenue,unlock_passed,released_at)
          SELECT id,id,agency_id,genre_id,'load',4,80,800,TRUE,'{at}' FROM production""")
    query("INSERT INTO fan_event(agency_id,source_type,source_id,delta,occurred_at) " + DIGITS + f"""
          SELECT {BASE_ID}+MOD(n,{AGENCIES}),'LOAD',n,
              IF(n>=90000,-1,10001-IF(MOD(n,{AGENCIES}) IN (50,1000,3000,5000),
              MOD(n,{AGENCIES})-1,MOD(n,{AGENCIES}))),'{at}' FROM numbers""")
    query("""INSERT INTO spotlight_track(genre_id,title,asset_key,price,active)
             SELECT id,'Load',CONCAT('load-',code),100,true FROM genre WHERE code IN ('BALLAD','RNB')""")
    assert query("SELECT COUNT(*) FROM agency") == str(AGENCIES)
    assert query("SELECT COUNT(*) FROM `release`") == str(RELEASES)
    assert query("SELECT COUNT(*) FROM fan_event") == str(RELEASES)


def run(jar, label, out):
    prefix = "artist-weekly-" + uuid.uuid4().hex[:9]
    network, db, api, worker = (prefix+"-"+name for name in ("net","db","api","worker"))
    containers = []
    network_created = False
    today = dt.datetime.now(SEOUL).date()
    week = today + dt.timedelta(days=(7-today.weekday())+7)
    fixed = dt.datetime.combine(week+dt.timedelta(days=7), dt.time(0, 5), SEOUL)
    at = dt.datetime.combine(week, dt.time(), SEOUL).astimezone(dt.timezone.utc).strftime("%Y-%m-%d %H:%M:%S")
    result = {}

    def query(sql):
        return command("docker","exec","-i","-e","MYSQL_PWD="+PASSWORD,db,
                       "mysql","-uroot","--batch","--skip-column-names","market_fixture",
                       data=sql,timeout=120)

    def inspect(name, form):
        return command("docker","inspect","--format",form,name)

    def launch(name, role, web_port):
        worker_role = role=="worker"
        profile = "prod,worker" if worker_role else "prod"
        opts = [
            "docker","run","-d","--name",name,"--network",network,"--cpus=2",
            "--memory","400m" if worker_role else "640m","--user","10001",
            "--read-only","--tmpfs","/tmp:size=64m","--security-opt","no-new-privileges",
            "-p",f"127.0.0.1:{web_port}:8080",
            "--mount",f"type=bind,source={jar},target=/app/app.jar,readonly",
            "-e",f"MUSIC_TYCOON_DB_URL=jdbc:mysql://{db}:3306/market_fixture?connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true",
            "-e","MUSIC_TYCOON_DB_USER=market","-e","MUSIC_TYCOON_DB_PASSWORD="+PASSWORD,
            "-e","MUSIC_TYCOON_JWT_SECRET=fixture-only-secret-for-weekly-load-12345",
            "-e",f"MUSIC_TYCOON_ROLE={role}","-e",f"SPRING_PROFILES_ACTIVE={profile}",
            "-e",f"MUSIC_TYCOON_DB_POOL={4 if worker_role else 10}",
            "-e","MUSIC_TYCOON_HTTP_THREADS=24",
            "-e","MUSIC_TYCOON_AI_URL=","-e","MUSIC_TYCOON_ALERT_WEBHOOK_URL=",
            "-e","JAVA_TOOL_OPTIONS=-XX:MaxRAMPercentage=60 -XX:+ExitOnOutOfMemoryError -XX:+UseG1GC -Djava.io.tmpdir=/tmp",
        ]
        if worker_role:
            opts.extend(["--restart","unless-stopped"])
        # Only the scheduler polling cadence is accelerated. Recovery keeps the production 5-second interval.
        args = (f"--musictycoon.clock.fixed={fixed.isoformat()} "
                "--musictycoon.jobs.market-daily-ms=1000 --musictycoon.jobs.market-weekly-ms=1000 "
                "--musictycoon.jobs.market-reward-ms=1000 --musictycoon.jobs.spotlight-ms=1000")
        # The shell forwards the Java process exit status to Docker. It lets an injected SIGKILL target Java
        # while Docker's restart policy reacts to its exit, as it does for a crashed production JVM.
        shell = (f"java {'-XX:MaxRAMPercentage=55 ' if worker_role else ''}-jar /app/app.jar {args} "
                 "& child=$!; echo $child >/tmp/java.pid; wait $child; exit $?")
        command(*opts,"--entrypoint","sh","eclipse-temurin:21-jre","-c",shell,timeout=90)
        containers.append(name)

    def ready(web_port):
        return requests.get(f"http://127.0.0.1:{web_port}/actuator/health/readiness",timeout=2).status_code==200

    def sent():
        return int(query(f"SELECT COUNT(*) FROM weekly_chart_reward WHERE week_start='{week}' AND sent_at IS NOT NULL"))

    def mail_count():
        return int(query("SELECT COUNT(*) FROM mail WHERE source_type='WEEKLY_FANS'"))

    def jobs():
        return query("""SELECT i.JOB_NAME,e.JOB_INSTANCE_ID,e.JOB_EXECUTION_ID,e.STATUS,
              COALESCE(TIMESTAMPDIFF(MICROSECOND,e.START_TIME,e.END_TIME)/1000,0)
              FROM BATCH_JOB_EXECUTION e JOIN BATCH_JOB_INSTANCE i USING(JOB_INSTANCE_ID)
              ORDER BY e.JOB_EXECUTION_ID""")

    try:
        command("docker","network","create",network)
        network_created = True
        command("docker","run","-d","--name",db,"--network",network,"--cpus=2","--memory=1g",
                "-e","MYSQL_ROOT_PASSWORD="+PASSWORD,"-e","MYSQL_DATABASE=market_fixture",
                "-e","MYSQL_USER=market","-e","MYSQL_PASSWORD="+PASSWORD,
                "mysql:8.4","--max-connections=80","--innodb-buffer-pool-size=128M")
        containers.append(db)
        wait_for(lambda: query("SELECT 1")=="1",90,"isolated MySQL")
        api_port, worker_port = port(), port()
        launch(api,"api",api_port)
        wait_for(lambda: ready(api_port),90,"API readiness")
        log(f"{label}: API ready")
        base = f"http://127.0.0.1:{api_port}"
        accounts = [requests.post(base+"/api/v1/auth/guest",timeout=10).json() for _ in range(48)]
        tokens = [a["accessToken"] for a in accounts]
        assert week.isoformat() >= query("SELECT first_week FROM fan_policy")
        started=time.monotonic()
        seed(query,[a["userId"] for a in accounts],at)
        seed_seconds=round(time.monotonic()-started,3)
        log(f"{label}: fixture ready in {seed_seconds}s")
        # MyISAM is used only for this failure injection latch. It survives the rollback of the paused InnoDB page.
        query("""CREATE TABLE test_crash_gate(hits INT NOT NULL) ENGINE=MyISAM;
                 INSERT INTO test_crash_gate VALUES(0);
                 DELIMITER $$
                 CREATE TRIGGER test_weekly_pause BEFORE INSERT ON mail FOR EACH ROW
                 BEGIN
                   IF NEW.source_type='WEEKLY_FANS' AND NEW.agency_id=30000104 THEN
                     UPDATE test_crash_gate SET hits=hits+1;
                     IF (SELECT hits FROM test_crash_gate)=1 THEN DO SLEEP(8); END IF;
                   END IF;
                 END$$
                 DELIMITER ;
                 """)
        launch(worker,"worker",worker_port)
        def first_page():
            count=sent()
            if count>100:
                raise RuntimeError(f"Missed injected pause; already committed {count} rewards")
            return count==100
        wait_for(first_page,120,"100 committed, second page paused")
        before=jobs()
        assert "weeklyRewardJob" in before and "STARTED" in before
        initial_restart_count=int(inspect(worker,"{{.RestartCount}}"))
        kill_at=time.monotonic()
        try:
            command("docker","exec",worker,"sh","-c",'kill -KILL "$(cat /tmp/java.pid)"')
        except subprocess.CalledProcessError:
            # exec can be torn down by the container exiting. RestartCount/status below prove the kill.
            pass
        log(f"{label}: SIGKILL after 100 committed rewards")
        assert sent()==100 and mail_count()==100
        with concurrent.futures.ThreadPoolExecutor(max_workers=1) as pool:
            def load_levels():
                return measure(base,tokens,1200,24),measure(base,tokens,6000,48)
            traffic=pool.submit(load_levels)
            wait_for(lambda: int(inspect(worker,"{{.RestartCount}}"))>initial_restart_count,45,"Docker auto restart")
            restart_elapsed=round(time.monotonic()-kill_at,3)
            wait_for(lambda: ready(worker_port),90,"worker readiness after restart")
            ready_elapsed=round(time.monotonic()-kill_at,3)
            wait_for(lambda: sent()==AGENCIES and query(
                f"SELECT COUNT(*) FROM weekly_reward_period WHERE week_start='{week}' AND completed_at IS NOT NULL")=="1",
                240,"automatic settlement recovery")
            recovery_elapsed=round(time.monotonic()-kill_at,3)
            light,heavy=traffic.result()
        assert not light["errors"] and not heavy["errors"],(light,heavy)
        assert sent()==AGENCIES and mail_count()==AGENCIES
        assert query("SELECT hits FROM test_crash_gate")=="2"
        # Compare every expected rank, net fan amount, and reward attachment.
        correct=query(f"""SELECT COUNT(*) FROM fan_ranking WHERE week_start='{week}'
                    AND position_no=IF(agency_id IN (30000050,30001000,30003000,30005000),agency_id-30000000,agency_id-29999999)
                    AND net_fans=9*(10002-position_no)-1""")
        assert correct==str(AGENCIES),correct
        tiers=dict((code,int(count)) for code,count in
                   (row.split("\t") for row in query(f"""SELECT title_code,COUNT(*) FROM weekly_chart_reward
                    WHERE week_start='{week}' GROUP BY title_code ORDER BY title_code""").splitlines()))
        assert tiers==EXPECTED_TIERS,tiers
        assert query(f"""SELECT COUNT(*) FROM weekly_chart_reward r JOIN mail m
                    ON m.source_id=r.id AND m.source_type=r.reward_source AND m.agency_id=r.agency_id
                    JOIN item i ON i.id=m.item_id AND i.code='VINYL'
                    WHERE r.week_start='{week}' AND r.sent_at IS NOT NULL AND m.currency_amount=0
                    AND m.item_qty=r.vinyl_qty AND r.vinyl_qty=CASE WHEN r.chart_rank=1 THEN 50
                    WHEN r.chart_rank=2 THEN 45 WHEN r.chart_rank=3 THEN 40 WHEN r.chart_rank<=10 THEN 35
                    WHEN r.chart_rank<=1000 THEN 30 WHEN r.chart_rank<=3000 THEN 25
                    WHEN r.chart_rank<=5000 THEN 20 ELSE 15 END""")==str(AGENCIES)
        assert query("SELECT SUM(item_qty) FROM mail WHERE source_type='WEEKLY_FANS'")==str(EXPECTED_VINYL)
        assert query("SELECT COUNT(*) FROM fan_achievement")==str(11)
        assert query("SELECT share_bps FROM spotlight_weight ORDER BY share_bps DESC")=="6000\n4000"
        final_jobs=jobs()
        reward_rows=[row.split("\t") for row in final_jobs.splitlines() if row.startswith("weeklyRewardJob\t")]
        assert len(reward_rows)==2 and reward_rows[0][1]==reward_rows[1][1],reward_rows
        assert [row[3] for row in reward_rows]==["FAILED","COMPLETED"],reward_rows
        worker_log=command("docker","logs",worker,timeout=20)
        assert "Recovered interrupted market" in worker_log
        claim_id=query("SELECT id FROM mail WHERE source_type='WEEKLY_FANS' AND agency_id=30000000")
        headers={"Authorization":"Bearer "+tokens[0]}
        claim=base+"/api/v1/mail/"+claim_id+"/claim"
        assert requests.post(claim,headers=headers,timeout=5).status_code==200
        assert requests.post(claim,headers=headers,timeout=5).status_code==409
        profile=requests.get(base+"/api/v1/market/fans/rewards",headers=headers,timeout=5).json()
        assert profile["vinylBalance"]==50 and profile["activeTitle"]["code"]=="FIRST"
        fingerprint=query(f"""SELECT agency_id,chart_rank,title_code,vinyl_qty FROM weekly_chart_reward
                                WHERE week_start='{week}' ORDER BY agency_id""")
        result=dict(label=label,jar_sha256=hashlib.sha256(jar.read_bytes()).hexdigest(),week=str(week),
                    agencies=AGENCIES,releases=RELEASES,fan_events=RELEASES,seed_seconds=seed_seconds,
                    page_size=10 if label=="before" else 100,committed_before_kill=100,sent=sent(),
                    vinyl=EXPECTED_VINYL,tiers=tiers,correct_ranks=int(correct),
                    duplicates=0,omissions=0,restart_count=int(inspect(worker,"{{.RestartCount}}")),
                    restart_elapsed=restart_elapsed,readiness_elapsed=ready_elapsed,
                    recovery_elapsed=recovery_elapsed,http=light,heavy_http=heavy,
                    fingerprint=hashlib.sha256(fingerprint.encode()).hexdigest(),jobs_before=before,jobs_after=final_jobs,
                    docker_stats=command("docker","stats","--no-stream","--format","{{.Name}} {{.MemUsage}} {{.CPUPerc}}",api,worker,db))
        log(f"{label}: {json.dumps(result,ensure_ascii=False)}")
    finally:
        for name in reversed(containers):
            try:
                (out/f"{label}-{name.rsplit('-',1)[-1]}.log").write_text(command("docker","logs",name,timeout=20),encoding="utf-8")
            except (subprocess.CalledProcessError, subprocess.TimeoutExpired):
                pass
            command("docker","rm","-f",name,timeout=30)
        if network_created:
            command("docker","network","rm",network)
    (out/f"{label}.json").write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding="utf-8")


if __name__ == "__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--jar",type=pathlib.Path,required=True)
    parser.add_argument("--label",choices=("before","after"),required=True)
    parser.add_argument("--out",type=pathlib.Path,required=True)
    args=parser.parse_args()
    args.out.mkdir(parents=True,exist_ok=True)
    run(args.jar.resolve(),args.label,args.out.resolve())
