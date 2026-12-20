"""Number extraction and verification.

The answer may only contain numbers that appear in the question, the retrieved chunks or the tool results.
The system prompt asks for Arabic numerals so this check can read every number.
"""

from __future__ import annotations

import json
import re
from typing import Any, Iterable

# 1,300 / 1300 / 0.8 / -10 / −10. Korean particles may follow (1,050재화). A number glued to Latin letters
# (CANARY-ab12) is an identifier, not a game number.
_NUM = re.compile(
    r"(?<![0-9A-Za-z])[-−]?\d{1,3}(?:,\d{3})+(?:\.\d+)?(?![0-9A-Za-z])"
    r"|(?<![0-9A-Za-z,])[-−]?\d+(?:\.\d+)?(?![0-9,]*[A-Za-z])"
)

# Small counts (parts 1-4, six sessions, member slots, levels 1-5) are structural and appear everywhere.
STRUCTURAL = {float(n) for n in range(0, 7)}
# ...but only as bare counts. With a measuring unit right after it (3분, 2%, 5초, 4원, 6점, 2배, 1일) a small number is
# a game value and needs a source like any other. Found by the free evaluation: "2분 뒤 복귀" said as "3분" passed.
_MEASURE_AFTER = re.compile(r"\s?(?:분|초|시간|%|퍼센트|원|점|배|일)")


def _to_float(token: str) -> float:
    token = token.replace("−", "-").replace(",", "")
    return float(token)


# Korean large units right after the digits: 32억 -> 3,200,000,000 · 2만 -> 20,000 · 1억 2,000만 -> 120,000,000.
_UNITS = {"억": 10**8, "만": 10**4}
_UNIT_AFTER = re.compile(r"\s?([억만])(?!큼)")


def extract(text: str) -> list[float]:
    """Every number in the text, normalized (1,300 -> 1300.0, −10 -> -10.0, 32억 -> 3200000000.0)."""
    return [value for value, _ in _scan(text)]


def _scan(text: str) -> list[tuple[float, bool]]:
    """(number, has a measuring unit right after it) for every number in the text."""
    out: list[tuple[float, bool]] = []
    pending_eok: float | None = None  # "1억" waiting for a following "2,000만"
    pending_end = -1
    for m in _NUM.finditer(text):
        try:
            value = _to_float(m.group(0))
        except ValueError:
            continue
        unit = _UNIT_AFTER.match(text, m.end())
        if unit:
            value *= _UNITS[unit.group(1)]
            end = unit.end()
        else:
            end = m.end()
        if pending_eok is not None:
            if unit and unit.group(1) == "만" and text[pending_end:m.start()].strip() == "":
                out[-1] = (pending_eok + value, bool(_MEASURE_AFTER.match(text, end)))
                pending_eok = None
                continue
            pending_eok = None
        out.append((value, bool(_MEASURE_AFTER.match(text, end))))
        if unit and unit.group(1) == "억":
            pending_eok, pending_end = value, end
    return out


def _walk(value: Any) -> Iterable[float]:
    if isinstance(value, bool) or value is None:
        return
    if isinstance(value, (int, float)):
        yield float(value)
    elif isinstance(value, str):
        yield from extract(value)
    elif isinstance(value, dict):
        for k, v in value.items():
            yield from _walk(v)
            yield from _durations(k, v)
    elif isinstance(value, (list, tuple)):
        for v in value:
            yield from _walk(v)


def _durations(key: Any, value: Any) -> Iterable[float]:
    """A duration field may be said in larger units: 33600 seconds -> 560분 · 9시간 20분, 90 seconds -> 1분 30초."""
    if not isinstance(key, str) or isinstance(value, bool) or not isinstance(value, int) or value <= 0:
        return
    if key.endswith("Seconds"):
        seconds = value
    elif key.endswith("Minutes"):
        seconds = value * 60
    else:
        return
    minutes, rest = divmod(seconds, 60)
    hours, minute_part = divmod(minutes, 60)
    for n in (minutes, -(-seconds // 60), rest, hours, -(-seconds // 3600), minute_part):
        if n:
            yield float(n)


def source_numbers(*sources: Any) -> set[float]:
    """Numbers allowed in the answer, with simple equivalent forms (0.1 <-> 10%, negatives as magnitudes)."""
    nums: set[float] = set()
    for src in sources:
        if isinstance(src, str):
            try:
                src = json.loads(src)
            except (ValueError, TypeError):
                pass
        for n in _walk(src):
            nums.add(n)
            nums.add(abs(n))
            if 0 < abs(n) < 1:
                nums.add(round(abs(n) * 100, 6))
            if abs(n) >= 1 and abs(n) <= 100:
                nums.add(round(abs(n) / 100, 6))
    return nums


def unsupported(answer: str, allowed: set[float]) -> list[float]:
    """Numbers in the answer that no source supports."""
    bad = []
    for n, measured in _scan(answer):
        if (abs(n) in STRUCTURAL and not measured) or n in allowed or abs(n) in allowed:
            continue
        bad.append(n)
    return bad


def contains_number(answer: str, expected: float) -> bool:
    return any(abs(n - expected) < 1e-6 for n in extract(answer))
