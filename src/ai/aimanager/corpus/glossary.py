"""Alias expansion from the glossary ("같은 뜻의 다른 말" table).

Player slang such as 얼죽아 rarely appears in general text, so embeddings cannot be trusted to map it to the
official name. A dictionary is deterministic, free, and testable.
"""

from __future__ import annotations

import re
from functools import lru_cache
from pathlib import Path


def _norm(s: str) -> str:
    return re.sub(r"\s+", "", s).lower()


def parse_aliases(glossary_md: str) -> dict[str, str]:
    aliases: dict[str, str] = {}
    in_section = False
    for line in glossary_md.splitlines():
        if line.startswith("## "):
            in_section = "다른 말" in line
            continue
        if not in_section or not line.startswith("|") or "---" in line:
            continue
        cells = [c.strip() for c in line.strip("|").split("|")]
        if len(cells) < 2 or cells[0] == "이렇게도 부른다":
            continue
        canonical = cells[1]
        for alias in cells[0].split("·"):
            alias = alias.strip()
            if alias:
                aliases[_norm(alias)] = canonical
    return aliases


@lru_cache
def load_aliases(corpus_dir: Path) -> dict[str, str]:
    path = corpus_dir / "glossary.md"
    return parse_aliases(path.read_text(encoding="utf-8")) if path.exists() else {}


def expand(query: str, aliases: dict[str, str]) -> str:
    """Append the official name of every alias found in the query (spaces and case ignored)."""
    q = _norm(query)
    found = []
    # Longer aliases first so "불꺼진방" wins over shorter overlaps.
    for alias in sorted(aliases, key=len, reverse=True):
        if alias and alias in q:
            canonical = aliases[alias]
            if canonical.lower() not in query.lower() and canonical not in found:
                found.append(canonical)
    return query if not found else f"{query} ({', '.join(found)})"
