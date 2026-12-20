"""Inspect the Unity BandReview capture with NumPy and Pillow.

python -B verify_band.py path/to/Band [--out report.json]
The independent controls below use half-open rectangles in the original
1672x941 painting. Reported xy locations are zero-based capture pixels.
"""
import argparse
from collections import Counter
import csv
import json
from pathlib import Path

import numpy as np
from PIL import Image


SIZES = {"native": (1672, 941), "wide": (1460, 720), "small": (730, 360)}
VISIBLE, SUPPORT, MAX_DUST, MAX_LOCAL = 12, 4, 4, 9
START, END = 42, 160
# Loose outer envelopes and one or more required movement probes.
# Thresholds are areas in paper pixels scaled for each capture.
# _Hands.z is called snare in poses.csv and controls screen RIGHT.
# The screen LEFT stick is _Groove.x, called tom in the trace.
CHANNELS = {
    # Ensemble.png places the vocalist's face farther right than the
    # single-actor atlas. Include both, with independent lip/iris controls.
    "mouth": ((630, 318, 671, 350), [(636, 326, 659, 346, 30)]),
    "vocalEye": ((591, 284, 678, 341), [(602, 304, 639, 333, 40), (646, 291, 667, 318, 20)]),
    "keysEye": ((401, 450, 463, 496), [(415, 463, 455, 492, 32)]),
    "keys": ((374, 515, 508, 624), [(411, 539, 476, 581, 80), (408, 573, 491, 608, 80)]),
    "drumEye": ((911, 303, 999, 348), [(919, 308, 939, 332, 20), (954, 314, 990, 343, 32)]),
    "snare": ((998, 310, 1091, 456), [(1008, 391, 1045, 437, 70), (1045, 321, 1082, 378, 35)]),
    "tom": ((861, 322, 1001, 463), [(906, 392, 968, 451, 80), (963, 436, 997, 455, 25)]),
    "guitarEye": ((1221, 422, 1268, 462), [(1228, 429, 1261, 457, 32)]),
    "pick": ((1139, 475, 1244, 626), [(1176, 532, 1229, 617, 100)]),
    "fret": ((1292, 539, 1363, 621), [(1305, 552, 1348, 600, 60)]),
}
TARGET_STICKS = {
    "snare1": (1042, 369, 1073, 393, 15), "snare2": (1042, 426, 1077, 447, 15),
    "tom1": (963, 391, 996, 414, 15), "tom2": (869, 330, 902, 371, 15),
}
FACE_CONTROLS = {
    "mouth":{"leftPupil":(621,313,635,327), "rightPupil":(655,298,667,315)},
    # The lip slopes up to the right. The left cheek at y330 is the lower
    # eyelid. Test both the mouth interior and the raised right corner.
    "vocalEye":{"mouth":(644,337,663,343), "lipCorner":(659,332,666,339)},
}
# Each old pose leaves bright wood or fingers in an area that becomes dark
# jacket or wall in the target art. A fragment still present here can have
# ZERO frame-to-frame change and will escape a temporal flash test.
CLEARANCE = {
    "tom1":{"leftFingers":(938,438,963,450), "lowerStick":(974,443,996,454)},
    "tom2":{"leftFingers":(938,438,963,450), "lowerStick":(974,443,996,454)},
    "snare1":{"upperStick":(1048,320,1083,368)},
    "snare2":{"upperStick":(1048,320,1083,368), "rightFist":(1020,390,1045,407)},
}
# Controls are disjoint from intended motion. They include parts that broad
# patches can inadvertently replace even inside the channel envelope.
CONTROLS = {
    "vocalEar": (560, 332, 587, 349), "vocalBrow": (641, 277, 654, 287),
    "vocalArm": (525, 357, 650, 542), "mic": (693, 418, 704, 716),
    "pianoBrow": (431, 442, 454, 449), "pianoEar": (376, 463, 401, 483),
    "pianoSmile": (428, 498, 444, 507), "pianoPanel": (480, 527, 502, 554),
    "drummerBrow": (962, 298, 985, 306), "drummerEar": (1001, 337, 1016, 357),
    "drummerSmile": (929, 342, 949, 350), "drummerHair": (1006, 311, 1045, 337),
    "leftDrumRim": (874, 439, 896, 453), "rightCymbal": (1078, 393, 1126, 410),
    "guitarBrow": (1229, 408, 1249, 417), "guitarEar": (1285, 451, 1302, 470),
    "guitarSmile": (1218, 462, 1234, 468), "guitarHair": (1216, 414, 1221, 435),
    "nutSideFrets": (1353, 550, 1361, 569), "bodySideFrets": (1295, 555, 1300, 571),
}


def read(path, size):
    with Image.open(path) as img:
        if img.size != size or img.mode != "RGB" or img.format != "PNG":
            raise ValueError(f"Expected {size} RGB PNG at {path}")
        return np.asarray(img)


def delta(a, b):
    d = np.abs(np.subtract(a[..., 0], b[..., 0], dtype=np.int16))
    for c in (1, 2):
        np.maximum(d, np.abs(np.subtract(a[..., c], b[..., c], dtype=np.int16)), out=d)
    return d


def projection(size):
    width, height = size
    scale = min(width / 1672, height / 804)
    x = 836 + (np.arange(width)+.5-width/2) / scale
    y = 470.5 + (np.arange(height)+.5-height/2) / scale

    def region(box):
        x0, y0, x1, y1 = box
        return np.s_[int(np.searchsorted(y,y0)):int(np.searchsorted(y,y1)),
                     int(np.searchsorted(x,x0)):int(np.searchsorted(x,x1))]
    return region, scale, x[None,:], y[:,None]


def stats(d, offset=(0,0)):
    y, x = np.unravel_index(d.argmax(), d.shape)
    return {"pixels": int(np.count_nonzero(d)), "at12": int((d>=VISIBLE).sum()),
            "max": int(d[y,x]), "xy": [int(x)+offset[0], int(y)+offset[1]]}


def local_count(active):
    # Sum an 11x11 neighborhood, including the candidate pixel.
    t = np.pad(active, ((6,5),(6,5))).cumsum(0, dtype=np.int32).cumsum(1, dtype=np.int32)
    return t[11:,11:] - t[:-11,11:] - t[11:,:-11] + t[:-11,:-11]


def dust(d, origin):
    # A faint antialiased edge may break into separate bright samples at
    # delta 12. Connect the whole shape at 4 before classifying tiny groups.
    active = d>=SUPPORT
    count = local_count(active)
    seen = set()
    result = []
    for y, x in zip(*np.nonzero((d>=VISIBLE) & (count<=MAX_LOCAL))):
        if (x,y) in seen:
            continue
        group = [(int(x), int(y))]
        seen.add(group[0])
        for u,v in group:
            for j in range(max(0,v-1), min(v+2,d.shape[0])):
                for i in range(max(0,u-1), min(u+2,d.shape[1])):
                    if active[j,i] and (i,j) not in seen:
                        seen.add((i,j))
                        group.append((i,j))
        if len(group) <= MAX_DUST:
            i,j = max(group, key=lambda pt:d[pt[1],pt[0]])
            result.append({"xy":[i+origin[0], j+origin[1]], "pixels":len(group),
                           "max":int(d[j,i]), "support":int(count[j,i])})
    return result


def remnants(base, pose, label, region):
    def warm(pixels):
        r,g,b = pixels.astype(np.int16).transpose(2,0,1)
        return (r>=175) & (r-g>30) & (g-b>20)
    found = {}
    for part, box in CLEARANCE.get(label, {}).items():
        loc = region(box)
        old = warm(base[loc])
        remaining = old & warm(pose[loc])
        y,x = np.nonzero(remaining)
        if len(x):
            found[part] = {"pixels":len(x), "oldPixels":int(old.sum()),
                           "xy":[[int(i)+loc[1].start,int(j)+loc[0].start] for i,j in zip(x[:20],y[:20])]}
    return found


def isolated(stage, name):
    size = SIZES[name]
    region, scale, _, _ = projection(size)
    base = read(stage/name/"base.png", size)
    owners = np.zeros(base.shape[:2], dtype=np.uint8)
    failures, results, samples = [], {}, {}
    for channel, (envelope, probes) in CHANNELS.items():
        roi = region(envelope)
        changed = np.zeros_like(owners, dtype=bool)
        states = [base]
        for pose in (1,2):
            label = channel+str(pose)
            img = read(stage/name/(label+".png"), size)
            states.append(img)
            d = delta(base,img)
            changed |= d>0
            controls = {}
            for control, box in {**CONTROLS, **FACE_CONTROLS.get(channel,{})}.items():
                loc = region(box)
                if d[loc].any():
                    controls[control] = stats(d[loc], (loc[1].start,loc[0].start))
            tests = []
            for probe in probes + ([TARGET_STICKS[label]] if label in TARGET_STICKS else []):
                threshold = max(2, int(np.ceil(probe[4]*scale**2)))
                actual = int((d[region(probe[:4])] >= VISIBLE).sum())
                tests.append({"pixels":actual, "min":threshold})
            points = dust(d[roi], (roi[1].start,roi[0].start))
            remaining = remnants(base,img,label,region)
            report = stats(d)
            d[roi] = 0
            spill = stats(d) if d.any() else None
            report.update(probes=tests, controls=controls, spill=spill, dust=points, remnants=remaining)
            results[label] = report
            for key, bad in (("missing",any(p["pixels"]<p["min"] for p in tests)),
                             ("protected",controls), ("spill",spill), ("dust",points), ("remnants",remaining)):
                if bad:
                    failures.append(label+"."+key)
        owners += changed
        if name == "wide":
            index = np.nonzero(changed)
            samples[channel] = index, [a[index] for a in states]
    conflicts = int((owners>1).sum())
    if conflicts:
        failures.append("overlapping channels")
    return {"failures":failures, "overlapPixels":conflicts, "poses":results}, (base,owners,samples)


def performance(stage, templates):
    base, owners, samples = templates
    paths = [stage/"frames"/f"{f:03}.png" for f in range(START, END)]
    with (stage/"poses.csv").open(encoding="utf-8-sig") as stream:
        rows = [row for row in csv.DictReader(stream) if START <= int(row["f"]) < END]
    if [int(r["f"]) for r in rows] != list(range(START,END)):
        raise ValueError("Expected consecutive performance poses 042..159")
    region, _, x, y = projection(SIZES["wide"])
    # RainCommon.cginc: rain streaks, window light and steam only.
    w = x-1236
    pane = (w>0) & (y<292+.356*w) & (y>5+.23*w)
    bars = np.minimum.reduce([abs(w-c) for c in (65,124,208,343)])
    gap = np.minimum(abs(y-116-.253*w), abs(y-221-.301*w))
    drops = (abs((.145*w+.0018*y)%1-.5)<=.1251) & (np.minimum(gap,bars)>=5.999)
    light = ((x-1547)**2+(y-106)**2)*.105**2<=1.001
    weather = pane & (drops | light)
    weather[region((123,711-1/.014,167,711))] = True
    fixed = (owners == 0) & ~weather
    arm = region(CONTROLS["vocalArm"])
    roi = region((360,255,1380,650))
    origin = roi[1].start, roi[0].start
    previous = older = None
    spills, mismatches, flashes, arms = [], [], [], []
    supported = 0
    motion = {key:Counter() for key in CHANNELS}
    for path, row in zip(paths,rows):
        f = int(row["f"])
        current = read(path,SIZES["wide"])
        d = delta(current,base)
        if d[arm].any() or int(row["arm"]) != 3:
            arms.append(dict(frame=f, cue=row["arm"], **stats(d[arm],(arm[1].start,arm[0].start))))
        d[~fixed] = 0
        if d.any():
            spills.append(dict(frame=f, **stats(d)))
        for key, (index, states) in samples.items():
            pose = int(row[key])
            if pose not in (0,1,2):
                raise ValueError(f"Invalid {key} pose at frame {f}")
            motion[key][pose] += 1
            error = delta(current[index], states[pose])
            if error.any():
                k = error.argmax()
                mismatches.append(dict(frame=f, channel=key, pose=pose,
                    pixels=int(np.count_nonzero(error)), max=int(error[k]),
                    xy=[int(index[1][k]), int(index[0][k])]))

        patch = current[roi]
        if older is not None:
            ab, bc = delta(older,previous), delta(previous,patch)
            excursion = np.minimum(ab,bc)
            candidates = (excursion>=VISIBLE) & (delta(older,patch)<=3) & ~weather[roi]
            if candidates.any():
                count = local_count(np.maximum(ab,bc)>=SUPPORT)
                supported += int((candidates & (count>MAX_LOCAL)).sum())
                sparse = candidates & (count<=MAX_LOCAL)
                if sparse.any():
                    flashes.append(dict(frame=f-1, **stats(excursion*sparse,origin)))
        older, previous = previous, patch.copy()
    missing = [ch for ch, counts in motion.items() if len(counts)<2]
    failures = [key for key, errors in (("static",spills),("arm",arms),("pose",mismatches),
                ("flashes",flashes),("inactive",missing)) if errors]
    return {"failures":failures, "frames":len(paths), "triples":len(paths)-2,
            "unexpected":spills, "arm":arms, "poseMismatch":mismatches,
            "sparseFlashes":flashes, "shapeSupportedReturnPixels":supported,
            "poseCounts":motion, "inactive":missing}


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("stage", type=Path)
    cli.add_argument("--out", type=Path)
    args = cli.parse_args()
    if args.out and args.out.suffix.lower() != ".json":
        cli.error("--out must be a JSON file")
    data = {"stage":str(args.stage)}
    ok = True
    for name in SIZES:
        report, templates = isolated(args.stage,name)
        data[name] = report
        if name=="wide":
            wide = templates
        totals = Counter(f.split(".")[-1] for f in report["failures"])
        print(name, "failed tests",dict(totals), "overlap pixels",report["overlapPixels"])
        ok &= not report["failures"]
    temporal = performance(args.stage, wide)
    ok &= not temporal["failures"]
    data.update(performance=temporal)
    data["pass"] = ok
    print("performance", {k:len(temporal[k]) for k in ("unexpected","arm","poseMismatch","sparseFlashes")},
          "inactive", temporal["inactive"])
    print("PASS" if ok else "FAIL",args.stage)
    if args.out:
        args.out.write_text(json.dumps(data,indent=2)+"\n",encoding="utf-8")
    raise SystemExit(0 if ok else 1)


if __name__ == "__main__":
    main()
