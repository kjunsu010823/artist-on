# Balance draft simulator for 음악 타이쿤 (docs/02-game-design/economy.md).
# Plays scripted action plans from the same start and prints a ledger per plan: when each action starts and
# ends, money in and out, balance, ranks and agency level, until the first song unlock.
# usage: python sim.py            -> markdown ledgers on stdout
#        python sim.py --params   -> the parameter tables only
import sys
from params import P

SESS = ["보컬", "피아노", "스트링", "드럼", "신스패드", "베이스"]
GENRE = {"발라드": ["보컬", "피아노", "스트링", "드럼"], "R&B": ["보컬", "신스패드", "베이스", "드럼"]}
RANK = ["입문", "실무", "숙련", "전문"]

def rank_of(exp):
    r = 0
    for i, need in enumerate(P["rank_exp"]):
        if exp >= need:
            r = i
    return r

class Artist:
    def __init__(self, name, grade, exp, limit):
        self.name, self.grade, self.exp, self.limit = name, grade, dict(exp), dict(limit)
        self.free = 0.0
    def rank(self, s):
        return min(rank_of(self.exp.get(s, 0)), self.limit.get(s, 0))
    def gain(self, s, n):
        cap = P["rank_exp"][self.limit.get(s, 0) + 1] - 1 if self.limit.get(s, 0) + 1 < len(P["rank_exp"]) else 10 ** 9
        self.exp[s] = min(self.exp.get(s, 0) + n, cap)

class World:
    def __init__(self):
        self.t = 0.0
        self.money = P["start_money"]
        self.agency_exp = 0
        self.fac = {"기획실": 1, "연습실": 1, "녹음실": 1}
        self.artists = {}
        self.seats = []          # free-at times, one per training seat
        self.booths = [0.0]      # free-at times, one per booth
        self.pending = []        # (time, kind, data)
        self.rows = []
        self.unlocked = {g: 0 for g in GENRE}
        self.recent = []         # (time, genre) of releases
        self.reset_seats()
    def reset_seats(self):
        n = P["practice"][self.fac["연습실"]]["seats"]
        while len(self.seats) < n:
            self.seats.append(self.t)
        n = P["studio"][self.fac["녹음실"]]["booths"]
        while len(self.booths) < n:
            self.booths.append(self.t)
    def level(self):
        lv = 1
        for i, need in enumerate(P["agency_exp"], start=1):
            if self.agency_exp >= need:
                lv = i
        return lv
    def log(self, t0, t1, what, out=0, inc=0, note=""):
        self.rows.append([t0, t1, what, out, inc, note])
    # --- time and money ---
    def settle_until(self, t):
        self.pending.sort(key=lambda e: e[0])
        while self.pending and self.pending[0][0] <= t:
            ev = self.pending.pop(0)
            ev[1](ev[0])
    def wait_money(self, start, cost):
        self.settle_until(start)
        while self.money < cost:
            if not self.pending:
                raise RuntimeError("money never reaches %d" % cost)
            self.pending.sort(key=lambda e: e[0])
            start = max(start, self.pending[0][0])
            self.settle_until(start)
        return start

    # --- actions ---
    def recruit(self, a, cost, after=0):
        cap = P["office"][self.fac["기획실"]]["capacity"]
        assert len(self.artists) < cap, "기획실 정원 %d 초과" % cap
        t = self.wait_money(max(self.t, after), cost)
        self.money -= cost
        self.artists[a.name] = a
        a.free = t
        self.log(t, t, "영입 %s (%s, 주력 %s)" % (a.name, a.grade, a.main), out=cost)
        self.t = t
    def upgrade(self, fac, after=0):
        lv = self.fac[fac] + 1
        spec = {"기획실": P["office"], "연습실": P["practice"], "녹음실": P["studio"]}[fac][lv]
        t = max(self.t, after)
        while self.level() < spec["agency_lv"]:
            self.pending.sort(key=lambda e: e[0])
            t = max(t, self.pending[0][0]); self.settle_until(t)
        t = self.wait_money(t, spec["cost"])
        self.money -= spec["cost"]
        self.fac[fac] = lv
        self.t = t
        self.reset_seats()
        self.log(t, t, "%s Lv.%d" % (fac, lv), out=spec["cost"])
    def train(self, name, s, times=1, after=0):
        a = self.artists[name]
        for _ in range(times):
            i = min(range(len(self.seats)), key=lambda k: self.seats[k])
            t = max(self.t, after, a.free, self.seats[i])
            t = self.wait_money(t, P["train"]["cost"])
            self.money -= P["train"]["cost"]
            dur = P["train"]["minutes"]
            end = t + dur
            a.free = end; self.seats[i] = end
            gain = int(P["train"]["exp"] * P["practice"][self.fac["연습실"]]["eff"])
            def done(te, a=a, s=s, gain=gain, t=t):
                before = a.rank(s)
                a.gain(s, gain)
                up = a.rank(s) > before
                self.log(t, te, "훈련 %s %s +%d" % (a.name, s, gain), out=P["train"]["cost"],
                         note=("%s → %s 승급" % (RANK[before], RANK[a.rank(s)])) if up else "")
            self.pending.append((end, done, None))
            self.t = t
    def gig(self, name, kind, s=None, after=0):
        g = P["gigs"][kind]
        a = self.artists[name]
        t = max(self.t, after, a.free)
        bi = None
        if g.get("booth"):
            bi = min(range(len(self.booths)), key=lambda k: self.booths[k])
            t = max(t, self.booths[bi])
        self.settle_until(t)          # training that ends by now counts for the rank check
        if g.get("req") is not None:
            assert a.rank(s) >= g["req"], "%s %s 랭크 부족" % (name, kind)
        end = t + g["minutes"]
        a.free = end
        if bi is not None:
            self.booths[bi] = end
        def done(te, a=a, g=g, t=t, kind=kind, s=s):
            self.money += g["pay"]
            if s and g.get("exp"):
                a.gain(s, g["exp"])
            self.agency_exp += P["agency_gain"]["gig"]
            self.log(t, te, "일감 %s · %s%s" % (kind, a.name, (" (%s)" % s) if s else ""), inc=g["pay"])
        self.pending.append((end, done, None))
        self.t = t
    def produce(self, genre, cast, after=0, tutorial=False):
        parts = len(cast)
        cost = 0 if tutorial else P["produce"][parts]["cost"]
        mins = (P["tutorial_minutes"] if tutorial else P["produce"][parts]["minutes"]) * P["studio"][self.fac["녹음실"]]["time"]
        bi = min(range(len(self.booths)), key=lambda k: self.booths[k])
        t = max([self.t, after, self.booths[bi]] + [self.artists[n].free for n in cast.values()])
        t = self.wait_money(t, cost)
        self.money -= cost
        end = t + mins
        self.booths[bi] = end
        for n in cast.values():
            self.artists[n].free = end
        def done(te, genre=genre, cast=cast, t=t, cost=cost):
            score = sum(P["score"]["base"] + P["score"]["rank_bonus"][self.artists[n].rank(s)] for s, n in cast.items())
            who = ", ".join("%s %s·%s" % (s, n, RANK[self.artists[n].rank(s)]) for s, n in cast.items())   # ranks used for the score
            mult = 1 + P["agency_mult_step"] * (self.level() - 1)
            recent = sum(1 for (tr, g) in self.recent if g == genre and te - tr <= P["streak"]["window"])
            pen = min(P["streak"]["max"], P["streak"]["step"] * recent)
            revenue = int(score * P["score"]["revenue_per_point"] * mult * (1 - pen))
            self.money += revenue
            self.recent.append((te, genre))
            for s, n in cast.items():
                self.artists[n].gain(s, P["release_exp"])
            self.agency_exp += score
            note = "평점 %d · 배율 %.2f%s" % (score, mult, (" · 연속 -%d%%" % round(pen * 100)) if pen else "")
            k = self.unlocked[genre]
            if k < 3:
                need = P["unlock"][k]
                if parts == 4 and score >= need["score"] and revenue >= need["revenue"]:
                    self.unlocked[genre] = k + 1
                    note += " · **%s %d번째 곡 해금**" % (genre, k + 1)
                elif parts == 4:
                    note += " · 해금 미달 (기준 평점 %d · 매출 %d)" % (need["score"], need["revenue"])
            self.log(t, te, "%s%s %d파트 (%s)" % ("튜토리얼 " if tutorial else "", genre, parts,
                     who),
                     out=cost, inc=revenue, note=note)
        self.pending.append((end, done, None))
        self.t = t
    def finish(self):
        self.settle_until(10 ** 9)

def starter():
    a = Artist("하람", "A", P["starter"]["exp"], P["starter"]["limit"])
    a.main = "보컬"
    return a

def recruit_c(name, main):
    exp = {s: 0 for s in SESS}; exp[main] = P["recruit"]["C"]["main_exp"]
    limit = {s: 1 for s in SESS}; limit[main] = 2
    a = Artist(name, "C", exp, limit); a.main = main
    return a

def ledger(title, plan):
    w = World()
    w.artists["하람"] = starter()
    stopped = None
    try:
        plan(w)
    except (RuntimeError, AssertionError) as e:
        stopped = str(e)
    w.finish()
    # spending happens when an action starts, income when it ends: list them as separate moments
    ev = []
    for t0, t1, what, o, i, note in w.rows:
        if o and t1 > t0:
            ev.append((t0, 1, what + " 시작", o, 0, ""))
            ev.append((t1, 0, what, 0, i, note))
        else:
            ev.append((t1, 0 if i else 1, what, o, i, note))
    ev.sort(key=lambda e: (e[0], e[1]))
    out = ["#### " + title, "", "| 시각 | 한 일 | 지출 | 수입 | 잔액 | 메모 |", "| --: | --- | --: | --: | --: | --- |"]
    bal = P["start_money"]
    low = bal
    for t, _, what, o, i, note in ev:
        bal += i - o
        low = min(low, bal)
        out.append("| %d분 | %s | %s | %s | %s | %s |" % (int(t), what, ("-%d" % o) if o else "", ("+%d" % i) if i else "", f"{bal:,}", note))
    first = next((e for e in ev if "해금**" in e[5]), None)
    out.append("")
    out.append("**첫 해금 %s** · 기획사 Lv.%d · 아티스트 %d명 · 가장 낮았던 잔액 %s · 끝 잔액 %s" % (
        ("%d분" % int(first[0])) if first else "없음", w.level(), len(w.artists), f"{low:,}", f"{bal:,}"))
    assert bal == w.money, (bal, w.money)
    if stopped:
        out.append("")
        out.append("**계획 중단**: " + stopped)
    return "\n".join(out), first

# ---------- plans ----------
# The plans are what a careful player might do. Idle members take gigs while the booth or seats are busy.
def recruit_first(w):
    w.produce("발라드", {"보컬": "하람"}, tutorial=True)
    w.recruit(recruit_c("세이지", "피아노"), P["recruit"]["C"]["cost"][2])
    w.produce("발라드", {"보컬": "하람", "피아노": "세이지"})
    w.recruit(recruit_c("플럼", "드럼"), P["recruit"]["C"]["cost"][3])
    w.produce("R&B", {"보컬": "하람", "드럼": "플럼"})
    w.gig("세이지", "파트 납품", "피아노")
    w.produce("발라드", {"보컬": "하람", "피아노": "세이지", "드럼": "플럼"})
    w.gig("하람", "행사 대타", "보컬"); w.gig("세이지", "알바"); w.gig("플럼", "파트 납품", "드럼")
    w.upgrade("기획실")
    w.recruit(recruit_c("네이비", "스트링"), P["recruit"]["C"]["cost"][4])
    w.train("세이지", "피아노", 1)
    w.gig("네이비", "알바"); w.gig("플럼", "알바")
    w.produce("발라드", {"보컬": "하람", "피아노": "세이지", "스트링": "네이비", "드럼": "플럼"})

def train_first(w):
    w.produce("발라드", {"보컬": "하람"}, tutorial=True)
    w.recruit(recruit_c("세이지", "피아노"), P["recruit"]["C"]["cost"][2])
    w.gig("세이지", "알바")                           # 하람이 훈련하는 동안 세이지는 일감
    w.train("하람", "보컬", 2)
    w.train("세이지", "피아노", 1)
    w.train("하람", "보컬", 3)                       # 실무 → 숙련 (모두 25분)
    w.gig("세이지", "알바")
    w.gig("하람", "상위 납품", "보컬")                # 숙련 보컬로 큰 일감
    w.recruit(recruit_c("플럼", "드럼"), P["recruit"]["C"]["cost"][3])
    w.gig("플럼", "알바"); w.gig("세이지", "알바")
    w.produce("발라드", {"보컬": "하람", "피아노": "세이지", "드럼": "플럼"})
    w.gig("하람", "행사 대타", "보컬"); w.gig("플럼", "파트 납품", "드럼")
    w.upgrade("기획실")
    w.recruit(recruit_c("네이비", "스트링"), P["recruit"]["C"]["cost"][4])
    w.gig("네이비", "알바"); w.gig("세이지", "알바")
    w.produce("발라드", {"보컬": "하람", "피아노": "세이지", "스트링": "네이비", "드럼": "플럼"})

PLANS = [("A. 영입 먼저 — 번 돈으로 멤버를 먼저 늘린다", recruit_first),
         ("B. 훈련 먼저 — 첫 멤버를 숙련까지 키우고 행사로 번다", train_first)]

def summary_rows():
    rows = []
    for title, plan in PLANS:
        text, first = ledger(title, plan)
        last = text.strip().splitlines()[-1] if "중단" in text else [l for l in text.splitlines() if l.startswith("**첫 해금")][0]
        rows.append((title, text, last))
    return rows

if __name__ == "__main__":
    # python sim.py                 -> ledgers on stdout
    # python sim.py --doc FILE.md   -> write the ledgers into FILE.md between the ledger markers
    if len(sys.argv) > 2 and sys.argv[1] == "--doc":
        path = sys.argv[2]
        doc = open(path, encoding="utf-8").read()
        a, b = "<!-- ledger:start -->", "<!-- ledger:end -->"
        body = []
        for title, text, last in summary_rows():
            name = title.split(" — ")[0]
            body.append("<details>\n<summary>%s 장부 펼치기</summary>\n\n%s\n\n</details>\n" % (name, text.replace("#### ", "**", 1).replace("\n", "**\n", 1)))
        doc = doc[:doc.index(a) + len(a)] + "\n\n" + "\n".join(body) + "\n" + doc[doc.index(b):]
        open(path, "w", encoding="utf-8", newline="\n").write(doc)
        print("ledgers written to", path)
    else:
        for title, plan in PLANS:
            text, first = ledger(title, plan)
            print(text)
            print()
