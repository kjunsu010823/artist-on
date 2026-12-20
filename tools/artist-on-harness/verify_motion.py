"""Check a completed Review.ps1 -Motion run against its immediately preceding run."""
import argparse
import csv
import json
from pathlib import Path
import subprocess
import sys
import hashlib
from fractions import Fraction
from PIL import Image, ImageChops


def require(ok, reason):
    if not ok:
        raise RuntimeError(reason)


def sample(path, fps=None):
    cmd = ["ffprobe", "-v", "error", "-show_streams", "-of", "json", str(path)]
    streams = json.loads(subprocess.check_output(cmd))["streams"]
    if fps is None:
        fps = 8 if path.stem.startswith("Focus") else 10 if path.stem.startswith(("City","Take")) else 20
    require(len(streams) == 2 and streams[0]["codec_name"] == "h264" and
            streams[1]["codec_name"] == "aac" and abs(float(streams[1]["duration"])-6) < .03, path)
    pcm = subprocess.check_output(["ffmpeg", "-nostdin", "-v", "error", "-xerror", "-i",
        str(path), "-map", "0:a:0", "-ac", "1", "-ar", "44100", "-f", "s16le", "-"])
    require(len(pcm) >= 44100*6*2 and max(pcm[1::2]) > 0, f"Missing audio in {path}")
    video = streams[0]
    require((video["width"], video["height"]) == (1460, 720), path)
    require(Fraction(video["avg_frame_rate"]) == fps, path)
    require(abs(float(video["duration"]) - 6) < .001, path)
    # Ignore the focus controls. Decoded luma changes away from compression noise
    # are evidence of activity, not a device frame rate or an animation score.
    cmd = ["ffmpeg", "-nostdin", "-v", "error", "-xerror", "-i", str(path),
           "-vf", "crop=1460:512:0:104,scale=730:256", "-pix_fmt", "gray", "-f", "rawvideo", "-"]
    data = subprocess.check_output(cmd)
    size = 730 * 256
    require(len(data) == size * 6 * fps, f"Incomplete video {path}")
    frames = [Image.frombytes("L", (730, 256), data[k:k+size]) for k in range(0, len(data), size)]
    return frames, hashlib.sha256(pcm).hexdigest()


def moved(a, b):
    return sum(ImageChops.difference(a, b).histogram()[14:]) >= 30


def verify(before, after):
    def stable(root):
        with (root/"screens"/"states.csv").open(encoding="utf-8-sig") as f:
            rows=list(csv.DictReader(f))
        require(len(rows)==174 and len({r["image"] for r in rows})==174, "Missing scene")
        return [r for r in rows if not r["image"].startswith(("Take","Pair","Lineup","Letter","Fan","Release","Confirm","Requirements"))]
    require(stable(before)==stable(after),"Unrelated scene state changed")
    for key in ("transitions.csv",):
        require((before/"screens"/key).read_bytes() == (after/"screens"/key).read_bytes(), key)
    results = []
    for name in ("Practice", "AltBand", "FocusBand", "FocusAlt", "FocusRecording", "Focus",
                 "FocusOffice", "FocusLounge", "CityCycle", "CityRain", "CitySnow",
                 "FocusIntro", "FocusLift", "FocusEnd", "FocusTired",
                 "FocusBond", "FocusDuet", "FocusHaram", "FocusSage", "FocusPlum", "FocusNavy", "FocusBallad", "FocusRnb", "TakeDuet", "TakeLetter", "TakeLive"):
        (prev, old_audio), (curr, audio) = [sample(root / (name + ".mp4")) for root in (before, after)]
        if name=="TakeLive" and (after/"screens/encore.csv").exists():
            subprocess.run([sys.executable,str(Path(__file__).with_name("encore_mix.py")),"verify",str(after)],check=True)
            if (before/"screens/encore.csv").exists():
                require(old_audio == audio, "Unexpected change to concert audio")
            else:
                require(old_audio != audio, "Missing duet audio")
        else:
            require(old_audio == audio, f"Comparison audio differs in {name}")
        changes = sum(moved(a, b) for a, b in zip(prev, curr))
        frames = sum(moved(a, b) for a, b in zip(curr, curr[1:]))
        if name.startswith("Take"):
            require(frames>=1, f"Missing page change in {name}")
        elif not name.startswith("City"):
            require(frames >= len(curr) * .75, f"Check for frozen frames in {name}")
        for suffix, start in (("1460", (760,0)), ("720", (0,605)), ("Mini720", (0,260))):
            key = name + suffix + ".png"
            with Image.open(before/"screens"/key) as a, Image.open(after/"screens"/key) as b:
                delta = ImageChops.difference(a.convert("RGB"), b.convert("RGB"))
                if name.startswith(("City","Take")):
                    continue
                x, y = (0, a.height - 100) if name.startswith("Focus") else start
                require(not delta.crop((x, y, a.width, a.height)).getbbox(), f"Controls changed in {key}")
        results.append((name, len(curr), frames, changes))
    with (after/"motion.csv").open("w", newline="") as handle:
        out = csv.writer(handle)
        out.writerow(["scene", "frames", "moving_transitions", "different_from_baseline"])
        out.writerows(results)
    print("Checked", len(results), "pairs,", sum(row[1] for row in results), "frames per run")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    args = parser.parse_args()
    verify(args.before, args.after)
