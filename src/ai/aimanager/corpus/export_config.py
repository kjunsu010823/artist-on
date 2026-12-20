"""Generate docs/ai-corpus/config.md from game_config.

Source of truth is the game_config table. Two ways to read it:
- default: replay the Flyway migrations (no database needed, same result as a fresh server)
- --db mysql://user:pass@host:port/db : read a running server's table (picks up admin console edits)

Only player-facing keys are exported; internal ones (banned words etc.) are skipped on purpose.
Run:  python -m aimanager.corpus.export_config [--db URL] [--out PATH]
"""

from __future__ import annotations

import argparse
import re
from pathlib import Path
from urllib.parse import urlparse

from aimanager.settings import REPO_ROOT

MIGRATIONS = REPO_ROOT / "src" / "server" / "src" / "main" / "resources" / "db" / "migration"

# key -> (group, label, unit, how to read a list)
PUBLIC_KEYS: dict[str, tuple[str, str, str, str]] = {
    "production.cost": ("제작", "제작 비용", "재화", "참여 파트 1·2·3·4명"),
    "production.minutes": ("제작", "제작 시간", "분", "참여 파트 1·2·3·4명"),
    "production.tutorial.seconds": ("제작", "첫 발매 튜토리얼 제작 시간", "초", ""),
    "production.cancel.refund": ("제작", "제작 취소 시 돌려받는 비율", "", ""),
    "score.base": ("평점·매출", "파트 하나의 기본 점수", "점", ""),
    "score.rank.bonus": ("평점·매출", "랭크 보너스", "점", "입문·실무·숙련·전문"),
    "revenue.per.point": ("평점·매출", "평점 1점당 매출", "재화", ""),
    "streak.window.minutes": ("평점·매출", "같은 장르 연속 발매로 보는 시간", "분", ""),
    "streak.step": ("평점·매출", "연속 발매 1회당 매출 감소", "", ""),
    "streak.max": ("평점·매출", "연속 발매 매출 감소 최대", "", ""),
    "release.artist.exp": ("성장", "발매 1회에 참여 아티스트가 받는 경험치", "exp", ""),
    "artist.rank.exp": ("성장", "아티스트 랭크 기준 경험치", "exp", "입문·실무·숙련·전문"),
    "agency.level.exp": ("성장", "기획사 레벨 기준 경험치", "exp", "Lv.1·2·3·4·5"),
    "agency.revenue.step": ("성장", "기획사 레벨 1당 매출 배율 증가", "", ""),
    "agency.start.currency": ("시작", "시작 재화", "재화", ""),
    "artist.first.exp": ("영입", "첫 무료 아티스트 능력치 합", "", ""),
    "artist.first.rerolls": ("영입", "첫 무료 아티스트 다시 뽑기 횟수", "회", ""),
    "artist.recruit.minutes": ("영입", "일반 영입 후보 갱신 주기", "분", ""),
    "artist.recruit.refresh.cost": ("영입", "후보 즉시 갱신 비용", "재화", ""),
    "artist.recruit.b.level": ("영입", "B 등급 후보가 나오기 시작하는 기획사 레벨", "", ""),
    "artist.recruit.c.cost": ("영입", "C 등급 계약금", "재화", "기획사 Lv.1·2·3·4·5"),
    "artist.recruit.b.cost": ("영입", "B 등급 계약금", "재화", "기획사 Lv.1·2·3·4·5"),
    "training.seconds": ("훈련", "훈련 시간", "초", ""),
    "training.cost": ("훈련", "훈련 비용", "재화", ""),
    "training.exp": ("훈련", "훈련 기본 경험치", "exp", ""),
    "facility.office.capacity": ("시설", "기획실 아티스트 정원", "명", "시설 Lv.1·2·3"),
    "facility.office.cost": ("시설", "기획실 업그레이드 비용", "재화", "시설 Lv.1·2·3"),
    "facility.office.requiredLevel": ("시설", "기획실 필요 기획사 레벨", "", "시설 Lv.1·2·3"),
    "facility.practice.seats": ("시설", "연습실 훈련석", "석", "시설 Lv.1·2·3"),
    "facility.practice.efficiency": ("시설", "연습실 훈련 효율", "배", "시설 Lv.1·2·3"),
    "facility.practice.cost": ("시설", "연습실 업그레이드 비용", "재화", "시설 Lv.1·2·3"),
    "facility.practice.requiredLevel": ("시설", "연습실 필요 기획사 레벨", "", "시설 Lv.1·2·3"),
    "facility.studio.booths": ("시설", "녹음실 부스 수", "개", "시설 Lv.1·2·3"),
    "facility.studio.time": ("시설", "녹음실 제작 시간 배율", "배", "시설 Lv.1·2·3"),
    "facility.studio.cost": ("시설", "녹음실 업그레이드 비용", "재화", "시설 Lv.1·2·3"),
    "facility.studio.requiredLevel": ("시설", "녹음실 필요 기획사 레벨", "", "시설 Lv.1·2·3"),
    "gig.agency.exp": ("일감", "일감 완료 시 기획사 경험치", "exp", ""),
    "auction.hours": ("경매", "경매 시작 시각", "시", ""),
    "auction.duration.seconds": ("경매", "경매 진행 시간", "초", ""),
    "auction.notice.seconds": ("경매", "시작 전 알림", "초 전", ""),
    "auction.grade.weights": ("경매", "매물 등급 확률", "%", "S·A·B"),
    "auction.start.S": ("경매", "S 등급 시작가", "재화", ""),
    "auction.start.A": ("경매", "A 등급 시작가", "재화", ""),
    "auction.start.B": ("경매", "B 등급 시작가", "재화", ""),
    "auction.bid.min": ("경매", "최소 인상액", "재화", ""),
    "auction.bid.percent": ("경매", "최소 인상 비율", "%", ""),
    "auction.extend.window.seconds": ("경매", "마감 연장이 걸리는 마지막 구간", "초", ""),
    "auction.extend.seconds": ("경매", "마감 연장 1회 시간", "초", ""),
    "auction.extend.max": ("경매", "마감 연장 최대 횟수", "회", ""),
    "mail.expire.days": ("우편", "일반 우편 보관 기간", "일", ""),
}


def _strip_comments(sql: str) -> str:
    return re.sub(r"--[^\n]*", "", sql)


def from_migrations(directory: Path = MIGRATIONS) -> dict[str, str]:
    cfg: dict[str, str] = {}
    for path in sorted(directory.glob("V*.sql")):
        sql = _strip_comments(path.read_text(encoding="utf-8"))
        for block in re.finditer(r"INSERT\s+INTO\s+`?game_config`?\s*\([^)]*\)\s*VALUES(.*?);", sql, re.S | re.I):
            for key, value in re.findall(r"\(\s*'([^']+)'\s*,\s*'([^']*)'\s*\)", block.group(1)):
                cfg[key] = value
        for value, key in re.findall(
            r"UPDATE\s+`?game_config`?\s+SET\s+`?value`?\s*=\s*'([^']*)'\s+WHERE\s+`?key`?\s*=\s*'([^']+)'", sql, re.I
        ):
            cfg[key] = value
    return cfg


def from_db(url: str) -> dict[str, str]:
    import pymysql

    u = urlparse(url)
    conn = pymysql.connect(
        host=u.hostname, port=u.port or 3306, user=u.username, password=u.password or "",
        database=u.path.lstrip("/"), charset="utf8mb4",
    )
    try:
        with conn.cursor() as cur:
            cur.execute("SELECT `key`, `value` FROM game_config")
            return {k: v for k, v in cur.fetchall()}
    finally:
        conn.close()


def _fmt(value: str) -> str:
    parts = [p.strip() for p in value.split(",")]
    out = []
    for p in parts:
        try:
            n = float(p)
            out.append(f"{int(n):,}" if n.is_integer() and "." not in p else p)
        except ValueError:
            out.append(p)
    return " / ".join(out)


def render(cfg: dict[str, str], source: str) -> str:
    lines = [
        "# 현재 수치표",
        "",
        f"> 이 문서는 `game_config`에서 자동으로 만든다 ({source}). 손으로 고치지 말고 "
        "`python -m aimanager.corpus.export_config`를 다시 돌린다.",
        "> 규칙 문서의 숫자와 다르면 이 표가 맞다.",
        "",
    ]
    groups: dict[str, list[str]] = {}
    for key, (group, label, unit, reading) in PUBLIC_KEYS.items():
        if key not in cfg:
            continue
        unit_text = f" ({unit})" if unit else ""
        reading_text = f" — {reading} 순서" if reading else ""
        groups.setdefault(group, []).append(f"| {label}{unit_text} | {_fmt(cfg[key])}{reading_text} |")
    for group, rows in groups.items():
        lines += [f"## {group}", "", "| 항목 | 값 |", "| --- | --- |", *rows, ""]
    return "\n".join(lines)


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--db", help="mysql://user:pass@host:port/db (default: replay migrations)")
    ap.add_argument("--out", type=Path, default=REPO_ROOT / "docs" / "ai-corpus" / "config.md")
    args = ap.parse_args()
    cfg = from_db(args.db) if args.db else from_migrations()
    missing = [k for k in PUBLIC_KEYS if k not in cfg]
    args.out.write_text(render(cfg, "운영 DB" if args.db else "마이그레이션 기준"), encoding="utf-8")
    print(f"wrote {args.out} ({len(PUBLIC_KEYS) - len(missing)} keys)" + (f", missing: {missing}" if missing else ""))


if __name__ == "__main__":
    main()
