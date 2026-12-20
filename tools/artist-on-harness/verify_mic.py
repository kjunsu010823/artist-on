"""Measure the lossless 20 Hz MicReview render. No source images are written.

python verify_mic.py LV2 [--mode legacy] [--before PRIOR/LV2] [--out report.json]
Requires NumPy and Pillow. Inputs: frames/000.png through 159.png.
poses.csv and empty.png are additionally checked if present. All output
coordinates are zero-based screen pixels from the upper left.
"""
import argparse
import csv
import json
import math
from pathlib import Path

import numpy as np
from PIL import Image


WIDTH, HEIGHT, LENGTH = 1460, 720, 160
STAND, REACH, HELD, RELEASE, REST = 34, 36, 58, 120, 137
VISIBLE = 12  # any nonzero RGB delta still fails the fixed-region checks
Y, X = np.ogrid[:HEIGHT, :WIDTH]
X = (X + .5) * 1672 / WIDTH
Y = 470.5 + (Y + .5 - HEIGHT / 2) * 1672 / WIDTH


def rect(left, top, right, bottom):
    return (X >= left) & (X < right) & (Y >= top) & (Y < bottom)


def weather():
    # RainCommon.cginc. Keep the glass dividers, gaps between drops, etc.
    # under test. A small epsilon covers shader float evaluation at the edge.
    w = X - 1236
    window = (w > 0) & (Y < 292 + .356*w) & (Y > 5 + .23*w)
    divider = np.minimum.reduce([abs(w-c) for c in (65, 124, 208, 343)])
    row = np.minimum(abs(Y-116-.253*w), abs(Y-221-.301*w))
    streak = (abs((.145*w + .0018*Y) % 1 - .5) <= .1251) & (np.minimum(row, divider) >= 5.999)
    beacon = ((X-1547)**2 + (Y-106)**2) * .105**2 <= 1.001
    return (window & (streak | beacon)) | rect(123, 711-1/.014, 167, 711)


def face():
    # haramFaceCoverage: an eye and the mouth cannot own the same pixel.
    u, v = X-480, Y-198
    split = v-131.5 + .6*(u-155)
    near = (u>116) & (u<158.5) & (v>np.maximum(101, 213-.8*u)) & (v<136) & (split<0)
    far = (u>165) & (u<187) & (v>91) & (v<120) & (u<184+.35*(v-101))
    lips = (u>154) & (u<180) & (v>124) & (v<148) & (split>0) & (u+v<320)
    return near | far, lips


def walker(f):
    # Same foot path, atlas cell extents and shadow as RainPractice.Walk.
    t = f / (20 * 2.14 * .79)
    u = t / .9 if t < .8 else 1-(1-t)**2/.36
    x = -165 + 784*u
    stride = (619-x)/184
    y = 657 + 32*u - math.sin(u*math.pi)*34 - 5*math.cos(math.pi*stride)**2
    scale = (.86 + .215*(y-514)/306) * 1.036
    cel = (1-round(2*stride)) % 4
    left = (-147, -126, -145, -123)[cel]
    right = left + (210 if cel%2 else 276)
    body = rect(x+scale*left-.01, y-491*scale-.01, x+scale*right+.01, y+12*scale+.01)
    shadow = ((X-x)/(102*scale))**2 + ((Y-y+3*scale)/(21*scale))**2 < 1.001
    return body | shadow


WEATHER = weather()
EYES, LIPS = face()
PX, PY = X-670, Y-356
ALONG = (PX*59 + PY*58)/(59**2+58**2)
ACROSS = abs(PX*58 - PY*59)/math.hypot(59, 58)
HANDLE = (ALONG>.27) & (ALONG<.7) & (ACROSS<4.5)
HEAD = PX**2 + PY**2 < 12**2
SHAFT = rect(693, 415, 703, 700)
MIC_SOLID = HEAD | SHAFT | HANDLE
OLD_ARM = rect(518, 356, 650, 544)
ARM = rect(518, 352, 724, 544) & ~HEAD & ~SHAFT
REGIONS = {
    "micHead": HEAD, "micHandle": HANDLE, "micShaft": SHAFT,
    "micBase": rect(649, 710, 754, 756), "eyes": EYES, "lips": LIPS,
    "hair": rect(468, 192, 704, 288), "face": rect(468, 288, 689, 352),
    "shoes": rect(480, 640, 700, 708), "legs": rect(480, 544, 700, 640),
    "arm": ARM, "torso": rect(468, 352, 694, 544),
}
NAMES = ["room"] + list(REGIONS)
LABELS = np.zeros((HEIGHT, WIDTH), dtype=np.uint8)
for index, region in reversed(list(enumerate(REGIONS.values(), 1))):
    LABELS[region] = index


def read(path):
    with Image.open(path) as img:
        if img.format != "PNG" or img.size != (WIDTH, HEIGHT) or img.mode != "RGB":
            raise ValueError(f"Expected {WIDTH}x{HEIGHT} RGB PNG at {path}")
        return np.asarray(img)


def frames(stage):
    files = [stage/"frames"/f"{f:03d}.png" for f in range(LENGTH)]
    if sorted((stage/"frames").glob("*.png")) != files:
        raise ValueError(f"Expected frames/000.png through frames/159.png at {stage}")
    return files


def poses(stage):
    path = stage/"poses.csv"
    if not path.exists():
        return None
    with path.open(encoding="utf-8-sig") as src:
        rows = [{key: float(v) for key, v in row.items()} for row in csv.DictReader(src)]
    if [row["frame"] for row in rows] != list(range(LENGTH)):
        raise ValueError(f"Missing or disordered frames in {path}")
    return rows


def delta(a, b):
    # Byte differences must be signed before taking abs.
    d = np.abs(np.subtract(a[..., 0], b[..., 0], dtype=np.int16))
    for c in (1, 2):
        np.maximum(d, np.abs(np.subtract(a[..., c], b[..., c], dtype=np.int16)), out=d)
    return d


def describe(d, mask, f, offset=(0, 0)):
    yy, xx = np.nonzero(mask & (d > 0))
    if not len(xx):
        return None
    v = d[yy, xx]
    k = np.argmax(v)
    x, y = int(xx[k]) + offset[0], int(yy[k]) + offset[1]
    regions, counts = np.unique(LABELS[yy+offset[1], xx+offset[0]], return_counts=True)
    return dict(frame=f, pixels=len(v), at12=int((v >= VISIBLE).sum()), max=int(v[k]),
                xy=[x, y], region=NAMES[LABELS[y, x]],
                byRegion={NAMES[r]: int(c) for r, c in zip(regions, counts)})


def phase(f):
    if f <= STAND:
        return "entrance"
    if REACH <= f <= HELD:
        return "reach"
    if HELD < f < RELEASE:
        return "held"
    if RELEASE <= f <= REST:
        return "release"
    return "rest"


def straight_edge(d, f, origin, threshold=VISIBLE):
    """Longest straight line of changing pixels next to an unmoving line."""
    best = dict(frame=f, length=0)
    for vertical, view in enumerate((d, d.T)):
        for side in (-1, 1):
            line = (view >= threshold) & (np.roll(view, side, axis=0) <= 2)
            line[0 if side == 1 else -1] = False
            edges = np.diff(np.pad(line.astype(np.int8), ((0, 0), (1, 1))), axis=1)
            rows, starts = np.nonzero(edges == 1)
            if not len(rows):
                continue
            sizes = np.nonzero(edges == -1)[1] - starts
            k = int(sizes.argmax())
            if sizes[k] <= best["length"]:
                continue
            i, j = int(starts[k]), int(rows[k])
            x, y = (j, i) if vertical else (i, j)
            best = dict(frame=f, length=int(sizes[k]), xy=[x+origin[0], y+origin[1]],
                        axis="y" if vertical else "x", max=int(view[j, i:i+sizes[k]].max()))
    return best


def islands(a, b, c, mask, f, origin, entrance=False):
    """Detect isolated flashes. Moving edges can have large A-B-A deltas too.

    Require either a nearly static surrounding patch, or an extreme center
    color unsupported by the local palette. Small bright details on a moving
    walking cel are measured only against the static-surround criterion.
    """
    ab, bc = delta(a, b), delta(b, c)
    excursion = np.minimum(ab, bc)
    y, x = np.nonzero(mask & (delta(a, c) <= 3) & (excursion >= VISIBLE))
    if not len(x):
        return None
    active = np.maximum(ab, bc) >= 4
    # Summed-area table for an 11x11 window around each candidate.
    table = np.pad(active, ((6, 5), (6, 5))).cumsum(0, dtype=np.int32).cumsum(1, dtype=np.int32)
    support = table[y+11, x+11]-table[y, x+11]-table[y+11, x]+table[y, x]
    sparse = support <= 9
    if not entrance:
        # One bright/dark dot embedded in an otherwise changing sleeve.
        k = np.where((excursion[y, x] >= 80) & ~sparse)[0]
        if len(k):
            yy, xx = y[k], x[k]
            neighbors = np.array([b[yy+dy, xx+dx] for dy in range(-2, 3) for dx in range(-2, 3)
                                  if dy or dx], dtype=np.int16)
            excess = np.maximum(b[yy, xx] - neighbors.max(0), neighbors.min(0) - b[yy, xx])
            sparse[k] = excess.max(1) >= 56
    if not sparse.any():
        return None
    ix = np.where(sparse)[0]
    k = ix[excursion[y[ix], x[ix]].argmax()]
    return dict(frame=f, pixels=len(ix), xy=[int(x[k])+origin[0], int(y[k])+origin[1]],
                peak=int(excursion[y[k], x[k]]), support=int(support[k]),
                rgb=[v[y[k], x[k]].tolist() for v in (a, b, c)])


def contact(frame, reference, indices):
    # Require warm skin replacing handle pixels. A moving hand merely near
    # the microphone, or an empty stand changing color, is insufficient.
    handle = frame[indices]
    r, g, b = handle.astype(np.int16).T
    skin = (r > 169) & (g > 95) & (b > 59) & (r-g > 20) & (g-b > 8)
    return int(np.count_nonzero(skin & (delta(reference[indices],handle) >= 24)))


def inspect(stage, legacy, before):
    files, trace = frames(stage), poses(stage)
    prior = frames(before) if before else None
    arm = OLD_ARM if legacy else ARM
    masks = {"eye": EYES, "lip": LIPS, "arm": arm}
    areas = {key: np.nonzero(value) for key, value in masks.items()}
    handle = np.nonzero(HANDLE)
    # Store a few pixels of context on every side of the arm's motion.
    ax, ay = int(areas["arm"][1].min())-6, int(areas["arm"][0].min())-6
    crop = np.s_[ay:int(areas["arm"][0].max())+7, ax:int(areas["arm"][1].max())+7]
    motion, entrance, spills, repeated, missing, seam, pops, comparisons = [], [], [], [], [], [], [], []
    seen = {key: {} for key in masks}
    distinct = {key: set() for key in masks}
    failures = []
    previous = older = base = rest = None
    entrance_mic = []
    empty = read(stage/"empty.png") if (stage/"empty.png").exists() else None
    walk_mask = None
    arms = []
    for f, path in enumerate(files):
        current = read(path)
        if prior:
            change = delta(current, read(prior[f]))
            immutable = True if f < STAND else ~(OLD_ARM | ARM | EYES | LIPS)
            event = describe(change, immutable, f)
            if event:
                comparisons.append(event)
        if f == 0:
            previous = base = current
            if empty is not None:
                event = describe(delta(empty, current), ~WEATHER, f)
                if event:
                    spills.append(event)
            continue
        if f <= STAND:
            bounds = walker(f) if f < STAND else rect(480, 198, 768, 708)
            d = delta(base, current)
            event = describe(d, ~(bounds | WEATHER), f)
            if event:
                spills.append(event)
            # The walker and his floor shadow pass behind the partially
            # transparent mic sprite. Record the exact change separately.
            event = describe(d, bounds & MIC_SOLID, f)
            if event:
                entrance_mic.append(event)
            entrance.append(dict(frame=f, at12=int(np.count_nonzero(bounds & (d>=VISIBLE)))))
            if older is not None:
                x = np.flatnonzero(walk_mask.any(0))
                if len(x):
                    left, right = max(0,x[0]-6), x[-1]+7
                    part = np.s_[:,left:right]
                    event = islands(older[part], previous[part], current[part],
                                    (walk_mask & ~WEATHER)[part], f-1, (int(left), 0), True)
                else:
                    event = None
                if event:
                    pops.append(event)
            walk_mask = bounds
        if f == STAND:
            rest = current
        if f >= STAND:
            d = delta(previous, current)
            allowed = WEATHER.copy()
            row = dict(frame=f, phase=phase(f), skinOnHandle=contact(current, rest, handle))
            for key, region in masks.items():
                values = current[areas[key]]
                distinct[key].add(values.tobytes())
                visible = int(np.count_nonzero(d[areas[key]] >= VISIBLE))
                row[key] = 0 if f == STAND else visible
                if trace:
                    pose = trace[f]
                    identity = {"eye": pose["eyes"] > 0, "lip": pose["lip"],
                                "arm": (pose["arm"], pose.get("grip", 0))}[key]
                    original, stored = seen[key].setdefault(identity, (f, values))
                    if not np.array_equal(values, stored):
                        diff = np.zeros_like(d)
                        diff[areas[key]] = delta(stored, values)
                        repeated.append(dict(describe(diff, region, f), poseAt=original, channel=key))
                    if f != STAND and last[key] != identity and key != "arm" and visible < 30:
                        missing.append(dict(frame=f, channel=key, at12=visible))
                if key != "arm" or (legacy and f <= RELEASE) or phase(f) in ("reach", "release"):
                    allowed |= region
            if trace:
                last = dict(eye=pose["eyes"]>0, lip=pose["lip"], arm=(pose["arm"], pose.get("grip", 0)))
            if f > STAND:
                event = describe(d, ~allowed, f)
                if event:
                    spills.append(event)
            row["mass"] = int(d[areas["arm"]].sum()) if f > STAND else 0
            motion.append(row)
            if row["mass"]:
                edge = straight_edge(d[crop]*arm[crop], f, (ax, ay))
                seam.append(edge)
            arms.append(current[crop].copy())
        older, previous = previous, current
    # Evaluate the actual raster states. Catch a one- or multi-frame pop
    # even when the renderer holds one in-between cel for multiple frames.
    starts = [STAND] + [row["frame"] for row in motion if row["mass"]] + [LENGTH]
    for prior_f, f, end in zip(starts, starts[1:], starts[2:]):
        if end-f > 6:
            continue
        event = islands(arms[prior_f-STAND], arms[f-STAND], arms[end-STAND], arm[crop], f, (ax, ay))
        if event:
            pops.append(dict(event, end=end-1))

    def check(ok, label):
        if not ok:
            failures.append(label)

    def rows(first, end):
        return motion[first-STAND:end-STAND]

    def summary(first, end):
        segment = rows(first, end)
        total = sum(r["mass"] for r in segment)
        peak = max(segment, key=lambda r:r["mass"])
        return dict(steps=sum(r["arm"]>=30 for r in segment), peakAt=peak["frame"],
                    peakShare=round(peak["mass"]/max(1, total), 4))

    grip = rows(HELD, RELEASE)
    contacts = [r["skinOnHandle"] for r in grip]
    reach, release = summary(REACH, HELD+1), summary(RELEASE, REST+1)
    eye, lip = (sum(r[k]>=30 for r in grip) for k in ("eye","lip"))
    rasters = {k:len(v) for k,v in distinct.items()}
    start_end = describe(delta(rest, previous), ~WEATHER, LENGTH-1)
    max_seam = max(seam, key=lambda v:v["length"], default={"length":0})
    check(max(r["at12"] for r in entrance[:-1]) > 12000, "missing entrance")
    check(not any(r["at12"] for r in entrance_mic), "visible mic change during entrance")
    check(not spills, "movement outside allowed pixels")
    check(not comparisons, "fixed pixels differ from before")
    check(not repeated, "same pose produced different pixels")
    check(not missing, "missing facial expression")
    check(eye >= 1 and rasters["eye"]==2, "eye states")
    check(lip >= 4 and rasters["lip"]==3, "lip states")
    check(not start_end, "rest pose not restored")
    check(not pops, "isolated transient pixels")
    if not legacy:
        check(min(contacts) >= 10, "skin missing on handle")
        check(max_seam["length"] < 10, "straight moving seam")
        for action, event in (("reach", reach), ("release", release)):
            check(event["steps"]>=4 and event["peakShare"]<.5, "abrupt or absent "+action)
    else:
        check(rasters["arm"]==6, "legacy arm states")
    return {"pass":not failures, "failures":failures, "stage":str(stage),
            "mode":"legacy" if legacy else "mic", "before":str(before) if before else None,
            "poseTrace":bool(trace), "rasters":rasters,
            "held":{"minSkinOnHandle":min(contacts), "maxSkinOnHandle":max(contacts),
                    "eyeTransitions":eye, "lipTransitions":lip},
            "reach":reach, "release":release, "maxSeam":max_seam,
            "restDifference":start_end, "unexpected":spills, "samePoseDifference":repeated,
            "vsBefore":comparisons, "missing":missing, "transients":pops, "seams":seam,
            "entrance":entrance, "entranceMic":entrance_mic, "timeline":motion}


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("stage", type=Path)
    cli.add_argument("--before", type=Path)
    cli.add_argument("--out", type=Path)
    cli.add_argument("--mode", choices=("legacy", "mic"), default="mic")
    args = cli.parse_args()
    result = inspect(args.stage, args.mode=="legacy", args.before)
    if args.out:
        if args.out.suffix.lower() != ".json":
            cli.error("--out must end in .json")
        args.out.write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print("PASS" if result["pass"] else "FAIL", args.stage, args.mode, ", ".join(result["failures"]))
    for key in ("rasters", "held", "reach", "release", "maxSeam", "restDifference"):
        print(key, result[key])
    print("entranceMicPeak", max(result["entranceMic"], key=lambda r:r["max"], default=None))
    for key in ("unexpected", "samePoseDifference", "vsBefore", "missing", "transients"):
        values = result[key]
        print(key, len(values), *values[:2])
    raise SystemExit(0 if result["pass"] else 1)


if __name__ == "__main__":
    main()
