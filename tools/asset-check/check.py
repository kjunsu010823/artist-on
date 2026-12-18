"""Lists the audio and video files the game expects and which are still missing.

The keys come from the server (migrations V20261213_1100, V20261218_1000): stems/<genre>/<order>/<session>_2
(only the skilled level since D-42 on 12/18), mix/<genre>/<order>, video/rnb/3. Unity loads them from Resources, so a key maps to
  src/game/Assets/_Project/Audio/Resources/Audio/<key>.(ogg|mp3|wav)
  src/game/Assets/_Project/Video/Resources/Video/<key>.mp4

  python tools/asset-check/check.py            summary, missing files and temporary ones
  python tools/asset-check/check.py --all      every key with its file
"""
import hashlib
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/game/Assets/_Project"
AUDIO = ROOT / "Audio/Resources/Audio"
VIDEO = ROOT / "Video/Resources/Video"
SESSIONS = {"ballad": ["vocal", "piano", "strings", "drum"], "rnb": ["vocal", "synth_pad", "bass", "drum"]}
TITLES = {("ballad", 1): "첫눈에", ("ballad", 2): "안녕 그대 안녕", ("ballad", 3): "그대 눈에 눈이 와요",
          ("rnb", 1): "얼어 죽어도 아이스", ("rnb", 2): "Just Right", ("rnb", 3): "불 꺼진 방"}


def expected():
    for genre, sessions in SESSIONS.items():
        for order in (1, 2, 3):
            song = TITLES[(genre, order)]
            for session in sessions:
                yield "스템", f"stems/{genre}/{order}/{session}_2", song, AUDIO, (".ogg", ".mp3", ".wav")
            yield "완성 믹스", f"mix/{genre}/{order}", song, AUDIO, (".ogg", ".mp3", ".wav")
    yield "보상 영상", "video/rnb/3", "불 꺼진 방", VIDEO, (".mp4",)


def placeholders():
    """Files made by make_placeholders.py that are still unchanged (path -> hash)."""
    listed = Path(__file__).parent / "placeholders.txt"
    if not listed.exists():
        return {}
    pairs = (line.rsplit(" ", 1) for line in listed.read_text(encoding="utf-8").splitlines() if line.strip())
    return {rel: digest for rel, digest in pairs}


def main():
    show_all = "--all" in sys.argv
    temp = placeholders()
    rows = []
    for kind, key, song, base, exts in expected():
        found = next((base / (key + e) for e in exts if (base / (key + e)).exists()), None)
        is_temp = bool(found) and temp.get(found.relative_to(ROOT).as_posix()) == hashlib.sha1(found.read_bytes()).hexdigest()
        rows.append((kind, key, song, found, is_temp))
    for kind in ("스템", "완성 믹스", "보상 영상"):
        part = [r for r in rows if r[0] == kind]
        real = sum(1 for r in part if r[3] and not r[4])
        print(f"{kind}: 진짜 {real}/{len(part)} · 임시 {sum(1 for r in part if r[4])}")
    print()
    for kind, key, song, found, is_temp in rows:
        if show_all or not found or is_temp:
            where = found.relative_to(ROOT).as_posix() if found else "없음"
            mark = "임시" if is_temp else ("OK " if found else "-- ")
            print(f"{mark} {key:<28} {song:<20} {where}")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
