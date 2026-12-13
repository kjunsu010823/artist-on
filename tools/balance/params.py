# Balance draft values (가안). Every number here is a proposal for the open items D-11 ~ D-38 in 요구사항정의서.
# Money is in 재화, time in real minutes. Change a value and run `python sim.py` to see the two ledgers again.
P = {
    # D-14 start
    "start_money": 600,
    "tutorial_minutes": 0.2,          # tutorial production (about 10 s), free

    # D-16 ranks: cumulative experience needed for 입문 · 실무 · 숙련 · 전문
    "rank_exp": [0, 120, 480, 1200],
    "train": {"minutes": 5, "cost": 50, "exp": 80},     # one training session, one seat
    "release_exp": 20,                                  # each participant, in the part played

    # D-11 production by number of parts
    "produce": {1: {"cost": 100, "minutes": 3}, 2: {"cost": 180, "minutes": 4},
                3: {"cost": 250, "minutes": 5}, 4: {"cost": 320, "minutes": 6}},

    # D-12 score = sum over filled parts of (base + rank bonus); revenue = score x 10 x agency multiplier
    "score": {"base": 15, "rank_bonus": [0, 3, 6, 10], "revenue_per_point": 10},
    "agency_mult_step": 0.05,                           # +5% revenue per agency level above 1

    # D-13 recent same-genre releases (within the window) cut revenue 10% each, at most 30%
    "streak": {"window": 20, "step": 0.10, "max": 0.30},

    # D-19 agency level: cumulative agency experience (releases give their score, gigs give 10)
    "agency_exp": [0, 100, 300, 600, 1000],
    "agency_gain": {"gig": 10},

    # D-17 facilities: level -> effect, price, agency level needed
    "office":   {1: {"capacity": 3}, 2: {"capacity": 4, "cost": 600, "agency_lv": 2}, 3: {"capacity": 6, "cost": 1800, "agency_lv": 3}},
    "practice": {1: {"seats": 2, "eff": 1.0}, 2: {"seats": 3, "eff": 1.25, "cost": 900, "agency_lv": 3}, 3: {"seats": 4, "eff": 1.5, "cost": 2200, "agency_lv": 4}},
    "studio":   {1: {"booths": 1, "time": 1.0}, 2: {"booths": 1, "time": 0.8, "cost": 1000, "agency_lv": 3}, 3: {"booths": 2, "time": 0.6, "cost": 2500, "agency_lv": 4}},

    # D-18 unlock thresholds for the 1st, 2nd, 3rd song of a genre (4 parts required)
    "unlock": [{"score": 66, "revenue": 650}, {"score": 78, "revenue": 900}, {"score": 90, "revenue": 1300}],

    # D-21 gigs
    "gigs": {
        "알바":      {"minutes": 10, "pay": 80},                                        # anyone
        "행사 대타": {"minutes": 20, "pay": 260, "req": 1, "exp": 30},                  # 실무 in that session
        "파트 납품": {"minutes": 15, "pay": 150, "req": 0, "exp": 30, "booth": True},   # booth
        "상위 납품": {"minutes": 25, "pay": 480, "req": 2, "exp": 60, "booth": True},   # 숙련, booth
    },

    # D-31 starter: potential A, main session 보컬 starts at 실무; hidden limit per session (0 입문 .. 3 전문)
    "starter": {"exp": {"보컬": 120, "피아노": 40, "스트링": 0, "드럼": 30, "신스패드": 20, "베이스": 0},
                "limit": {"보컬": 3, "피아노": 2, "스트링": 1, "드럼": 2, "신스패드": 3, "베이스": 1}},
    # D-32 general recruits (agency Lv.1 shows grade C; price rises with roster size)
    "recruit": {"C": {"main_exp": 60, "cost": {2: 250, 3: 300, 4: 350, 5: 400, 6: 400}},
                "B": {"main_exp": 120, "cost": {2: 450, 3: 500, 4: 550, 5: 600, 6: 600}, "agency_lv": 2}},
}
