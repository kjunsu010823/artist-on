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


def _to_float(token: str) -> float:
    token = token.replace("−", "-").replace(",", "")
    return float(token)


def extract(text: str) -> list[float]:
    """Every number in the text, normalized (1,300 -> 1300.0, −10 -> -10.0)."""
    out = []
    for m in _NUM.finditer(text):
        try:
            out.append(_to_float(m.group(0)))
        except ValueError:
            continue
    return out


def _walk(value: Any) -> Iterable[float]:
    if isinstance(value, bool) or value is None:
        return
    if isinstance(value, (int, float)):
        yield float(value)
    elif isinstance(value, str):
        yield from extract(value)
    elif isinstance(value, dict):
        for v in value.values():
            yield from _walk(v)
    elif isinstance(value, (list, tuple)):
        for v in value:
            yield from _walk(v)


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
    for n in extract(answer):
        if abs(n) in STRUCTURAL or n in allowed or abs(n) in allowed:
            continue
        bad.append(n)
    return bad


def contains_number(answer: str, expected: float) -> bool:
    return any(abs(n - expected) < 1e-6 for n in extract(answer))
