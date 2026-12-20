"""The ARTIST ON rule documents are rewritten by hand from the game code (ai-manager.md 15.5).

This test reads the constants straight from the C# sources and checks that every number the players will be told
is still in the documents. If the game code changes a number, this test fails until the document is updated.
Skipped where the Unity sources are not present (the AI service image ships only src/ai).
"""

from __future__ import annotations

import re

import pytest

from aimanager.settings import REPO_ROOT

from conftest import CORPUS

SRC = REPO_ROOT / "src" / "game" / "Assets" / "_Project" / "ArtistOn"
DOCS = CORPUS / "artiston"

pytestmark = pytest.mark.skipif(not SRC.is_dir(), reason="ARTIST ON sources not present")


def code(rel: str) -> str:
    return (SRC / rel).read_text(encoding="utf-8")


def doc(name: str) -> str:
    return (DOCS / name).read_text(encoding="utf-8")


def array(src: str, name: str) -> list[int]:
    """`name = {1,2,3}` or `name => new long[]{1,2,3}[rank]` -> [1, 2, 3]."""
    m = re.search(rf"\b{name}\b\s*(?:=>|=)\s*(?:new\s+\w+\[\]\s*)?\{{([^}}]*)\}}", src)
    assert m, f"{name} not found"
    return [int(x.strip().rstrip("L")) for x in m.group(1).split(",") if x.strip()]


def written(text: str, n: int) -> bool:
    """A number as the documents write it: 13,162 · 120,000원 · 32억 원 (whole hundred-millions)."""
    if f"{n:,}" in text:
        return True
    return n >= 10**8 and n % 10**8 == 0 and f"{n // 10**8}억" in text


def assert_all_written(text: str, numbers: list[int], what: str) -> None:
    assert len(numbers) >= 3, f"{what}: extracted only {numbers} from the code"
    missing = [n for n in numbers if n and not written(text, n)]
    assert not missing, f"{what}: {missing} not in the document"


def test_unlock_thresholds():
    src = code("Music/MusicState.cs")
    text = doc("rules-music.md")
    assert_all_written(text, array(src, "RequiredScore"), "required score")
    assert_all_written(text, array(src, "RequiredIndex"), "required release index")


def test_part_points_and_recording_multipliers():
    text = doc("rules-music.md")
    # MR !66 moved the table from AlbumPlayer.Points to Agency.PartPoints.
    assert_all_written(text, array(code("Simulation/Agency.cs"), "PartPoints"), "part points")
    fee = re.search(r"RecordingFee\(double cuts,int count\)\s*=>\s*([^;]+);", code("Simulation/Agency.cs")).group(1)
    assert_all_written(text, [int(x) for x in re.findall(r"\?(\d+)", fee) + re.findall(r":(\d+)\)", fee)],
                       "recording multipliers")


def test_session_rank_and_grade_thresholds():
    src = code("Simulation/Agency.cs")
    text = doc("rules-members.md")
    skill = re.search(r"public int Skill\(int s\) => ([^;]+);", src).group(1)
    rank = re.search(r"public int Rank => ([^;]+);", src).group(1)
    assert_all_written(text, [int(x) for x in re.findall(r">= ?(\d+)", skill)], "session rank xp")
    assert_all_written(text, [int(x) for x in re.findall(r">= ?(\d+)", rank)], "member grade score")


def test_tuition_is_half_the_table():
    tuition = array(code("Simulation/Agency.cs"), "Tuition")
    assert_all_written(doc("rules-members.md"), [t // 2 for t in tuition], "training fee per 30 s")


def test_rest_and_release_bonuses():
    """MR !66: continuous recovery, bonds, duet / full-session / first-unlock bonuses."""
    rest = re.search(r"FullRestSeconds\(int level\) => ([^;]+);", code("Simulation/Recovery.cs")).group(1)
    seconds = sorted(int(x) for x in re.findall(r"\b(\d+)\b", rest) if int(x) >= 60)
    assert seconds == [60, 120, 240], seconds
    for name in ("rules-agency.md", "rules-members.md"):
        assert "4분" in doc(name) and "2분" in doc(name) and "1분" in doc(name), name

    bonds = code("Simulation/MemberBonds.cs")
    familiar = int(re.search(r"Familiar=(\d+)", bonds).group(1))
    close = int(re.search(r"Close=(\d+)", bonds).group(1))
    members = doc("rules-members.md")
    assert f"{familiar}점" in members and f"{close}점" in members

    band = code("Simulation/BandRelease.cs")
    music = doc("rules-music.md")
    for name in ("BandPercent", "NewSongPercent", "MaxTeamPercent"):
        value = int(re.search(rf"\b{name}=(\d+)", band).group(1))
        assert f"{value}%" in music, name
    assert "Premium(long net,int tier) => Math.Max(0,net)*tier/10" in code("Simulation/DuetRelease.cs")


def test_agency_costs():
    src = code("Simulation/Agency.cs")
    text = doc("rules-agency.md")
    assert_all_written(text, array(src, "Permit")[:3], "promotion cost")
    assert_all_written(text, array(src, "LoanLimit"), "loan limit")
    for name in ("Salary", "Rent", "Maintenance"):
        assert_all_written(text, array(src, name), name)
    room = re.search(r"public long RoomCost\(int i\)(.*?)\n        \}", src, re.S).group(1)
    tables = re.findall(r"\{([\dL,]+)\}", room)
    assert len(tables) == 2
    for t in tables:
        assert_all_written(text, [int(x.rstrip("L")) for x in t.split(",")], "room upgrade cost")
    staff = re.search(r"StaffCost\(int from\) => from switch \{([^}]*)\}", src).group(1)
    assert_all_written(text, [int(x) for x in re.findall(r"=>(\d+)", staff)], "staff cost")


def test_scouting_costs():
    src = code("Talent/Scouting.cs")
    text = doc("rules-scout.md")
    search = int(re.search(r"SearchFee => (\d+)L << \(rank\*3\)", src).group(1))
    signing = int(re.search(r"Signing => (\d+)L << \(rank\*3\)", src).group(1))
    assert_all_written(text, [search << (3 * r) for r in range(4)], "search fee")
    assert_all_written(text, [signing << (3 * r) for r in range(4)], "signing fee")
    start = int(re.search(r"StartingBid=(\d+)", src).group(1))
    step = int(re.search(r"Increment=(\d+)", src).group(1))
    assert written(text, start)
    assert f"{step // 10**8}억" in text


def test_snapshot_word_lists_match_the_game():
    """The snapshot accepts only these words (tools/snapshot.py). They must be the game's own names."""
    from aimanager.tools import snapshot as snap

    src = code("Simulation/Agency.cs")

    def words(name: str) -> tuple[str, ...]:
        m = re.search(rf"\b{name}\s*=\s*\{{([^}}]*)\}}", src)
        return tuple(x.strip().strip('"') for x in m.group(1).split(","))

    assert words("Names") == snap.MEMBERS
    assert words("Sessions") == snap.SESSIONS
    assert words("Skills") == snap.SKILLS
    assert words("Rooms") == snap.ROOMS
    assert words("Staff") == snap.STAFF
    music = doc("rules-music.md")
    assert all(s in music for s in snap.SONGS)
