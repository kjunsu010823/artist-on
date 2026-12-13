"""Lists the audio and video files the game expects and which are still missing.

The keys come from the server (migration V20261213_1100): stems/<genre>/<order>/<session>_<level>,
mix/<genre>/<order>, video/rnb/3. Unity loads them from Resources, so a key maps to
  src/game/Assets/_Project/Audio/Resources/Audio/<key>.(ogg|mp3|wav)
  src/game/Assets/_Project/Video/Resources/Video/<key>.mp4

  python tools/asset-check/check.py            summary and the missing list
  python tools/asset-check/check.py --all      every key with its file
"""
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "src/game/Assets/_Project"
AUDIO = ROOT / "Audio/Resources/Audio"
VIDEO = ROOT / "Video/Resources/Video"
SESSIONS = {"ballad": ["vocal", "piano", "strings", "drum"], "rnb": ["vocal", "synth_pad", "bass", "drum"]}
TITLES = {("ballad", 3): "그대 눈에 눈이 와요", ("rnb", 3): "불 꺼진 방"}


def expected():
    for genre, sessions in SESSIONS.items():
        for order in (1, 2, 3):
            song = TITLES.get((genre, order), f"{genre} 짧은 곡 {order} (가제)")
            for session in sessions:
                for level in (1, 2):
                    yield "스템", f"stems/{genre}/{order}/{session}_{level}", song, AUDIO, (".ogg", ".mp3", ".wav")
            yield "완성 믹스", f"mix/{genre}/{order}", song, AUDIO, (".ogg", ".mp3", ".wav")
    yield "보상 영상", "video/rnb/3", "불 꺼진 방", VIDEO, (".mp4",)


def main():
    show_all = "--all" in sys.argv
    rows = []
    for kind, key, song, base, exts in expected():
        found = next((base / (key + e) for e in exts if (base / (key + e)).exists()), None)
        rows.append((kind, key, song, found))
    for kind in ("스템", "완성 믹스", "보상 영상"):
        part = [r for r in rows if r[0] == kind]
        print(f"{kind}: {sum(1 for r in part if r[3])}/{len(part)}")
    print()
    for kind, key, song, found in rows:
        if show_all or not found:
            where = found.relative_to(ROOT).as_posix() if found else "없음"
            print(f"{'OK ' if found else '-- '}{key:<28} {song:<20} {where}")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
