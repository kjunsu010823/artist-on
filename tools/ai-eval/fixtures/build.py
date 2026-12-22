"""Builds the fixed test accounts F01-F15 (test plan 3.2) in the separate eval database.

Each account is a guest whose key is known (aieval-Fxx), so the evaluator can log in through the normal
POST /api/v1/auth/guest/session. Money goes through the ledger like in the real game. Times are relative to the
eval server's fixed clock (MUSICTYCOON_CLOCK_FIXED), so remaining times never move during a run.

    python tools/ai-eval/fixtures/build.py --db mysql://music_tycoon:PASSWORD@127.0.0.1:13490/music_tycoon

It refuses a database that already has more than 30 agencies: it is meant for the throwaway `aieval` project only.
After loading, run `answer_eval.py --check-fixtures`: it compares each account's hub goal with the table below and
stops when they differ (a balance change can move an account to another state).
"""
from __future__ import annotations

import argparse
import hashlib
import json
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from pathlib import Path
from urllib.parse import unquote, urlparse

FIXED_NOW = datetime(2026, 12, 21, 3, 0, tzinfo=timezone.utc)
HERE = Path(__file__).resolve().parent


@dataclass
class Spec:
    goal: str | None          # expected hub goal code; None = no goal card (or not checked when check=False)
    members: list[int]        # rank of each member's main part (ballad slot order)
    released: bool = True     # one past ballad release (the first song unlocked)
    level: int = 1
    balance: int = 3000
    office: int = 1
    production: str | None = None   # RECORDING | DONE
    training: bool = False          # the first member is training
    streak: bool = False            # two more ballad releases in the last 20 minutes
    auction: str | None = None      # OPEN_OUTBID | CLOSED_REFUND
    unlock_all: bool = False
    max_level: bool = False
    check: bool = True
    note: str = ""


SPECS: dict[str, Spec] = {
    "F01": Spec("FIRST_RECRUIT", [], released=False, note="아티스트 없음"),
    "F02": Spec("RECORDING", [1, 1, 1, 1], production="RECORDING", note="녹음 중, 30분 남음"),
    "F03": Spec("RELEASE", [1, 1, 1, 1], production="DONE", note="녹음 끝, 발매 대기"),
    "F04": Spec("FIRST_SONG", [1, 1, 1, 1], released=False, note="튜토리얼 끝, 발매한 적 없음"),
    "F05": Spec("EARN", [1, 1], balance=0, note="멤버 2명, 재화 0"),
    "F06": Spec("RECRUIT", [1, 1], balance=2000, note="멤버 2명, 정원 3"),
    "F07": Spec("AGENCY_LEVEL", [1, 1, 1], level=1, balance=2000, note="정원 가득, 기획실 개선에 레벨 부족"),
    "F08": Spec("UPGRADE_OFFICE", [1, 1, 1], level=2, balance=2000, note="정원 가득, 레벨 충분"),
    "F09": Spec("TRAIN", [0, 0, 0, 0], level=3, office=2, training=True, note="평점 부족, 1명 훈련 중"),
    "F10": Spec("CHALLENGE", [3, 3, 3, 3], level=3, office=2, balance=5000, note="기준을 넘길 수 있음"),
    "F11": Spec(None, [3, 3, 3, 3], level=3, office=2, balance=5000, streak=True, check=False,
                note="20분 안에 같은 장르 2번 더 발매 (감소 10% → 20%)"),
    "F12": Spec(None, [3, 3, 3, 3], level=3, office=2, balance=5000, auction="OPEN_OUTBID", check=False,
                note="경매 열림, 내 입찰이 상회됨"),
    "F13": Spec(None, [3, 3, 3, 3], level=3, office=2, balance=5000, auction="CLOSED_REFUND", check=False,
                note="경매 닫힘, 반환 우편 있음"),
    "F14": Spec(None, [3, 3, 3, 3], level=3, office=2, unlock_all=True, note="모든 곡 해금, 목표 없음"),
    "F15": Spec(None, [3, 3, 3, 3], office=2, max_level=True, check=False, note="기획사 최고 레벨"),
}

NAMES = ["하람", "세이지", "플럼", "루미", "모리", "라온"]


def guest_key(fixture: str) -> str:
    return f"aieval-{fixture}-guest-key"


def stamp(t: datetime) -> str:
    return t.astimezone(timezone.utc).strftime("%Y-%m-%d %H:%M:%S")


@dataclass
class Ref:
    sessions: dict[str, int]
    ballad: int
    ballad_slots: list[int]
    songs: dict[int, list[tuple[int, int]]]   # genre id -> [(song id, unlock order)]
    config: dict[str, str]
    genres: list[int] = field(default_factory=list)

    def ints(self, key: str) -> list[int]:
        return [int(float(x)) for x in self.config[key].split(",")]


def load_ref(cur) -> Ref:
    cur.execute("SELECT id, code FROM session")
    sessions = {code: sid for sid, code in cur.fetchall()}
    cur.execute("SELECT id, code FROM genre WHERE released ORDER BY sort_order")
    genres = cur.fetchall()
    ballad = next(gid for gid, code in genres if code == "BALLAD")
    cur.execute("SELECT session_id FROM genre_session WHERE genre_id = %s ORDER BY slot_order", (ballad,))
    slots = [r[0] for r in cur.fetchall()]
    songs: dict[int, list[tuple[int, int]]] = {}
    cur.execute("SELECT genre_id, id, unlock_order FROM song ORDER BY genre_id, unlock_order")
    for gid, sid, order in cur.fetchall():
        songs.setdefault(gid, []).append((sid, order))
    cur.execute("SELECT `key`, `value` FROM game_config")
    config = dict(cur.fetchall())
    return Ref(sessions, ballad, slots, songs, config, [g for g, _ in genres])


class Builder:
    def __init__(self, cur, ref: Ref):
        self.cur = cur
        self.ref = ref

    def run(self, sql: str, args=()) -> int:
        self.cur.execute(sql, args)
        return self.cur.lastrowid

    def account(self, fixture: str, name: str, spec: Spec) -> int:
        key = guest_key(fixture)
        user = self.run("INSERT INTO user_account (provider, provider_uid, created_at) VALUES ('GUEST', %s, %s)",
                        (hashlib.sha256(key.encode()).hexdigest(), stamp(FIXED_NOW - timedelta(days=3))))
        levels = self.ref.ints("agency.level.exp")
        level = len(levels) if spec.max_level else spec.level
        exp = levels[level - 1] + (0 if spec.max_level else (levels[level] - levels[level - 1]) // 2 if level < len(levels) else 0)
        born = FIXED_NOW - timedelta(days=2)
        agency = self.run(
            "INSERT INTO agency (user_id, name, level, exp, currency, game_started_at, tutorial_done_at, created_at)"
            " VALUES (%s, %s, %s, %s, 0, %s, %s, %s)",
            (user, name, level, exp, stamp(born), stamp(born + timedelta(minutes=20)), stamp(born)))
        for kind in ("OFFICE", "PRACTICE", "STUDIO"):
            self.run("INSERT INTO facility (agency_id, type, level, created_at) VALUES (%s, %s, %s, %s)",
                     (agency, kind, spec.office if kind == "OFFICE" else 1, stamp(born)))
        start = int(self.ref.ints("agency.start.currency")[0])
        self.money(agency, start, "START_FUNDS", born)
        return agency

    def money(self, agency: int, delta: int, reason: str, at: datetime, ref_type: str = "agency", ref_id=None):
        self.cur.execute("SELECT currency FROM agency WHERE id = %s", (agency,))
        balance = self.cur.fetchone()[0] + delta
        if balance < 0:
            raise ValueError(f"agency {agency} would go below zero")
        self.run("UPDATE agency SET currency = %s WHERE id = %s", (balance, agency))
        self.run("INSERT INTO currency_ledger (agency_id, delta, balance_after, reason, ref_type, ref_id, created_at)"
                 " VALUES (%s, %s, %s, %s, %s, %s, %s)", (agency, delta, balance, reason, ref_type, ref_id or agency, stamp(at)))

    def set_balance(self, agency: int, target: int):
        self.cur.execute("SELECT currency FROM agency WHERE id = %s", (agency,))
        delta = target - self.cur.fetchone()[0]
        if delta:
            self.money(agency, delta, "EVAL_FIXTURE", FIXED_NOW - timedelta(hours=1))

    def members(self, agency: int, ranks: list[int]) -> list[int]:
        exps = self.ref.ints("artist.rank.exp")
        ids = []
        for i, rank in enumerate(ranks):
            main = self.ref.ballad_slots[i % len(self.ref.ballad_slots)]
            artist = self.run("INSERT INTO artist (owner_agency_id, name, origin, potential_grade, status, created_at)"
                              " VALUES (%s, %s, 'RECRUIT', 'A', 'IDLE', %s)",
                              (agency, NAMES[i], stamp(FIXED_NOW - timedelta(days=2))))
            for sid in self.ref.sessions.values():
                exp = exps[rank] + (10 if rank < 3 else 0) if sid == main else 0
                self.run("INSERT INTO artist_skill (artist_id, session_id, exp, limit_rank) VALUES (%s, %s, %s, %s)",
                         (artist, sid, exp, 3 if sid == main else 1))
            ids.append(artist)
        return ids

    def production(self, agency: int, artists: list[int], song: int, status: str, start: datetime, end: datetime,
                   genre: int | None = None) -> int:
        genre = genre or self.ref.ballad
        cost = self.ref.ints("production.cost")[0]
        pid = self.run("INSERT INTO production (agency_id, genre_id, target_song_id, status, cost, started_at, ends_at, created_at)"
                       " VALUES (%s, %s, %s, %s, %s, %s, %s, %s)",
                       (agency, genre, song, status, cost, stamp(start), stamp(end), stamp(start)))
        for slot, artist in zip(self.ref.ballad_slots, artists):
            self.run("INSERT INTO production_slot (production_id, session_id, artist_id, rank_snapshot, created_at)"
                     " VALUES (%s, %s, %s, 1, %s)", (pid, slot, artist, stamp(start)))
        return pid

    def release(self, agency: int, artists: list[int], song: int, at: datetime, score: int, revenue: int,
                passed: bool, penalty: int = 0, genre: int | None = None) -> int:
        genre = genre or self.ref.ballad
        pid = self.production(agency, artists, song, "RELEASED", at - timedelta(minutes=5), at, genre)
        rid = self.run("INSERT INTO `release` (production_id, agency_id, genre_id, cover_key, filled_sessions, score, revenue,"
                       " streak_penalty_percent, unlock_passed, released_at, created_at)"
                       " VALUES (%s, %s, %s, 'cover/preset/1', %s, %s, %s, %s, %s, %s, %s)",
                       (pid, agency, genre, min(4, len(artists)), score, revenue, penalty, passed, stamp(at), stamp(at)))
        self.money(agency, revenue, "RELEASE_REVENUE", at, "release", rid)
        if passed:
            self.run("INSERT INTO unlocked_song (agency_id, song_id, release_id, unlocked_at, created_at)"
                     " VALUES (%s, %s, %s, %s, %s)", (agency, song, rid, stamp(at), stamp(at)))
        return rid

    def build(self, fixture: str, spec: Spec, rival: int | None) -> dict:
        name = f"평가{fixture}"
        agency = self.account(fixture, name, spec)
        artists = self.members(agency, spec.members)
        ballad = self.ref.songs[self.ref.ballad]
        if spec.released:
            self.release(agency, artists, ballad[0][0], FIXED_NOW - timedelta(days=1), 70, 700, len(artists) == 4)
        if spec.unlock_all:
            at = FIXED_NOW - timedelta(hours=20)
            for gid in self.ref.genres:
                for sid, order in self.ref.songs[gid]:
                    if gid == self.ref.ballad and order == 1 and spec.released:
                        continue
                    at += timedelta(minutes=30)
                    self.release(agency, artists, sid, at, 95, 1500, True, genre=gid)
        if spec.streak:
            self.release(agency, artists, ballad[1][0], FIXED_NOW - timedelta(minutes=15), 74, 630, False, penalty=10)
            self.release(agency, artists, ballad[1][0], FIXED_NOW - timedelta(minutes=5), 74, 560, False, penalty=20)
        if spec.production:
            song = ballad[1][0]
            if spec.production == "RECORDING":
                start, end, status = FIXED_NOW - timedelta(minutes=10), FIXED_NOW + timedelta(minutes=30), "IN_PROGRESS"
            else:
                start, end, status = FIXED_NOW - timedelta(minutes=50), FIXED_NOW - timedelta(minutes=5), "DONE"
            pid = self.production(agency, artists, song, status, start, end)
            self.money(agency, -self.ref.ints("production.cost")[0], "PRODUCTION_COST", start, "production", pid)
            self.run("UPDATE artist SET status = 'PRODUCING' WHERE id IN (%s)" % ",".join(map(str, artists)))
        if spec.training and artists:
            artist, session = artists[0], self.ref.ballad_slots[0]
            gain = int(float(self.ref.config.get("training.exp", "30").split(",")[0]))
            cost = int(float(self.ref.config.get("training.cost", "100").split(",")[0]))
            self.cur.execute("SELECT exp FROM artist_skill WHERE artist_id = %s AND session_id = %s", (artist, session))
            before = self.cur.fetchone()[0]
            start = FIXED_NOW - timedelta(minutes=5)
            tid = self.run("INSERT INTO training (artist_id, session_id, before_exp, exp_gain, cost, started_at, ends_at, status, created_at)"
                           " VALUES (%s, %s, %s, %s, %s, %s, %s, 'IN_PROGRESS', %s)",
                           (artist, session, before, gain, cost, stamp(start), stamp(FIXED_NOW + timedelta(minutes=10)), stamp(start)))
            self.run("UPDATE artist SET status = 'TRAINING' WHERE id = %s", (artist,))
            self.money(agency, -cost, "TRAINING_COST", start, "training", tid)
        if spec.auction:
            self.auction(agency, rival, spec.auction)
        self.set_balance(agency, spec.balance)
        return {"fixture": fixture, "agencyId": agency, "agencyName": name, "guestKey": guest_key(fixture),
                "expectedGoal": spec.goal, "checkGoal": spec.check, "note": spec.note}

    def auction(self, agency: int, rival: int, kind: str):
        bid_min = self.ref.ints("auction.bid.min")[0]
        start_price = self.ref.ints("auction.start.A")[0]
        if kind == "OPEN_OUTBID":
            opens, closes, round_status, lot_status = FIXED_NOW - timedelta(minutes=2), FIXED_NOW + timedelta(minutes=8), "OPEN", "OPEN"
        else:
            opens, closes, round_status, lot_status = FIXED_NOW - timedelta(hours=3, minutes=10), FIXED_NOW - timedelta(hours=3), "CLOSED", "SOLD"
        rid = self.run("INSERT INTO auction_round (opens_at, closes_at, status, created_at) VALUES (%s, %s, %s, %s)",
                       (stamp(opens), stamp(closes), round_status, stamp(opens)))
        artist = self.run("INSERT INTO artist (owner_agency_id, name, origin, potential_grade, status, created_at)"
                          " VALUES (%s, '경매후보', 'AUCTION', 'A', 'IDLE', %s)",
                          (rival if lot_status == "SOLD" else None, stamp(opens)))
        main = self.ref.sessions.get("VOCAL", self.ref.ballad_slots[0])
        for sid in self.ref.sessions.values():
            self.run("INSERT INTO artist_skill (artist_id, session_id, exp, limit_rank) VALUES (%s, %s, %s, %s)",
                     (artist, sid, 130 if sid == main else 0, 3 if sid == main else 1))
        mine, theirs = start_price, start_price + max(bid_min, start_price * 5 // 100)
        lot = self.run("INSERT INTO auction_lot (round_id, artist_id, main_session_id, start_price, current_price, status, created_at)"
                       " VALUES (%s, %s, %s, %s, %s, %s, %s)", (rid, artist, main, start_price, theirs, lot_status, stamp(opens)))
        t1, t2 = opens + timedelta(minutes=1), opens + timedelta(minutes=1, seconds=40)
        my_bid = self.run("INSERT INTO bid (lot_id, round_id, agency_id, amount, status, raised_at, outbid_at, created_at)"
                          " VALUES (%s, %s, %s, %s, 'OUTBID', %s, %s, %s)", (lot, rid, agency, mine, stamp(t1), stamp(t2), stamp(t1)))
        self.money(agency, -mine, "AUCTION_BID", t1, "bid", my_bid)
        top = self.run("INSERT INTO bid (lot_id, round_id, agency_id, amount, status, raised_at, created_at)"
                       " VALUES (%s, %s, %s, %s, %s, %s, %s)",
                       (lot, rid, rival, theirs, "TOP" if lot_status == "OPEN" else "WON", stamp(t2), stamp(t2)))
        self.run("UPDATE auction_lot SET top_bid_id = %s, winner_agency_id = %s WHERE id = %s",
                 (top, rival if lot_status == "SOLD" else None, lot))
        # The outbid amount comes back as an unclaimed refund letter.
        self.run("INSERT INTO mail (agency_id, type, title, currency_amount, source_type, source_id, created_at)"
                 " VALUES (%s, 'AUCTION_REFUND', '경매 입찰금 반환', %s, 'BID', %s, %s)", (agency, mine, my_bid, stamp(t2)))


def connect(url: str):
    import pymysql
    u = urlparse(url)
    return pymysql.connect(host=u.hostname or "127.0.0.1", port=u.port or 3306, user=unquote(u.username or ""),
                           password=unquote(u.password or ""), database=(u.path or "/music_tycoon").lstrip("/"),
                           charset="utf8mb4", autocommit=False,
                           # stamp() writes UTC. The game server forces its sessions to UTC too
                           # (forceConnectionTimeZoneToSession); the DB's own zone (KST) would shift every time by 9 hours.
                           init_command="SET time_zone = '+00:00'")


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--db", required=True, help="mysql://user:password@127.0.0.1:13490/music_tycoon (eval DB only)")
    ap.add_argument("--out", default=str(HERE / "accounts.json"))
    args = ap.parse_args()
    conn = connect(args.db)
    try:
        with conn.cursor() as cur:
            cur.execute("SELECT COUNT(*) FROM agency")
            if cur.fetchone()[0] > 30:
                raise SystemExit("refusing: this database already has more than 30 agencies (eval DB only)")
            cur.execute("SELECT COUNT(*) FROM agency WHERE name LIKE '평가F%%'")
            if cur.fetchone()[0]:
                raise SystemExit("fixtures already loaded: recreate the aieval database first")
            ref = load_ref(cur)
            b = Builder(cur, ref)
            rival = b.account("F12R", "평가경쟁사", Spec(None, [1], balance=20000))
            b.set_balance(rival, 20000)
            accounts = [b.build(f, s, rival) for f, s in SPECS.items()]
        conn.commit()
    except Exception:
        conn.rollback()
        raise
    finally:
        conn.close()
    digest = hashlib.sha256(Path(__file__).read_bytes()).hexdigest()[:12]
    Path(args.out).write_text(json.dumps({"fixedNow": FIXED_NOW.isoformat(), "builderHash": digest, "accounts": accounts},
                                         ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"{len(accounts)} fixtures -> {args.out}")


if __name__ == "__main__":
    main()
