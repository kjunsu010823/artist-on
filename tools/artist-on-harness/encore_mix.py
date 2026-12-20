"""Build and check the six-second TakeLive editor soundtrack. Requires NumPy and FFmpeg."""
import argparse
import csv
import json
from pathlib import Path
import subprocess
import wave

import numpy as np

RATE = 48000
START = RATE * 9 // 10
LENGTH = 4 * RATE
END = START + LENGTH
TOTAL = 6 * RATE
FADE = RATE * 80 // 1000
GAIN = 0.48
SOURCE = "encore-sources.json"
RESULT = "mix-check.json"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def manifest(run):
    with (run / "screens/encore.csv").open(encoding="utf-8-sig", newline="") as f:
        reader = csv.DictReader(f)
        records = list(reader)
        require(reader.fieldnames == ["track", "left", "right", "offset"] and
                len(records) == 1 and None not in records[0], "Expected one track,left,right,offset row")
    row = records[0]
    track, offset = int(row["track"]), int(row["offset"])
    require(1 <= track <= 6 and offset >= 0, "Invalid track or offset")
    genre = "ballad" if track <= 3 else "rnb"
    parts = ("vocal", "drum", "piano", "strings") if track <= 3 else ("vocal", "drum", "synth_pad", "bass")
    valid = {f"stems/{genre}/{1+(track-1)%3}/{part}_2" for part in parts}
    require(row["left"] != row["right"] and {row["left"], row["right"]} <= valid,
            "Choose different parts from the specified track")
    return row


def decode(path, start, length):
    # Resample the uninterrupted source, then select exact 48 kHz frames.
    # Copy mono stems to both channels without an implicit -3 dB downmix gain.
    filters = []
    if path.suffix.lower() == ".wav":
        with wave.open(str(path), "rb") as wav:
            if wav.getnchannels() == 1:
                filters.append("pan=stereo|c0=c0|c1=c0")
    filters.extend([f"aresample={RATE}", f"atrim=start_sample={start}:end_sample={start+length}"])
    pcm = subprocess.check_output([
        "ffmpeg", "-nostdin", "-v", "error", "-xerror", "-i", str(path), "-map", "0:a:0",
        "-af", ",".join(filters), "-ac", "2", "-f", "f32le", "pipe:1"
    ])
    x = np.frombuffer(pcm, dtype="<f4").astype(np.float64).reshape(-1, 2)
    require(len(x) == length and np.isfinite(x).all(), f"Short or invalid audio in {path.name}")
    return x


def compose(root, row):
    bgm = decode(root / "bgm_default_theme.ogg", 60 * RATE, TOTAL - LENGTH)
    envelope = np.ones((LENGTH, 1))
    envelope[:FADE, 0] = np.linspace(0, 1, FADE)
    envelope[-FADE:] = envelope[:FADE][::-1]
    a, b = [decode(root / (row[key] + ".wav"), int(row["offset"]) * RATE, LENGTH) * envelope
            for key in ("left", "right")]
    require(min(rms(a), rms(b)) > 0.0001, "Silent performance part")
    mix = np.concatenate([bgm[:START], GAIN * (a + b), bgm[START:]])
    require(np.max(np.abs(mix)) < 1, "Clipped soundtrack")
    return np.rint(mix * 32767).astype("<i2").tobytes(), a, b


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False, allow_nan=False) + "\n", encoding="utf-8")


def build(run, root):
    row = manifest(run)
    pcm, _, _ = compose(root, row)
    with wave.open(str(run / "encore.wav"), "wb") as wav:
        wav.setparams((2, 2, RATE, 0, "NONE", "not compressed"))
        wav.writeframes(pcm)
    write_json(run / SOURCE, {"audioRoot": str(root.resolve()), "row": row})
    print("BUILT", run / "encore.wav", "6.000 s stereo PCM, track", row["track"])


def media_times(path):
    data = json.loads(subprocess.check_output([
        "ffprobe", "-v", "error", "-show_entries", "stream=codec_type,duration,start_time,channels",
        "-of", "json", str(path)
    ]))
    timing = {}
    for kind in ("audio", "video"):
        streams = [x for x in data["streams"] if x["codec_type"] == kind]
        require(len(streams) == 1, f"Expected one {kind} stream")
        stream = streams[0]
        start, seconds = float(stream["start_time"]), float(stream["duration"])
        require(abs(start) <= 0.002 and abs(seconds - 6) <= 0.025, f"Wrong {kind} timing")
        if kind == "audio":
            require(stream["channels"] == 2, "TakeLive must have stereo sound")
        timing[kind] = {"start_s": start, "duration_s": seconds}
    return timing


def rms(x):
    return float(np.sqrt(np.mean(x*x)))


def correlation(x, y):
    return float(np.mean(x*y)) / max(rms(x) * rms(y), 1e-15)


def lag_frames(reference, actual):
    # Maximum correlation within +/- 100 ms, across both channels.
    n = 1 << (2 * len(reference) - 1).bit_length()
    cross = np.fft.rfft(actual, n, axis=0) * np.fft.rfft(reference, n, axis=0).conj()
    peaks = np.fft.irfft(cross.sum(axis=1), n)
    offsets = np.arange(-RATE // 10, RATE // 10 + 1)
    return int(offsets[peaks[offsets].argmax()])


def verify(run):
    row = manifest(run)
    src = json.loads((run / SOURCE).read_text(encoding="utf-8"))
    require(row == src["row"], "The capture manifest changed after building")
    encoded, a, b = compose(Path(src["audioRoot"]), row)
    with wave.open(str(run / "encore.wav"), "rb") as wav:
        require(wav.getparams()[:4] == (2, 2, RATE, TOTAL), "Unexpected WAV format or frame count")
        raw = wav.readframes(TOTAL)
    require(raw == encoded, "WAV differs from source stems, fades, offset or BGM")
    path = run / "TakeLive.mp4"
    timing = media_times(path)
    reference = np.frombuffer(raw, "<i2").reshape(-1, 2).astype(np.float64) / 32768
    decoded = decode(path, 0, TOTAL)
    live = decoded[START:END]
    lag = lag_frames(reference[START:END], live)
    require(abs(lag) <= RATE // 1000, f"Performance shifted by {lag} frames")
    sections = {}
    for label, segment in (("before", slice(0, START)), ("duet", slice(START, END)), ("after", slice(END, TOTAL))):
        x, y = reference[segment], decoded[segment]
        corr, ratio = correlation(x, y), rms(y) / max(rms(x), 1e-15)
        require(corr >= 0.97 and 0.88 <= ratio <= 1.12, f"{label} correlation={corr:.4f} level={ratio:.4f}")
        sections[label] = {"correlation": corr, "rms_ratio": ratio}

    # Solve the two contributions independently. A loud singer must not mask a missing instrument.
    gains, _, rank, _ = np.linalg.lstsq(
        np.column_stack([a.ravel(), b.ravel()]), live.ravel(), rcond=None)
    require(rank == 2, "Indistinguishable parts")
    parts = {}
    for index, key in enumerate(("left", "right")):
        own, other = (a, b) if index == 0 else (b, a)
        corr = correlation(own, live - gains[1-index] * other)
        gain = float(gains[index])
        require(abs(gain-GAIN) <= 0.06 and corr >= 0.86,
                f"{key} gain={gain:.4f} residual correlation={corr:.4f}")
        parts[key] = {"source": row[key], "gain": gain, "residual_correlation": corr}
    result = {"pass": True, "track": int(row["track"]), "offset_s": int(row["offset"]),
              "timing": timing, "wav_matches_sources": True, "sample_rate": RATE,
              "duet_s": [START / RATE, END / RATE], "fade_ms": 1000 * FADE / RATE,
              "lag_frames": lag, "sections": sections, "parts": parts}
    write_json(run / RESULT, result)
    print(f"MIX PASS track={row['track']} lag={lag} samples duet={sections['duet']['correlation']:.5f}"
          f" gains={gains[0]:.4f},{gains[1]:.4f}")


def main():
    p = argparse.ArgumentParser(description=__doc__)
    commands = p.add_subparsers(dest="mode", required=True)
    make = commands.add_parser("build")
    make.add_argument("run", type=Path)
    make.add_argument("audioRoot", type=Path)
    commands.add_parser("verify").add_argument("run", type=Path)
    args = p.parse_args()
    try:
        (args.run / RESULT).unlink(missing_ok=True)
        if args.mode == "build":
            build(args.run, args.audioRoot)
        else:
            verify(args.run)
    except (OSError, ValueError, KeyError, TypeError, wave.Error, EOFError,
            subprocess.CalledProcessError, np.linalg.LinAlgError) as error:
        p.exit(1, f"ENCORE MIX FAIL {error}\n")


if __name__ == "__main__":
    main()
