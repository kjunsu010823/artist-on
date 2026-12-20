"""Split the player-facing corpus into chunks.

Two strategies, so they can be compared (test plan H2):
- heading: one chunk per markdown section (## / ###), tables kept whole, long sections split by paragraph
- fixed: fixed-size windows over the plain text, ignoring structure
"""

from __future__ import annotations

import hashlib
import re
from dataclasses import dataclass, field
from pathlib import Path

MAX_TOKENS = 500


@dataclass(frozen=True)
class Chunk:
    id: str
    doc: str
    section_path: str
    text: str
    source_type: str
    meta: dict = field(default_factory=dict, compare=False)

    @property
    def content_hash(self) -> str:
        return hashlib.sha256(self.text.encode()).hexdigest()[:16]


def approx_tokens(text: str) -> int:
    """Rough token count for Korean-heavy text (about 1 token per 1.6 characters, never below words)."""
    return max(len(text.split()), int(len(text) / 1.6))


def source_type(doc: str) -> str:
    if doc.startswith("rules-"):
        return "rule"
    return {"config.md": "config", "screens.md": "screen", "glossary.md": "glossary"}.get(doc, "rule")


def _chunk_id(doc: str, path: str, index: int) -> str:
    return hashlib.sha1(f"{doc}|{path}|{index}".encode()).hexdigest()[:12]


def _blocks(lines: list[str]) -> list[str]:
    """Paragraph blocks; a table (consecutive | lines) is one block."""
    blocks, cur, in_table = [], [], False
    for line in lines:
        is_table = line.lstrip().startswith("|")
        if not line.strip():
            if cur:
                blocks.append("\n".join(cur))
                cur, in_table = [], False
            continue
        if cur and is_table != in_table:
            blocks.append("\n".join(cur))
            cur = []
        cur.append(line)
        in_table = is_table
    if cur:
        blocks.append("\n".join(cur))
    return blocks


def _split_table(table: str, budget: int) -> list[str]:
    rows = table.split("\n")
    header, body = rows[:2], rows[2:]
    parts, cur = [], []
    for row in body:
        if cur and approx_tokens("\n".join(header + cur + [row])) > budget:
            parts.append("\n".join(header + cur))
            cur = []
        cur.append(row)
    if cur or not parts:
        parts.append("\n".join(header + cur))
    return parts


def chunk_heading(doc: str, markdown: str) -> list[Chunk]:
    title = doc
    sections: list[tuple[str, list[str]]] = []
    h2 = h3 = None
    cur: list[str] = []

    def flush():
        if any(line.strip() for line in cur):
            path = " > ".join(p for p in (title, h2, h3) if p)
            sections.append((path, list(cur)))

    for line in markdown.splitlines():
        m = re.match(r"^(#{1,3})\s+(.*)", line)
        if m:
            flush()
            cur = []
            level, text = len(m.group(1)), m.group(2).strip()
            if level == 1:
                title, h2, h3 = text, None, None
            elif level == 2:
                h2, h3 = text, None
            else:
                h3 = text
            continue
        cur.append(line)
    flush()

    chunks: list[Chunk] = []
    for path, lines in sections:
        pieces, buf = [], []
        for block in _blocks(lines):
            candidate = "\n\n".join(buf + [block])
            if buf and approx_tokens(candidate) > MAX_TOKENS:
                pieces.append("\n\n".join(buf))
                buf = []
            if approx_tokens(block) > MAX_TOKENS and block.lstrip().startswith("|"):
                pieces.extend(_split_table(block, MAX_TOKENS))
                continue
            buf.append(block)
        if buf:
            pieces.append("\n\n".join(buf))
        for i, piece in enumerate(pieces):
            text = f"[{path}]\n{piece.strip()}"
            chunks.append(Chunk(_chunk_id(doc, path, i), doc, path, text, source_type(doc)))
    return chunks


def chunk_fixed(doc: str, markdown: str, size_tokens: int = 512) -> list[Chunk]:
    text = re.sub(r"\n{3,}", "\n\n", markdown).strip()
    size_chars = int(size_tokens * 1.6)
    chunks = []
    for i, start in enumerate(range(0, len(text), size_chars)):
        piece = text[start : start + size_chars]
        chunks.append(Chunk(_chunk_id(doc, f"fixed{size_tokens}", i), doc, f"{doc} #{i}", piece, source_type(doc)))
    return chunks


def load_corpus(corpus_dir: Path, strategy: str = "heading") -> list[Chunk]:
    chunks: list[Chunk] = []
    for path in sorted(corpus_dir.glob("*.md")):
        if path.name.lower() == "readme.md":
            continue
        md = path.read_text(encoding="utf-8")
        if strategy == "heading":
            chunks.extend(chunk_heading(path.name, md))
        elif strategy.startswith("fixed"):
            chunks.extend(chunk_fixed(path.name, md, int(strategy.removeprefix("fixed") or 512)))
        else:
            raise ValueError(f"unknown chunking strategy: {strategy}")
    return chunks


def corpus_hash(corpus_dir: Path) -> str:
    h = hashlib.sha256()
    for path in sorted(corpus_dir.glob("*.md")):
        h.update(path.name.encode())
        h.update(path.read_bytes())
    return h.hexdigest()[:12]
