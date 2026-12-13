"""Synthesizes temporary stems and short-song mixes so the game can be played before the real audio exists.

Every missing key from check.py gets a WAV at its place (22.05 kHz mono, 4 bars, loop-exact):
  stems/<genre>/<order>/<session>_<level>   level 1 = rough (fewer notes, loose timing), level 2 = skilled
  mix/<genre>/<order>                       the four skilled stems together, two loops (short songs only)
Real files are never touched. Generated files are listed with their hash in placeholders.txt, so check.py can
tell a placeholder from a real file. To use a real file, put it next to the placeholder with the same name
(.ogg/.mp3/.wav) and run this again: the placeholder is removed. Overwriting the placeholder .wav also works.

  python tools/asset-check/make_placeholders.py
"""
import array
import hashlib
import math
import random
import sys
import uuid
import wave
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
from check import AUDIO, ROOT, SESSIONS, expected  # noqa: E402

RATE = 22050
LIST = Path(__file__).parent / "placeholders.txt"

# genre -> (bpm, four chords as MIDI note lists). 발라드 E♭ major I-V-vi-IV, R&B F minor i-VI-III-VII.
GENRES = {
    "ballad": (72, [[63, 67, 70], [58, 62, 65], [60, 63, 67], [56, 60, 63]]),
    "rnb": (90, [[65, 68, 72], [61, 65, 68], [56, 60, 63], [63, 67, 70]]),
}


def hz(note):
    return 440.0 * 2 ** ((note - 69) / 12)


def song_chords(genre, order):
    """Each song of a genre rotates the progression so the three songs sound different."""
    chords = GENRES[genre][1]
    shift = (order - 1) % len(chords)
    return chords[shift:] + chords[:shift]


def render(genre, order, session, level):
    bpm = GENRES[genre][0]
    beat = 60.0 / bpm
    length = int(round(16 * beat * RATE))  # 4 bars of 4/4, exact so the loop seam lines up
    out = [0.0] * length
    rng = random.Random(f"{genre}{order}{session}{level}")
    chords = song_chords(genre, order)
    rough = level == 1

    def add_tone(start, dur, freq, amp, harmonics=1, attack=0.01, decay=None, vibrato=0.0):
        if rough:
            start += rng.uniform(-0.035, 0.035)      # loose timing
            freq *= 2 ** (rng.uniform(-18, 18) / 1200)  # slightly out of tune
        s0 = max(0, int(start * RATE))
        n = int(dur * RATE)
        for i in range(n):
            j = s0 + i
            if j >= length:
                j -= length                            # wrap around so the loop stays seamless
            t = i / RATE
            env = min(1.0, t / attack) if attack > 0 else 1.0
            env *= math.exp(-t / decay) if decay else max(0.0, 1 - t / dur) ** 0.3
            f = freq * (1 + vibrato * math.sin(2 * math.pi * 5.5 * t))
            v = 0.0
            for h in range(1, harmonics + 1):
                v += math.sin(2 * math.pi * f * h * t) / h
            out[j] += amp * env * v

    def add_noise(start, dur, amp, decay):
        if rough:
            start += rng.uniform(-0.03, 0.03)
        s0 = max(0, int(start * RATE))
        for i in range(int(dur * RATE)):
            j = (s0 + i) % length
            out[j] += amp * math.exp(-(i / RATE) / decay) * rng.uniform(-1, 1)

    for bar, chord in enumerate(chords):
        t0 = bar * 4 * beat
        if session == "vocal":
            line = [chord[2] + 12, chord[1] + 12, chord[0] + 12, chord[1] + 12]
            steps = range(0, 4, 2) if rough else range(4)
            for k in steps:
                add_tone(t0 + k * beat, beat * (2 if rough else 0.95), hz(line[k]), 0.32, harmonics=2,
                         attack=0.06, vibrato=0.006)
        elif session == "piano":
            hits = [0, 2] if rough else [0, 1, 2, 3, 3.5]
            for k in hits:
                for note in chord:
                    add_tone(t0 + k * beat, beat * 1.5, hz(note), 0.14, harmonics=3, attack=0.003, decay=0.45)
        elif session in ("strings", "synth_pad"):
            detune = 0.0 if session == "strings" else 0.004
            for note in chord:
                add_tone(t0, 4 * beat, hz(note), 0.11, harmonics=4 if session == "strings" else 1,
                         attack=0.4 if session == "strings" else 0.6, vibrato=0.003)
                if detune and not rough:
                    add_tone(t0, 4 * beat, hz(note) * (1 + detune), 0.08, attack=0.6)
        elif session == "bass":
            hits = [0, 2] if rough else [0, 0.5, 1.5, 2, 3, 3.5]
            for k in hits:
                add_tone(t0 + k * beat, beat * 0.45, hz(chord[0] - 24), 0.45, harmonics=2, attack=0.005, decay=0.25)
        elif session == "drum":
            for k in range(4):
                if k in (0, 2):
                    add_tone(t0 + k * beat, 0.25, 55, 0.7, attack=0.002, decay=0.08)      # kick
                if k in (1, 3):
                    add_noise(t0 + k * beat, 0.2, 0.35, 0.05)                              # snare
                if not rough:
                    for half in (0, 0.5):
                        add_noise(t0 + (k + half) * beat, 0.05, 0.1, 0.012)               # hi-hat
    peak = max(1e-9, max(abs(v) for v in out))
    gain = 0.8 / peak
    return [v * gain for v in out]


def write_wav(path, samples, loops=1):
    path.parent.mkdir(parents=True, exist_ok=True)
    data = array.array("h", (max(-32767, min(32767, int(v * 32767))) for v in samples * loops))
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(data.tobytes())


def ensure_meta(path, folder=False):
    """Unity asset GUIDs must stay stable, so a .meta is only created once."""
    meta = Path(str(path) + ".meta")
    if meta.exists():
        return
    if folder:
        meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nfolderAsset: yes\nDefaultImporter:\n"
                        "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
                        encoding="utf-8", newline="\n")
    else:
        meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n", encoding="utf-8", newline="\n")


def sha1(path):
    return hashlib.sha1(path.read_bytes()).hexdigest()


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    recorded = {}
    if LIST.exists():
        for line in LIST.read_text(encoding="utf-8").splitlines():
            if line.strip():
                rel, digest = line.rsplit(" ", 1)
                recorded[rel] = digest
    made = 0
    for kind, key, song, base, exts in expected():
        if base != AUDIO:
            continue
        target = AUDIO / (key + ".wav")
        rel = target.relative_to(ROOT).as_posix()
        real = [base / (key + e) for e in exts if (base / (key + e)).exists()
                and not (e == ".wav" and recorded.get(rel) == sha1(base / (key + e)))]
        if real:
            # A real file took this place: remove the leftover placeholder so Resources.Load is not ambiguous.
            if target.exists() and recorded.get(rel) == sha1(target):
                target.unlink()
                Path(str(target) + ".meta").unlink(missing_ok=True)
                print("removed placeholder", rel)
            recorded.pop(rel, None)
            continue
        if target.exists() and recorded.get(rel) == sha1(target):
            continue                           # placeholder already there
        parts = key.split("/")
        if parts[0] == "stems":
            genre, order, (session, level) = parts[1], int(parts[2]), parts[3].rsplit("_", 1)
            write_wav(target, render(genre, order, session, int(level)))
        else:
            genre, order = parts[1], int(parts[2])
            stems = [render(genre, order, s, 2) for s in SESSIONS[genre]]
            mixed = [sum(v) / len(stems) for v in zip(*stems)]
            peak = max(1e-9, max(abs(v) for v in mixed))
            write_wav(target, [v * 0.8 / peak for v in mixed], loops=2)
        recorded[rel] = sha1(target)
        made += 1
        print("made", rel)
    for folder in sorted({p.parent for p in AUDIO.rglob("*.wav")} | {AUDIO}):
        f = folder
        while f != ROOT and f.is_relative_to(ROOT):
            ensure_meta(f, folder=True)
            f = f.parent
    for wav in AUDIO.rglob("*.wav"):
        ensure_meta(wav)
    LIST.write_text("".join(f"{rel} {digest}\n" for rel, digest in sorted(recorded.items())), encoding="utf-8")
    print(f"{made} placeholder files written, {len(recorded)} placeholders listed in {LIST.name}")


if __name__ == "__main__":
    main()
