"""Run only on the dedicated local auction_load database and dev-fixture API."""
import argparse
import concurrent.futures
import json
import os
from pathlib import Path
import subprocess
import tempfile
import time
import requests

BASE = "http://127.0.0.1:18087/api/v1"
CONTAINER = "artiston-auction-load-db"
BUDGET = 20_000_000
SCRIPT = Path(__file__).with_name("auction-contention.js")

def sql(query):
    result = subprocess.run(["docker", "exec", CONTAINER, "mysql", "-uroot",
        "-p" + os.environ["AUCTION_LOAD_MYSQL_PASSWORD"], "-N", "-B", "auction_load", "-e", query],
        check=True, capture_output=True, text=True, encoding="utf-8")
    return [line.split("\t") for line in result.stdout.strip().splitlines()]

def api(method, path, player=None, body=None, expected=(200, 201)):
    headers = {"Authorization": "Bearer " + player["token"]} if player else {}
    res = requests.request(method, BASE + path, headers=headers, json=body, timeout=60)
    data = res.json()
    if res.status_code not in expected:
        raise RuntimeError(f"{method} {path}: {res.status_code} {data}")
    return res.status_code, data

def pool(fn, items, workers=16):
    with concurrent.futures.ThreadPoolExecutor(max_workers=workers) as executor:
        return list(executor.map(fn, items))

def create_player(_):
    _, session = api("POST", "/auth/guest")
    player = {"token": session["accessToken"], "owner": f'{session["userId"]:032x}'}
    _, agency = api("POST", "/dev/agency", player)
    player["id"] = agency["agencyId"]
    return player

def board(player):
    return api("GET", "/auctions", player)[1]

def wait_for(query, predicate, limit=65):
    end = time.monotonic() + limit
    while time.monotonic() < end:
        value = sql(query)
        if predicate(value):
            return value
        time.sleep(0.5)
    raise RuntimeError(f"Timed out: {query} ({value})")

def counters():
    rows = sql("SHOW GLOBAL STATUS WHERE Variable_name LIKE 'Innodb_row_lock%' "
               "OR Variable_name='Innodb_deadlocks'")
    rows += sql("SELECT NAME, COUNT FROM information_schema.INNODB_METRICS WHERE NAME IN ('lock_deadlocks','lock_timeouts')")
    return {key: int(value) for key, value in rows}

def delta(before, after):
    return {key: after[key] - value for key, value in before.items()
            if key in ("Innodb_row_lock_time", "Innodb_row_lock_waits", "lock_deadlocks", "lock_timeouts")}

def open_round(players):
    # Only reschedule the application's existing future fixture. All state changes
    # after opening (bids, deadlines, awards, refunds) use the production API/job.
    state = board(players[0])
    rid = state["nextRoundId"]
    sql(f"UPDATE auction_round SET opens_at=UTC_TIMESTAMP()+INTERVAL 120 SECOND,"
        f"first_closes_at=UTC_TIMESTAMP()+INTERVAL 140 SECOND,"
        f"closes_at=UTC_TIMESTAMP()+INTERVAL 160 SECOND,notice_sent_at=NULL "
        f"WHERE id={rid} AND status='SCHEDULED'")
    def join(p):
        api("POST", "/auctions/budget", p, {"roundId": rid, "amount": BUDGET,
             "studioOwner": p["owner"], "studioBalance": BUDGET})
    pool(join, players)
    assert int(sql(f"SELECT COUNT(*) FROM auction_budget WHERE round_id={rid}")[0][0]) == len(players)
    sql(f"UPDATE auction_round SET opens_at=UTC_TIMESTAMP()+INTERVAL 2 SECOND,"
        f"first_closes_at=UTC_TIMESTAMP()+INTERVAL 22 SECOND,"
        f"closes_at=UTC_TIMESTAMP()+INTERVAL 42 SECOND WHERE id={rid} AND status='SCHEDULED'")
    wait_for(f"SELECT status FROM auction_round WHERE id={rid}", lambda r: r[0][0] == "OPEN")
    return rid

def run_burst(out, name, rid, players, times, lot_index):
    config = {"base": BASE, "roundId": rid, "players": players, "times": times, "lotIndex": lot_index}
    before = counters()
    with tempfile.TemporaryDirectory(prefix="artiston-k6-") as tmp:
        file = Path(tmp) / "input.json"
        file.write_text(json.dumps(config), encoding="utf-8")
        summary = out / f"{name}.json"
        env = os.environ.copy()
        env.update(AUCTION_INPUT=str(file), AUCTION_SUMMARY=str(summary))
        with (out / f"{name}.log").open("w", encoding="utf-8") as log:
            process = subprocess.run(["k6", "run", "--quiet", str(SCRIPT)], env=env,
                stdout=log, stderr=subprocess.STDOUT)
    after = counters()
    data = json.loads(summary.read_text(encoding="utf-8"))["metrics"]
    status_counts = {}
    for line in (out / f"{name}.log").read_text(encoding="utf-8").splitlines():
        if "RESULT " in line:
            code = line.split("RESULT ",1)[1].split('"',1)[0]
            status_counts[code] = status_counts.get(code, 0) + 1
    result = {
        "stage": name, "round": rid, "vus": len(players), "waves": len(times),
        "exit": process.returncode, "accepted": data["bid_accepted"]["values"]["count"],
        "conflicts": data["bid_conflict"]["values"]["count"],
        "unexpected": data["bid_unexpected"]["values"]["count"],
        "duration_ms": data["bid_duration"]["values"],
        "send_offset_ms": data["bid_send_offset"]["values"],
        "statuses": status_counts, "row_lock_delta": delta(before, after),
        "k6_rps_all_http": data["http_reqs"]["values"]["rate"],
    }
    print(json.dumps(result), flush=True)
    return result

def settle(rid, players, out, award_second):
    wait_for(f"SELECT first_closes_at IS NULL FROM auction_round WHERE id={rid}", lambda r:r[0][0]=="1")
    if award_second:
        winner = int(sql(f"SELECT winner_agency_id FROM auction_lot WHERE round_id={rid} ORDER BY id LIMIT 1")[0][0])
        old = next(p for p in players if p["id"] == winner)
        state = board(old)
        lot = state["lots"][1]
        code, rejected = api("POST","/auctions/bids",old,{"roundId":rid,"lotId":lot["id"],
                "amount":lot["minimumBid"],"expectedVersion":lot["version"]}, expected=(409,))
        assert rejected["code"] == "BID_BLOCKED"
        eligible = [p for p in players if p["id"] != winner]
        result = run_burst(out,"second-lot",rid,eligible,[int(time.time()*1000)+6000],1)
        assert result["accepted"] == 1 and result["unexpected"] == 0
    else:
        result = None
    wait_for(f"SELECT status FROM auction_round WHERE id={rid}",lambda r:r[0][0]=="CLOSED")
    lots = sql(f"SELECT l.id,l.status,l.current_price,COALESCE(l.winner_agency_id,0),"
               f"(SELECT COUNT(*) FROM bid b WHERE b.lot_id=l.id AND b.status='WON'),"
               f"(SELECT COUNT(*) FROM mail m WHERE m.source_type='AUCTION_LOT' AND m.source_id=l.id AND m.type='AUCTION_WON') "
               f"FROM auction_lot l WHERE l.round_id={rid} ORDER BY l.id")
    errors = sql(f"""SELECT COUNT(*) FROM auction_budget a JOIN agency g ON g.id=a.agency_id
        WHERE a.round_id={rid} AND (a.available_amount<>0 OR a.returned_amount IS NULL
          OR a.initial_amount-a.returned_amount<>COALESCE((SELECT SUM(b.amount) FROM bid b
            WHERE b.round_id=a.round_id AND b.agency_id=a.agency_id AND b.status='WON'),0)
          OR a.initial_amount<>-COALESCE((SELECT SUM(c.delta) FROM currency_ledger c WHERE c.agency_id=a.agency_id
            AND c.ref_id=a.round_id AND c.ref_type='auction_round' AND c.reason='AUCTION_BUDGET_HOLD'),0)
          OR a.returned_amount<>COALESCE((SELECT SUM(c.delta) FROM currency_ledger c WHERE c.agency_id=a.agency_id
            AND c.ref_id=a.round_id AND c.ref_type='auction_round' AND c.reason='AUCTION_BUDGET_RETURN'),0)
          OR g.currency<>a.returned_amount)""")[0][0]
    held = sql(f"SELECT COUNT(*) FROM bid WHERE round_id={rid} AND status='TOP'")[0][0]
    duplicate = sql(f"SELECT COUNT(*) FROM (SELECT agency_id FROM bid WHERE round_id={rid} AND status='WON' GROUP BY agency_id HAVING COUNT(*)>1) d")[0][0]
    totals = sql(f"SELECT COUNT(*),SUM(initial_amount),SUM(returned_amount) FROM auction_budget WHERE round_id={rid}")[0]
    extensions = sql(f"SELECT extend_count FROM auction_round WHERE id={rid}")[0][0]
    bids = sql(f"SELECT COUNT(*),SUM(status='OUTBID'),SUM(status='WON') FROM bid WHERE round_id={rid}")[0]
    verify = {"round":rid,"lots":lots,"budget_errors":int(errors),"remaining_top":int(held),
        "duplicate_winners":int(duplicate),"budget_totals":totals,"extensions":int(extensions),"bids":bids}
    print("SETTLED " + json.dumps(verify), flush=True)
    assert errors == held == duplicate == "0"
    assert int(extensions) == int(bids[0])
    assert all((l[1]=="SOLD" and l[4:]==["1","1"]) or (l[1]=="UNSOLD" and l[4:]==["0","0"]) for l in lots)
    return verify, result

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--out", required=True, type=Path)
    args=parser.parse_args()
    out=args.out.resolve()
    out.mkdir(parents=True,exist_ok=True)
    # Hard check: this fixture must be empty before onboarding.
    assert sql("SELECT COUNT(*) FROM agency")[0][0]=="0"
    players=pool(create_player,range(100))
    print(f"Created {len(players)} distinct guest agencies",flush=True)
    results=[]
    for name,n,waves,late,second in [("10",10,1,False,False),("50",50,1,False,False),
        ("100-repeat",100,12,False,True),("100-cutoff",100,1,True,False)]:
        group=players[:n]
        rid=open_round(group)
        deadline=int(sql(f"SELECT UNIX_TIMESTAMP(first_closes_at)*1000 FROM auction_round WHERE id={rid}")[0][0])
        first=deadline-900 if late else int(time.time()*1000)+6500
        result=run_burst(out,name,rid,group,[first+i*5000 for i in range(waves)],0)
        assert result["accepted"]==waves and result["unexpected"]==0, result
        verify,second_result=settle(rid,group,out,second)
        results.append({"burst":result,"settlement":verify,"second_lot":second_result})
        (out/"results.json").write_text(json.dumps(results,indent=2),encoding="utf-8")

if __name__=="__main__":
    main()
