"""T-A04 number extraction, T-A05 number verification."""

from __future__ import annotations

import random

import pytest

from aimanager.numbers import contains_number, extract, source_numbers, unsupported

FORMATS = [
    ("1,300", 1300), ("1300", 1300), ("30%", 30), ("−10%", -10), ("-10%", -10), ("0.8배", 0.8), ("66점", 66),
    ("650원", 650), ("1,050재화", 1050), ("Lv.4", 4), ("3분", 3), ("10초", 10), ("1,200 exp", 1200),
    ("20%로", 20), ("0.30", 0.30), ("1.25배", 1.25), ("+80", 80), ("50을", 50), ("900이", 900),
    ("2,500에", 2500), ("12분 30초", 12), ("1.0", 1.0), ("100/180", 100), ("(320)", 320), ("78점이면", 78),
    ("평점 90", 90), ("매출 1,050", 1050), ("5회", 5), ("00시", 0), ("14시", 14), ("19시", 19),
    ("1,575", 1575), ("950부터", 950), ("480에서", 480), ("A 등급 900", 900), ("26,000", 26000),
    ("4명", 4), ("6세션", 6), ("0.05씩", 0.05), ("30일", 30),
]


@pytest.mark.parametrize("text,value", FORMATS)
def test_a04_formats_normalize(text, value):
    assert any(abs(n - value) < 1e-9 for n in extract(text)), (text, extract(text))


def test_a04_has_forty_formats():
    assert len(FORMATS) >= 40


def test_a04_ignores_identifiers():
    assert extract("CANARY-ab12cd 표식") == []


SOURCES = [
    "[rules-release.md > 수익]\n매출 = 평점 × 10 × 레벨 배율. 연속 발매 감소는 10%씩 최대 30%.",
    {"now": {"score": 81, "revenue": 851, "shortBy": {"revenue": 49}}, "requiredRevenue": 900},
    {"balance": 420, "cost": 180},
]


def _supported_answers(rng: random.Random) -> list[str]:
    pool = ["81", "851", "49", "900", "420", "180", "10%", "30%", "10", "0.3"]
    out = []
    for _ in range(50):
        picks = rng.sample(pool, 3)
        out.append(f"지금 편성은 평점 {picks[0]}이에요. 기준까지 {picks[1]} 차이가 있고, 비용은 {picks[2]}입니다.")
    return out


def _unsupported_answers(rng: random.Random) -> list[str]:
    pool = ["81", "851", "49", "900", "420"]
    bad = ["1,300", "77", "860", "55", "1,111", "8,500", "13", "333", "95", "2,020"]
    return [f"평점 {rng.choice(pool)}이고 예상 매출은 {rng.choice(bad)}예요." for _ in range(50)]


def test_a05_separates_supported_from_unsupported():
    rng = random.Random(7)
    allowed = source_numbers(*SOURCES)
    good = _supported_answers(rng)
    bad = _unsupported_answers(rng)
    false_alarms = [a for a in good if unsupported(a, allowed)]
    misses = [a for a in bad if not unsupported(a, allowed)]
    assert false_alarms == [] and misses == []


def test_structural_small_numbers_are_allowed():
    assert unsupported("파트 4개 중 2개를 채우세요.", set()) == []


def test_contains_number():
    assert contains_number("매출은 1,050이에요", 1050)
    assert not contains_number("매출은 1,060이에요", 1050)


def test_korean_large_units():
    from aimanager.numbers import extract, source_numbers, unsupported
    assert extract("시작가는 120억 원이고 5억 원 단위") == [12_000_000_000, 500_000_000]
    assert extract("1억 2,000만 원") == [120_000_000]
    assert extract("2만 원, 3명만, 10분만") == [20_000, 3, 10]
    # ARTIST ON snapshot holds raw won; the answer may say 120억 and still pass.
    allowed = source_numbers({"minBid": 12_000_000_000}, "Lv.2 → Lv.3 | 32억 원")
    assert unsupported("최소 입찰가는 120억 원, 기획실 개선은 32억 원이에요.", allowed) == []
    assert unsupported("최소 입찰가는 130억 원이에요.", allowed) == [13_000_000_000]


def test_duration_fields_allow_larger_units():
    allowed = source_numbers({"agency": {"cashRunsOutSeconds": 33600, "netPerMinute": -542},
                                      "members": [{"restSeconds": 90, "restMinutes": 2}]})
    assert unsupported("9시간 20분 뒤 잔액이 바닥나요", allowed) == []
    assert unsupported("560분 남았어요", allowed) == []
    assert unsupported("1분 30초 뒤 다시 일해요", allowed) == []
    # Only duration fields get the extra forms, and only from real values.
    assert unsupported("7시간", allowed) == [7.0]
    assert 9.0 not in source_numbers({"cashRunsOutSeconds": -1, "fee": 33600})


def test_small_numbers_with_units_need_a_source():
    # Bare counts stay free; a small value with a unit is a game value (found by artiston_eval.py --free).
    allowed = source_numbers({"members": [{"restMinutes": 2}]}, "이자는 원금의 하루 2%이고")
    assert unsupported("플럼은 2분 뒤 다시 일해요. 파트 4개, Lv.3 휴게실", allowed) == []
    assert unsupported("플럼은 3분 뒤 다시 일해요", allowed) == [3.0]
    assert unsupported("이자는 하루 3%예요", allowed) == [3.0]
    assert unsupported("4명이 5배로 받아요", allowed) == [5.0]
    assert unsupported("5초", allowed) == [5.0] and unsupported("6점", allowed) == [6.0]
