"""Check uncompressed Recording C takes. See --help. Requires NumPy and Pillow.

Capture coordinates in result.json are top-down and zero-based. The guard
compares both consecutive frames and (when supplied) the corresponding frame
of the preceding part, so even a permanent change to the set is detected.
"""
import argparse
import json
from pathlib import Path

import numpy as np

from verify_rooms import SUPPORT, VISIBLE, delta, isolated_points, read

W, H, FRAMES = 1280, 720, 120
SHAPE = FRAMES, H, W, 3
# Bounds in the original 1672 x 941 paintings. Masks are exclusive at right/bottom.
VOCAL = [(620, 110, 920, 570)]
DESK = [(1060, 460, 1400, 760), (390, 670, 1116, 941), (955, 706, 1460, 941)]
SINGER = {
    "eyes": (798, 240, 865, 282),
    "mouth": (833, 284, 864, 306),
    "headphones": (701, 248, 787, 343),
    "breath": (704, 354, 866, 459),
}
ENGINEER = {"head": (1093, 480, 1378, 716), "fingers": (848, 825, 965, 898)}


def region(box):
    x0, y0, x1, y1 = box
    return np.s_[round(y0*H/941):round(y1*H/941), round(x0*W/1672):round(x1*W/1672)]


def stream(path):
    if path.stat().st_size != FRAMES*H*W*3:
        raise ValueError(f"{path} must contain {FRAMES} frames of {W}x{H} RGB24")
    return np.memmap(path, dtype=np.uint8, mode="r", shape=SHAPE)


def flash(a, c, ab, bc):
    # A-B-A with no more than nine supporting pixels within 11 x 11.
    # No masked exclusions, even inside an active eye or a meter.
    excursion = np.minimum(ab, bc)
    if excursion.max() < VISIBLE:
        return None
    y, x = np.nonzero(excursion >= VISIBLE)
    moved = delta(a[y, x], c[y, x]) > 3
    excursion[y[moved], x[moved]] = 0
    return isolated_points(excursion, np.maximum(ab, bc) >= SUPPORT, (0, 0))


def control():
    # Reject a single-pixel flash but accept a coherent motion and a lasting change.
    a = np.zeros((32, 32, 3), dtype=np.uint8)
    b = a.copy()
    b[4, 8, 2] = 32
    b[16:24, 16:24] = 255
    ab = delta(a, b)
    event = flash(a, a, ab, ab)
    if not event or event["xy"] != [8, 4] or event["pixels"] != 1 or flash(a, b, ab, delta(b, b)):
        raise RuntimeError("Flash detector failed its synthetic control")
    return event


def landmarks(frame, level, failures):
    # Distinguish the baffle, the brighter inset and the wood slats away
    # from the actor. Sample the engineer's headphones independently.
    def red(box):
        return frame[region(box)][..., 0]
    sign = red((1412, 50, 1565, 105))
    side = red((346, 293, 405, 518))
    inset = red((515, 213, 606, 441))
    phones = red((1230, 582, 1310, 670))
    if np.count_nonzero(sign >= 225) < 100:
        failures.append("ON AIR light missing or misplaced")
    detected = 1 if side.mean() > inset.mean() else 2 if inset.mean() > side.mean()+45 else 3
    if detected != level or (level == 3 and side.std() < 20):
        failures.append("wrong acoustic treatment")
    if (phones.mean() < 85) != (level >= 2):
        failures.append("engineer presence mismatch")
    return dict(panelLevel=detected, brightSignPixels=int(np.count_nonzero(sign >= 225)),
                headphoneRed=round(float(phones.mean()), 2))


def check_fader(frames, level, failures):
    # Search each patch independently along the rail, allowing one pixel
    # of horizontal travel for the angled slot. Do not use shader uniforms.
    def shifts(box):
        ys, xs = region(box)
        key = frames[0, ys, xs].astype(np.float32)

        def distance(dx, dy):
            sample = frames[:, ys.start+dy:ys.stop+dy, xs.start+dx:xs.stop+dx]
            return np.abs(sample-key).mean(axis=(1, 2, 3))

        costs = [np.minimum.reduce([distance(dx, dy) for dx in (-1, 0, 1)])
                 for dy in range(-11, 12)]
        return np.argmin(costs, axis=0)-11

    if level == 2:
        finger = shifts((869, 857, 888, 878))
        fader = shifts((856, 857, 865, 877))
        anchors = [(812, 836, 884, 846), (807, 899, 940, 917), (828, 859, 844, 891)]
    else:
        finger = shifts((902, 864, 922, 878))
        fader = shifts((905, 880, 920, 889))
        anchors = [(864, 836, 913, 845), (820, 911, 958, 921), (870, 857, 887, 896)]
    result = {"fingerTravel": int(np.ptp(finger)), "faderTravel": int(np.ptp(fader)),
              "peakDifference": int(np.abs(finger-fader).max())}
    if min(result["fingerTravel"], result["faderTravel"]) < 6 or result["peakDifference"] > 1:
        failures.append("fader contact")
    # Check the neighboring button, desk rim and idle fader at every time.
    result["stationaryChanges"] = 0
    for box in anchors:
        ys, xs = region(box)
        area = frames[:, ys, xs]
        result["stationaryChanges"] += int(np.count_nonzero(np.any(area != area[0], axis=(0, 3))))
    if result["stationaryChanges"]:
        failures.append("console geometry moved")
    return result


def check(folder, part, level, before):
    name = f"LV{level}.rgb"
    frames = stream(folder/name)
    reference = stream(before/name) if before else None
    singer = part in ("vocal", "engineer")
    engineer = part == "engineer" and level > 1
    probes = dict(SINGER) if singer else {}
    if engineer:
        probes.update(ENGINEER)
    active = {key: 0 for key in probes}
    temporal = np.zeros((H, W), dtype=np.int16)
    revision = np.zeros_like(temporal)
    flashes, failures = [], []
    for i, c in enumerate(frames):
        if reference is not None:
            np.maximum(revision, delta(reference[i], c), out=revision)
        if i == 0:
            continue
        bc = delta(frames[i-1], c)
        np.maximum(temporal, bc, out=temporal)
        for key, box in probes.items():
            if np.count_nonzero(bc[region(box)] >= VISIBLE) >= 4:
                active[key] += 1
        if i >= 2:
            event = flash(frames[i-2], c, ab, bc)
            if event:
                flashes.append(dict(frame=i-1, **event))
        ab = bc
    if flashes:
        failures.append("isolated flashes")
    for key, pairs in active.items():
        if pairs < 2:
            failures.append("inactive "+key)
    first = folder/f"LV{level}.png"
    if first.exists() and not np.array_equal(read(first, (W, H)), frames[0]):
        failures.append("first frame differs from PNG")
    anchors = landmarks(frames[0], level, failures) if part != "baseline" else None
    changed = int(np.count_nonzero(revision)) if reference is not None else None
    if part == "room" and reference is not None and np.count_nonzero(revision >= VISIBLE) < W*H//10:
        failures.append("room unchanged from baseline")
    # The voice may move in both captures but cannot change between revisions
    # when adding the engineer. No change at all is allowed to LV1 in that pass.
    outside = temporal.copy()
    if part == "baseline":
        outside.fill(0)
    elif singer:
        for box in VOCAL:
            outside[region(box)] = 0
            if part == "vocal":
                revision[region(box)] = 0
        np.maximum(outside, revision, out=outside)
        if engineer:
            for box in DESK:
                outside[region(box)] = 0
    leaks = int(np.count_nonzero(outside))
    if leaks:
        failures.append("locked pixels changed")
    y, x = np.unravel_index(outside.argmax(), outside.shape)
    if not temporal.any() and part == "baseline":
        failures.append("no baseline motion")
    contact = check_fader(frames, level, failures) if engineer else None
    return dict(failures=failures, frames=FRAMES, triples=FRAMES-2, landmarks=anchors, contact=contact,
                changedFromPrevious=changed,
                flashes=flashes, flashPixels=sum(v["pixels"] for v in flashes),
                visiblePixels=int(np.count_nonzero(temporal >= VISIBLE)), activePairs=active,
                lockedPixelsChanged=leaks, worstLockedXY=[int(x), int(y)] if leaks else None,
                worstLockedDelta=int(outside.max()))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="Directory of LV1.rgb to LV3.rgb")
    parser.add_argument("--part", choices=("baseline", "room", "vocal", "engineer"), required=True)
    parser.add_argument("--before", type=Path, help="Capture directory of the immediately preceding part")
    args = parser.parse_args()
    report = dict(part=args.part, before=str(args.before) if args.before else None,
                  fps=24, size=[W, H], failures=[], levels={})
    try:
        report["control"] = control()
        for level in (1, 2, 3):
            key = f"LV{level}"
            row = check(args.folder, args.part, level, args.before)
            report["levels"][key] = row
            report["failures"].extend(f"{key}: {s}" for s in row["failures"])
            print(key, ", ".join(row["failures"]) or "PASS", "flashes", row["flashPixels"],
                  "spill", row["lockedPixelsChanged"], "active pairs", row["activePairs"])
            if row["flashes"]:
                print("Example", row["flashes"][0])
    except (OSError, ValueError, RuntimeError) as exc:
        report["failures"].append(str(exc))
        print(exc)
    report["pass"] = not report["failures"]
    (args.folder/"result.json").write_text(json.dumps(report, indent=2)+"\n", encoding="utf-8")
    raise SystemExit(0 if report["pass"] else 1)


if __name__ == "__main__":
    main()
