"""Synthesizes temporary stems and short-song mixes so the game can be played before the real audio exists.

Every missing key from check.py gets a WAV at its place (22.05 kHz mono, 4 bars, loop-exact):
  stems/<genre>/<order>/<session>_2         the one stem level songs have (D-42, 12/18)
  mix/<genre>/<order>                       the four stems together, two loops (short songs only)
Real files are never touched. Generated files are listed with their hash in placeholders.txt, so check.py can
tell a placeholder from a real file. To use a real file, put it next to the placeholder with the same name
(.ogg/.mp3/.wav) and run this again: the placeholder is removed. Overwriting the placeholder .wav also works.

Short songs come as stems only. Once all four real stems of one are WAV files, its mix is their sum, rebuilt
whenever a stem changes (mixes.txt keeps the stem hashes). A real mix file put in place by hand is left alone.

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
MIXES = Path(__file__).parent / "mixes.txt"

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


def render(genre, order, session):
    bpm = GENRES[genre][0]
    beat = 60.0 / bpm
    length = int(round(16 * beat * RATE))  # 4 bars of 4/4, exact so the loop seam lines up
    out = [0.0] * length
    rng = random.Random(f"{genre}{order}{session}2")
    chords = song_chords(genre, order)

    def add_tone(start, dur, freq, amp, harmonics=1, attack=0.01, decay=None, vibrato=0.0):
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
        s0 = max(0, int(start * RATE))
        for i in range(int(dur * RATE)):
            j = (s0 + i) % length
            out[j] += amp * math.exp(-(i / RATE) / decay) * rng.uniform(-1, 1)

    for bar, chord in enumerate(chords):
        t0 = bar * 4 * beat
        if session == "vocal":
            line = [chord[2] + 12, chord[1] + 12, chord[0] + 12, chord[1] + 12]
            for k in range(4):
                add_tone(t0 + k * beat, beat * 0.95, hz(line[k]), 0.32, harmonics=2,
                         attack=0.06, vibrato=0.006)
        elif session == "piano":
            hits = [0, 1, 2, 3, 3.5]
            for k in hits:
                for note in chord:
                    add_tone(t0 + k * beat, beat * 1.5, hz(note), 0.14, harmonics=3, attack=0.003, decay=0.45)
        elif session in ("strings", "synth_pad"):
            detune = 0.0 if session == "strings" else 0.004
            for note in chord:
                add_tone(t0, 4 * beat, hz(note), 0.11, harmonics=4 if session == "strings" else 1,
                         attack=0.4 if session == "strings" else 0.6, vibrato=0.003)
                if detune:
                    add_tone(t0, 4 * beat, hz(note) * (1 + detune), 0.08, attack=0.6)
        elif session == "bass":
            hits = [0, 0.5, 1.5, 2, 3, 3.5]
            for k in hits:
                add_tone(t0 + k * beat, beat * 0.45, hz(chord[0] - 24), 0.45, harmonics=2, attack=0.005, decay=0.25)
        elif session == "drum":
            for k in range(4):
                if k in (0, 2):
                    add_tone(t0 + k * beat, 0.25, 55, 0.7, attack=0.002, decay=0.08)      # kick
                if k in (1, 3):
                    add_noise(t0 + k * beat, 0.2, 0.35, 0.05)                              # snare
                for half in (0, 0.5):
                    add_noise(t0 + (k + half) * beat, 0.05, 0.1, 0.012)                   # hi-hat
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


def read_wav(path):
    """(rate, channels, frames as lists of floats per channel) for a 16- or 24-bit PCM WAV."""
    with wave.open(str(path), "rb") as w:
        rate, channels, width, raw = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.readframes(w.getnframes())
    if width == 2:
        values = array.array("h", raw)
        scale = 32768.0
    elif width == 3:
        values = [int.from_bytes(raw[i:i + 3], "little", signed=True) for i in range(0, len(raw), 3)]
        scale = 8388608.0
    else:
        raise ValueError(f"{path.name}: {width * 8}-bit WAV, use 16 or 24-bit")
    return rate, channels, [[v / scale for v in values[c::channels]] for c in range(channels)]


def mix_stems(paths, target):
    """Sums the stems as they are (split stems add back up to the song) and only lowers the level if it clips."""
    tracks = [read_wav(p) for p in paths]
    rates = {t[0] for t in tracks}
    if len(rates) != 1:
        raise ValueError("stems differ in sample rate: " + ", ".join(f"{p.name} {t[0]}" for p, t in zip(paths, tracks)))
    channels = max(t[1] for t in tracks)
    length = max(len(t[2][0]) for t in tracks)
    out = [[0.0] * length for _ in range(channels)]
    for _, count, data in tracks:
        for c in range(channels):
            source = data[c if c < count else 0]
            column = out[c]
            for i, v in enumerate(source):
                column[i] += v
    peak = max(max(abs(v) for v in column) for column in out)
    gain = 0.98 / peak if peak > 0.98 else 1.0
    frames = array.array("h", (max(-32767, min(32767, int(out[c][i] * gain * 32767)))
                               for i in range(length) for c in range(channels)))
    with wave.open(str(target), "wb") as w:
        w.setnchannels(channels)
        w.setsampwidth(2)
        w.setframerate(rates.pop())
        w.writeframes(frames.tobytes())


def mix_real_stems(recorded):
    """Short songs: once all four stems are real WAVs, the mix is their sum (in place of a placeholder or older sum)."""
    built = {}
    if MIXES.exists():
        for line in MIXES.read_text(encoding="utf-8").splitlines():
            if line.strip():
                rel, digest = line.rsplit(" ", 1)
                built[rel] = digest
    made = 0
    for genre, sessions in SESSIONS.items():
        for order in (1, 2):
            stems = [AUDIO / f"stems/{genre}/{order}/{s}_2.wav" for s in sessions]
            if not all(p.exists() and recorded.get(p.relative_to(ROOT).as_posix()) != sha1(p) for p in stems):
                continue                       # some stem still a placeholder, or not a WAV
            target = AUDIO / f"mix/{genre}/{order}.wav"
            rel = target.relative_to(ROOT).as_posix()
            others = [target.with_suffix(e) for e in (".ogg", ".mp3") if target.with_suffix(e).exists()]
            ours = target.exists() and (recorded.get(rel) == sha1(target) or built.get(rel, "").startswith(sha1(target)))
            if others and ours:
                # A real mix was put in by hand: drop the sum so Resources.Load is not ambiguous.
                target.unlink()
                Path(str(target) + ".meta").unlink(missing_ok=True)
                built.pop(rel, None)
                print("removed stem sum", rel)
            if others or (target.exists() and not ours):
                continue                       # a real mix was put in by hand
            digest = hashlib.sha1("".join(sha1(p) for p in stems).encode()).hexdigest()
            if target.exists() and built.get(rel) == sha1(target) + ":" + digest:
                continue                       # already the sum of these stems
            mix_stems(stems, target)
            recorded.pop(rel, None)
            built[rel] = sha1(target) + ":" + digest
            made += 1
            print("mixed", rel, "from", ", ".join(p.name for p in stems))
    if built or MIXES.exists():
        MIXES.write_text("".join(f"{rel} {digest}\n" for rel, digest in sorted(built.items())), encoding="utf-8")
    return made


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
            genre, order, session = parts[1], int(parts[2]), parts[3].rsplit("_", 1)[0]
            write_wav(target, render(genre, order, session))
        else:
            genre, order = parts[1], int(parts[2])
            stems = [render(genre, order, s) for s in SESSIONS[genre]]
            mixed = [sum(v) / len(stems) for v in zip(*stems)]
            peak = max(1e-9, max(abs(v) for v in mixed))
            write_wav(target, [v * 0.8 / peak for v in mixed], loops=2)
        recorded[rel] = sha1(target)
        made += 1
        print("made", rel)
    mixed = mix_real_stems(recorded)
    for folder in sorted({p.parent for p in AUDIO.rglob("*.wav")} | {AUDIO}):
        f = folder
        while f != ROOT and f.is_relative_to(ROOT):
            ensure_meta(f, folder=True)
            f = f.parent
    for wav in AUDIO.rglob("*.wav"):
        ensure_meta(wav)
    LIST.write_text("".join(f"{rel} {digest}\n" for rel, digest in sorted(recorded.items())), encoding="utf-8")
    print(f"{made} placeholder files written, {mixed} mixes summed from stems, {len(recorded)} placeholders listed in {LIST.name}")


if __name__ == "__main__":
    main()
