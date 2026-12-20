"""Check the eye and lip rasters in a lossless MicReview capture.

Run python -B verify_mic_face.py LV2 [--out face.json] alongside verify_mic.py.
All screen coordinates are zero-based, measured from the upper left.
"""
import argparse
from collections import Counter
from itertools import combinations
import json
from pathlib import Path

import numpy as np

from verify_mic import EYES, LIPS, STAND, VISIBLE, X, delta, frames, poses, read


# Include an unmoving strip around the expressions, stopping above the sleeve.
LEFT, TOP, RIGHT, BOTTOM = 500, 186, 590, 256
BOX = np.s_[TOP:BOTTOM, LEFT:RIGHT]
MASKS = {"nearEye": (EYES & (X < 640))[BOX], "farEye": (EYES & (X >= 640))[BOX],
         "lips": LIPS[BOX]}
NEIGHBORS = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if dx or dy]
SUPPORT = 4


def components(mask):
    """Return 8-connected components as lists of (x, y) pairs."""
    remaining = {(int(x), int(y)) for y, x in zip(*np.nonzero(mask))}
    while remaining:
        group = [remaining.pop()]
        for x, y in group:
            for dx, dy in NEIGHBORS:
                q = (x+dx, y+dy)
                if q in remaining:
                    remaining.remove(q)
                    group.append(q)
        yield group


def support(d):
    # A single isolated point at a threshold need not be a detached pixel.
    # Check whether a lower-contrast fringe connects it to the same feature.
    visible = list(components(d >= VISIBLE))
    padded = np.pad(d, 1)
    adjacent = np.maximum.reduce([padded[1+dy:1+dy+d.shape[0], 1+dx:1+dx+d.shape[1]]
                                  for dx, dy in NEIGHBORS])

    def describe(x, y):
        return {"xy": [int(x)+LEFT, int(y)+TOP], "delta": int(d[y, x]),
                "maxNeighborDelta": int(adjacent[y, x])}

    detached = []
    for group in components(d >= SUPPORT):
        if len(group) <= 4 and max(d[y, x] for x, y in group) >= VISIBLE:
            detached.append([describe(x, y) for x, y in group])
    # Also reject one conspicuous impulse in a larger low-contrast patch.
    spikes = [describe(x, y) for y, x in zip(*np.nonzero(d - adjacent >= 64))]
    singles = [describe(*g[0]) for g in visible if len(g) == 1]
    return {"at12": int((d >= VISIBLE).sum()),
            "componentSizes": sorted((len(g) for g in visible), reverse=True),
            "singletonsAt12": singles, "detached": detached, "spikes": spikes,
            "peakAboveNeighbors": int((d-adjacent).max())}


def inspect(stage):
    files, trace = frames(stage), poses(stage)
    if trace is None or any(row["step"] for row in trace[STAND:]):
        raise ValueError("Expected poses.csv with a stationary actor from frame 34")
    images = np.stack([read(p)[BOX].copy() for p in files[STAND:]])
    # Shader maps both eyelid cues 1 and 2 to the closed-eye art. Test this
    # equality rather than demanding a change at the 1-to-2 boundary.
    raw = [(int(row["eyes"]), int(row["lip"])) for row in trace[STAND:]]
    states = [(int(eye != 0), lip) for eye, lip in raw]
    errors, spatial, temporal = [], [], []
    eye_changes, lip_changes = [], []
    fixed = ~(EYES | LIPS)[BOX]
    unexpected = 0
    for i in range(1, len(images)):
        eye_changed, lip_changed = (a != b for a, b in zip(states[i-1], states[i]))
        if eye_changed:
            eye_changes.append(STAND+i)
        if lip_changed:
            lip_changes.append(STAND+i)
        d = delta(images[i-1], images[i])
        illegal = fixed.copy()
        if not eye_changed:
            illegal |= EYES[BOX]
        if not lip_changed:
            illegal |= LIPS[BOX]
        if np.any(illegal & (d != 0)):
            y, x = np.unravel_index((d*illegal).argmax(), d.shape)
            unexpected += int(np.count_nonzero(d[illegal]))
            errors.append({"frame": STAND+i, "unexpectedXY": [int(x)+LEFT, int(y)+TOP],
                           "delta": int(d[y, x])})

    if len(set(states)) != 6 or {e for e, _ in raw} != {0, 1, 2}:
        errors.append("Missing eye or lip states")
    for name, mask in MASKS.items():
        channel = int(name == "lips")
        refs = {}
        for i, state in enumerate(states):
            key = state[channel]
            ref = refs.setdefault(key, i)
            d = delta(images[i], images[ref]) * mask
            if d.any():
                y, x = np.unravel_index(d.argmax(), d.shape)
                errors.append({"frame": STAND+i, "differentFrom": STAND+ref, "region": name,
                               "xy": [int(x)+LEFT, int(y)+TOP], "delta": int(d[y, x])})
        for a, b in combinations(sorted(refs), 2):
            d = delta(images[refs[a]], images[refs[b]]) * mask
            event = support(d)
            event.update(region=name, states=[a, b], frames=[STAND+refs[a], STAND+refs[b]],
                         componentsAt1=sum(1 for _ in components(d > 0)))
            spatial.append(event)
            if event["at12"] < 30 or event["detached"] or event["spikes"]:
                errors.append({"region": name, "states": [a, b], "reason": "spatial contrast"})

    # Find both one- and two-frame excursions. Test support before filtering
    # for a return to the original value. A sound can visit three different
    # lip poses in three frames: only some of those pixels return exactly.
    for length in (1, 2):
        for i in range(1, len(images)-length):
            a, b, c = images[i-1], images[i], images[i+length]
            d = np.minimum(delta(a, b), delta(b, c))
            if length == 2:
                d[delta(b, images[i+1]) > 3] = 0
            if d.max() < VISIBLE:
                continue
            for name, mask in MASKS.items():
                if d[mask].max() < VISIBLE:
                    continue
                event = support(d*mask)
                returns = (d >= VISIBLE) & mask & (delta(a, c) <= 3)
                event.update(frame=STAND+i, duration=length, region=name,
                             returnsWithin3=int(returns.sum()))
                temporal.append(event)
                if event["detached"] or event["spikes"]:
                    errors.append({"frame": STAND+i, "region": name, "reason": "temporal contrast"})

    return {"pass": not errors, "stage": str(stage), "errors": errors,
            "stationaryFrames": len(images), "adjacentPairs": len(images)-1,
            "rawCueCounts": {f"{e},{l}": n for (e, l), n in sorted(Counter(raw).items())},
            "renderedCombinations": len(set(states)), "distinctFaceRasters": len({a.tobytes() for a in images}),
            "eyeTransitions": eye_changes, "lipTransitions": lip_changes,
            "unexpectedPixels": unexpected,
            "criteria": {"visibleDelta": VISIBLE, "supportDelta": SUPPORT,
                         "maxDetachedSize": 4, "maxAllowedExcessOverNeighbors": 63},
            "spatial": spatial, "briefExcursions": temporal}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage", type=Path)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    if args.out and args.out.suffix.lower() != ".json":
        parser.error("--out must be a JSON path")
    result = inspect(args.stage)
    if args.out:
        args.out.write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print("PASS" if result["pass"] else "FAIL", args.stage)
    for key in ("adjacentPairs", "renderedCombinations", "distinctFaceRasters", "eyeTransitions",
                "lipTransitions", "unexpectedPixels"):
        print(key, result[key])
    for event in result["spatial"]:
        print(event["region"], event["states"], "at12", event["componentSizes"],
              "singletons", event["singletonsAt12"])
    for event in result["briefExcursions"]:
        print("frame", event["frame"], "duration", event["duration"], event["region"],
              "at12", event["componentSizes"], "returning", event["returnsWithin3"])
    print("errors", len(result["errors"]), *result["errors"][:2])
    raise SystemExit(0 if result["pass"] else 1)


if __name__ == "__main__":
    main()
