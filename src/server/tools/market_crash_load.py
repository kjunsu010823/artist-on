"""Disposable production-profile API/worker crash and load test. Python 3 + requests + Docker."""
import argparse
import concurrent.futures
import hashlib
import json
import os
import pathlib
import socket
import statistics
import subprocess
import time
import uuid
import requests

PASSWORD = "market_fixture_only_123"
FIXED = "2026-12-21T00:00:00Z"
WEEK = "2026-12-14"
DAY = "2026-12-20"
RELEASED = "2026-12-19 15:00:00"
N = 100000
DIGITS = """
WITH digits AS (SELECT 0 n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3
 UNION ALL SELECT 4 UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9),
numbers AS (SELECT a.n+10*b.n+100*c.n+1000*d.n+10000*e.n n FROM digits a CROSS JOIN digits b
 CROSS JOIN digits c CROSS JOIN digits d CROSS JOIN digits e)
"""
FLAGS = subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0


def command(*args, data=None, timeout=90):
    result = subprocess.run(args, input=data, text=True, encoding="utf-8", capture_output=True,
                            timeout=timeout, creationflags=FLAGS)
    if result.returncode:
        raise subprocess.CalledProcessError(result.returncode, args, output=result.stdout, stderr=result.stderr)
    return result.stdout.strip()


def port():
    with socket.socket() as s:
        s.bind(("127.0.0.1", 0))
        return s.getsockname()[1]


def wait_for(check, timeout=60, label="condition"):
    end = time.monotonic() + timeout
    while time.monotonic() < end:
        try:
            value = check()
            if value:
                return value
        except (requests.RequestException, subprocess.CalledProcessError):
            pass
        time.sleep(.25)
    raise RuntimeError(f"Timed out: {label}")


def seed(query):
    query("INSERT INTO user_account(id,provider,provider_uid) "+DIGITS+
          "SELECT 10000000+n,'GUEST',CONCAT('load-',n) FROM numbers WHERE n<1000")
    query("INSERT INTO agency(id,user_id,name) "+DIGITS+
          "SELECT 10000000+n,10000000+n,CONCAT('Load',n) FROM numbers WHERE n<1000")
    query("INSERT INTO production(id,agency_id,genre_id,target_song_id,status,cost,started_at,ends_at) "+DIGITS+f"""
          SELECT 10000000+n,10000000+MOD(n,1000),g.id,s.id,'RELEASED',0,'{RELEASED}','{RELEASED}'
          FROM numbers JOIN genre g ON g.code=IF(MOD(FLOOR(n/1000),2)=0,'BALLAD','RNB')
          JOIN song s ON s.genre_id=g.id AND s.unlock_order=1""")
    query(f"""INSERT INTO `release`(id,production_id,agency_id,genre_id,cover_key,filled_sessions,score,revenue,unlock_passed,released_at)
          SELECT p.id,p.id,p.agency_id,p.genre_id,'load',4,
          IF(p.id<10000050,100,60),IF(p.id<10000050,200000-(p.id-10000000)*1000,MOD(p.id*17,100000)+100),
          FALSE,'{RELEASED}' FROM production p WHERE p.id>=10000000 AND p.id<10100000""")
    assert query("SELECT COUNT(*) FROM `release`") == str(N)


def http_load(base, token, total=1200, concurrency=24):
    endpoints = ["/api/v1/market/trends", "/api/v1/market/charts", "/api/v1/market/charts?genreId=1"]
    def lane(index):
        timings, errors = [], []
        with requests.Session() as session:
            session.headers["Authorization"] = "Bearer "+token
            for i in range(index, total, concurrency):
                started = time.perf_counter()
                try:
                    reply = session.get(base+endpoints[i%len(endpoints)], timeout=10)
                    if reply.status_code != 200:
                        errors.append(reply.status_code)
                except requests.RequestException as exc:
                    errors.append(type(exc).__name__)
                timings.append((time.perf_counter()-started)*1000)
        return timings, errors
    started = time.perf_counter()
    with concurrent.futures.ThreadPoolExecutor(max_workers=concurrency) as pool:
        results = list(pool.map(lane, range(concurrency)))
    elapsed = time.perf_counter()-started
    times = sorted(t for ts,_ in results for t in ts)
    errors = [e for _,es in results for e in es]
    return dict(requests=total, concurrency=concurrency, errors=errors,
                seconds=round(elapsed,3), throughput=round(total/elapsed,2),
                p50_ms=round(statistics.median(times),2),
                p95_ms=round(times[int(len(times)*.95)-1],2),
                p99_ms=round(times[int(len(times)*.99)-1],2))


def run(jar, label, directory):
    container = "artist-market-crash-"+uuid.uuid4().hex[:10]
    children = []
    created = False
    def query(sql):
        return command("docker","exec","-i","-e","MYSQL_PWD="+PASSWORD,container,
                       "mysql","-uroot","--batch","--skip-column-names","market_fixture",
                       data=sql,timeout=90)
    def stop(process):
        if process.poll() is None:
            process.kill()
            process.wait(timeout=15)
    def launch(role, db_port, web_port, name):
        env = os.environ.copy()
        env.update(MUSIC_TYCOON_DB_URL=f"jdbc:mysql://127.0.0.1:{db_port}/market_fixture?connectionTimeZone=UTC&forceConnectionTimeZoneToSession=true",
                   MUSIC_TYCOON_DB_USER="market", MUSIC_TYCOON_DB_PASSWORD=PASSWORD,
                   MUSIC_TYCOON_JWT_SECRET="fixture-not-production-jwt-secret-long-enough",
                   MUSIC_TYCOON_DB_POOL="10", MUSIC_TYCOON_HTTP_THREADS="24", MUSIC_TYCOON_ROLE=role,
                   MUSIC_TYCOON_AI_URL="", MUSIC_TYCOON_ALERT_WEBHOOK_URL="", MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD="")
        profile = "prod,worker" if role == "worker" else "prod"
        log = (directory/f"{label}-{name}.log").open("wb")
        process = subprocess.Popen(["java","-XX:ActiveProcessorCount=2","-Xmx512m","-jar",str(jar),
                    f"--server.port={web_port}",f"--spring.profiles.active={profile}",
                    f"--musictycoon.clock.fixed={FIXED}",
                    "--musictycoon.jobs.market-daily-ms=1000","--musictycoon.jobs.market-weekly-ms=1000",
                    "--musictycoon.jobs.market-reward-ms=1000","--musictycoon.jobs.market-recovery-ms=1000"],
                    env=env,stdout=log,stderr=subprocess.STDOUT,creationflags=FLAGS)
        log.close()
        children.append(process)
        return process
    def ready(p):
        return requests.get(f"http://127.0.0.1:{p}/actuator/health/readiness",timeout=1).status_code==200
    def sent():
        return int(query(f"SELECT COUNT(*) FROM weekly_chart_reward WHERE week_start='{WEEK}' AND sent_at IS NOT NULL"))
    def mail_count():
        return int(query("SELECT COUNT(*) FROM mail WHERE source_type='WEEKLY_CHART'"))
    def job_summary():
        return query("""SELECT i.JOB_NAME,e.JOB_EXECUTION_ID,e.STATUS,
              TIMESTAMPDIFF(MICROSECOND,e.START_TIME,e.END_TIME)/1000,COALESCE(p.PARAMETER_VALUE,'')
              FROM BATCH_JOB_EXECUTION e JOIN BATCH_JOB_INSTANCE i USING(JOB_INSTANCE_ID)
              LEFT JOIN BATCH_JOB_EXECUTION_PARAMS p ON p.JOB_EXECUTION_ID=e.JOB_EXECUTION_ID AND p.PARAMETER_NAME='kind'
              ORDER BY e.JOB_EXECUTION_ID""")
    try:
        command("docker","run","-d","--rm","--name",container,"--cpus=2","--memory=1g",
                "-p","127.0.0.1::3306","-e","MYSQL_ROOT_PASSWORD="+PASSWORD,"-e","MYSQL_DATABASE=market_fixture",
                "-e","MYSQL_USER=market","-e","MYSQL_PASSWORD="+PASSWORD,
                "mysql:8.4","--max-connections=80","--innodb-buffer-pool-size=128M")
        created = True
        wait_for(lambda: query("SELECT 1")=="1",90,"isolated MySQL")
        db_port=int(command("docker","port",container,"3306/tcp").split(":")[-1])
        api_port, worker_port = port(), port()
        api=launch("api",db_port,api_port,"api")
        wait_for(lambda: ready(api_port),60,"API profile readiness")
        base=f"http://127.0.0.1:{api_port}"
        token=requests.post(base+"/api/v1/auth/guest",timeout=5).json()["accessToken"]
        seed(query)
        # Deterministically stall the next 10-mail transaction after the first was committed.
        query("""DELIMITER $$
                 CREATE TRIGGER test_market_pause BEFORE INSERT ON mail FOR EACH ROW
                 BEGIN IF NEW.source_type='WEEKLY_CHART' AND NEW.agency_id=10000010 THEN
                 DO SLEEP(25); END IF; END$$
                 DELIMITER ;
                 """)
        worker=launch("worker",db_port,worker_port,"worker")
        wait_for(lambda: sent()==10,60,"first ten rewards")
        assert mail_count()==10
        pre=query(f"SELECT COUNT(*) FROM weekly_chart_reward WHERE week_start='{WEEK}'")
        assert pre=="50"
        chart_rows=query("SELECT genre_id,`rank`,release_id,popularity FROM chart_entry ORDER BY genre_id,`rank`")
        trend_rows=query("SELECT genre_id,release_count,revenue,share_bps,previous_share_bps FROM trend_daily ORDER BY genre_id")
        assert len(chart_rows.splitlines())==150
        assert sum(int(row.split("\t")[1]) for row in trend_rows.splitlines())==N
        result_hash=hashlib.sha256((chart_rows+"\n"+trend_rows).encode("utf-8")).hexdigest()
        before=job_summary()
        assert "weeklyRewardJob" in before and "STARTED" in before
        started=time.monotonic()
        stop(worker)
        print(f"{label}: killed worker PID {worker.pid} after 10/50",flush=True)
        query("DROP TRIGGER test_market_pause")
        assert sent()==10 and mail_count()==10
        recovery_port=port()
        restart_at=time.monotonic()
        replacement=launch("worker",db_port,recovery_port,"restarted")
        wait_for(lambda: ready(recovery_port),60,"restarted worker readiness")
        ready_at=time.monotonic()
        with concurrent.futures.ThreadPoolExecutor(max_workers=1) as pool:
            def load_levels():
                return http_load(base,token), http_load(base,token,total=6000,concurrency=48)
            traffic = pool.submit(load_levels)
            deadline=ready_at+12
            recovery_seen=None
            while time.monotonic()<deadline:
                if sent()==50:
                    recovery_seen=round(time.monotonic()-restart_at,3)
                    break
                time.sleep(.4)
            load,heavy_load=traffic.result()
        after_count=sent()
        after=job_summary()
        assert load["errors"]==[] and heavy_load["errors"]==[],(load,heavy_load)
        if label=="before":
            assert after_count==10 and mail_count()==10,after
        else:
            assert after_count==50 and mail_count()==50,after
            assert "Recovered interrupted market" in (directory/f"{label}-restarted.log").read_text(encoding="utf-8",errors="replace")
            assert query(f"SELECT COUNT(*) FROM weekly_reward_period WHERE week_start='{WEEK}' AND completed_at IS NOT NULL")=="1"
        data=dict(label=label, rows=N, result_sha256=result_hash, sent_before_kill=10, sent_after_restart=after_count,
                  mailbox_count=mail_count(), kill_to_restart_seconds=round(restart_at-started,3),
                  startup_seconds=round(ready_at-restart_at,3), observed_seconds=round(time.monotonic()-ready_at,3),
                  recovery_observed_after_restart_seconds=recovery_seen,
                  initial_job_summary=before, final_job_summary=after, http=load, heavy_http=heavy_load,
                  step_summary=query("""SELECT E.JOB_EXECUTION_ID,S.STEP_NAME,S.STATUS,S.COMMIT_COUNT,S.WRITE_COUNT
                  FROM BATCH_STEP_EXECUTION S JOIN BATCH_JOB_EXECUTION E USING(JOB_EXECUTION_ID)
                  JOIN BATCH_JOB_INSTANCE I USING(JOB_INSTANCE_ID) WHERE I.JOB_NAME='weeklyRewardJob'
                  ORDER BY E.JOB_EXECUTION_ID,S.STEP_EXECUTION_ID"""))
        (directory/f"{label}.json").write_text(json.dumps(data,indent=2),encoding="utf-8")
        print(json.dumps(data,ensure_ascii=False),flush=True)
    finally:
        for process in reversed(children):
            stop(process)
        if created:
            command("docker","stop","-t","1",container,timeout=30)


if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--jar",required=True,type=pathlib.Path)
    p.add_argument("--label",required=True,choices=["before","after"])
    p.add_argument("--out",required=True,type=pathlib.Path)
    args=p.parse_args()
    args.out.mkdir(parents=True,exist_ok=True)
    run(args.jar.resolve(),args.label,args.out.resolve())
