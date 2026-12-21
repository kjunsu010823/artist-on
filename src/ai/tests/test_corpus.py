"""T-A01 chunking rules, T-A02 reproducibility, T-A03 alias expansion, config export."""

from __future__ import annotations

import re

from aimanager.corpus.chunker import MAX_TOKENS, approx_tokens, chunk_fixed, load_corpus
from aimanager.corpus.export_config import PUBLIC_KEYS, from_migrations, render
from aimanager.corpus.glossary import expand, load_aliases, parse_aliases

from conftest import CORPUS


def test_a01_chunks_keep_tables_whole_and_carry_heading_path(chunks):
    assert len(chunks) > 30
    for c in chunks:
        assert c.text.startswith("["), c.id  # heading path prefix
        assert approx_tokens(c.text) <= MAX_TOKENS + 40, (c.section_path, approx_tokens(c.text))
        lines = c.text.split("\n")
        for i, line in enumerate(lines):
            if line.startswith("|") and (i == 0 or not lines[i - 1].startswith("|")):
                # every table fragment starts with its header row followed by the separator row
                assert i + 1 < len(lines) and re.match(r"^\|\s*-", lines[i + 1]), (c.section_path, line)


def test_a01_no_table_row_is_lost(chunks):
    source_rows = set()
    for path in CORPUS.glob("*.md"):
        for line in path.read_text(encoding="utf-8").splitlines():
            if line.startswith("|") and not re.match(r"^\|\s*-", line):
                source_rows.add(line)
    chunk_rows = {line for c in chunks for line in c.text.split("\n") if line.startswith("|")}
    assert source_rows <= chunk_rows


def test_a02_same_input_same_ids_and_hashes():
    a = load_corpus(CORPUS, "heading")
    b = load_corpus(CORPUS, "heading")
    assert [(c.id, c.content_hash) for c in a] == [(c.id, c.content_hash) for c in b]
    assert len({c.id for c in a}) == len(a)


def test_fixed_chunking_baseline_exists():
    md = (CORPUS / "rules-release.md").read_text(encoding="utf-8")
    parts = chunk_fixed("rules-release.md", md, 512)
    assert len(parts) >= 2 and all(len(p.text) <= int(512 * 1.6) for p in parts)


def test_a03_every_alias_expands_to_its_official_name():
    aliases = load_aliases(CORPUS)
    assert len(aliases) >= 30
    for alias, canonical in aliases.items():
        assert canonical.lower() in expand(f"{alias} 어떻게 해?", aliases).lower(), alias


def test_a03_examples():
    aliases = load_aliases(CORPUS)
    assert "얼어 죽어도 아이스" in expand("얼죽아 해금 조건", aliases)
    assert "R&B" in expand("RNB 곡 뭐 있어", aliases)
    assert "스토브리그 경매" in expand("FA 시장 언제 열려", aliases)
    assert expand("발라드 해금", aliases) == "발라드 해금"  # 발라 alias must not duplicate 발라드


def test_parse_aliases_ignores_other_sections():
    md = "## 게임 용어\n| 용어 | 뜻 |\n| --- | --- |\n| 평점 | 점수 |\n## 같은 뜻의 다른 말\n| 이렇게도 부른다 | 정식 이름 |\n| --- | --- |\n| 렙 · 레벨 | 기획사 레벨 |\n"
    assert parse_aliases(md) == {"렙": "기획사 레벨", "레벨": "기획사 레벨"}


def test_config_export_matches_known_values():
    cfg = from_migrations()
    assert cfg["production.cost"] == "100,180,250,320"
    assert not any(key.startswith("streak.") for key in PUBLIC_KEYS)
    assert cfg["auction.start.S"] == "1500"
    assert all(k in cfg for k in PUBLIC_KEYS)
    md = render(cfg, "test")
    assert "agency.name.banned" not in md and "운영자" not in md  # internal keys never exported
    assert "1,500" in md


def test_checked_in_config_md_is_current():
    expected = render(from_migrations(), "마이그레이션 기준")
    assert (CORPUS / "config.md").read_text(encoding="utf-8") == expected
