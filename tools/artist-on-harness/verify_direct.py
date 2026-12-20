"""Validate a direct switch between two stationary arm poses in MicReview.

python -B verify_direct.py LV2 --before PREVIOUS/LV2 [--out direct.json]
Run beside verify_mic.py and verify_mic_face.py, or add their folder to
PYTHONPATH. Source images are only read. Pixel coordinates start at top left.
"""
import argparse
import json
from pathlib import Path

import numpy as np

import verify_mic as mic
import verify_mic_face


ARRIVE, RELEASE, REFERENCE = 34, 120, 152


def inspect(stage, before):
    files, trace = mic.frames(stage), mic.poses(stage)
    prior = mic.frames(before) if before else None
    if not trace or "grip" not in trace[0]:
        raise ValueError("Expected poses.csv with a grip column")
    # Compare contact to the bare handle after release, including arrival
    # itself. A delayed grab or even a single intermediate raster must fail.
    free = mic.read(files[REFERENCE])
    handle, arm = np.nonzero(mic.HANDLE), np.nonzero(mic.ARM)
    fixed = ~(mic.EYES | mic.LIPS | mic.ARM)
    arm_images, switches, contacts = set(), [], []
    walk, flashes, mic_edges, unexpected, compared, trace_errors = [], [], [], [], [], []
    previous = older = base = walk_mask = None
    empty = stage / "empty.png"
    for f, path in enumerate(files):
        current = mic.read(path)
        row = trace[f]
        if row["grip"] != int(ARRIVE <= f < RELEASE) or (row["step"] != 0) != (f < ARRIVE):
            trace_errors.append(dict(frame=f, grip=row["grip"], step=row["step"]))
        if prior:
            # Compare weather too. Same-clock captures must reproduce it.
            event = mic.describe(mic.delta(current, mic.read(prior[f])), True if f < ARRIVE else fixed, f)
            if event:
                compared.append(event)
        if f == 0:
            base = current
            if empty.exists():
                event = mic.describe(mic.delta(current, mic.read(empty)), ~mic.WEATHER, f)
                if event:
                    unexpected.append(event)
        if f <= ARRIVE:
            bounds = mic.walker(f) if f < ARRIVE else mic.rect(480, 198, 768, 708)
            d = mic.delta(current, base)
            event = mic.describe(d, ~(bounds | mic.WEATHER), f)
            if event:
                unexpected.append(event)
            # The hand intentionally covers the handle on arrival. Only the
            # head and shaft are still foreground controls on that frame.
            solid = mic.MIC_SOLID if f < ARRIVE else mic.HEAD | mic.SHAFT
            event = mic.describe(d, bounds & solid, f)
            if event:
                mic_edges.append(event)
            if f < ARRIVE:
                walk.append(int(np.count_nonzero(bounds & (d >= mic.VISIBLE))))
            if older is not None:
                x = np.flatnonzero(walk_mask.any(0))
                if len(x):
                    left, right = max(0, int(x[0])-6), int(x[-1])+7
                    crop = np.s_[:, left:right]
                    event = mic.islands(older[crop], previous[crop], current[crop],
                                        (walk_mask & ~mic.WEATHER)[crop], f-1, (left, 0), True)
                    if event:
                        flashes.append(event)
            walk_mask = bounds
        if f >= ARRIVE:
            arm_images.add(current[arm].tobytes())
            contacts.append(mic.contact(current, free, handle))
        if f > ARRIVE:
            d = mic.delta(current, previous)
            # The face verifier additionally compares each eye/lip pose
            # across frames and checks one- and two-frame local flashes.
            allowed = mic.WEATHER | mic.EYES | mic.LIPS
            if f == RELEASE:
                allowed |= mic.ARM
            event = mic.describe(d, ~allowed, f)
            if event:
                unexpected.append(event)
            if d[arm].any():
                switches.append(mic.describe(d, mic.ARM, f))
        older, previous = previous, current

    face = verify_mic_face.inspect(stage)
    held = contacts[:RELEASE-ARRIVE]
    released = contacts[RELEASE-ARRIVE:]
    checks = {
        "binaryGripAndWalk": not trace_errors,
        "walkVisible": max(walk) > 12000,
        "walkNoFlashes": not flashes,
        "micFixedAtVisibilityThresholdOnEntry": not any(e["at12"] for e in mic_edges),
        "fixedPixelsExact": not unexpected,
        "armRastersExactlyTwo": len(arm_images) == 2,
        "singleArmSwitchAtRelease": len(switches) == 1 and switches[0]["frame"] == RELEASE
                                     and switches[0]["at12"] >= 30,
        "contactOnArrival": held[0] >= 10,
        "contactEveryHeldFrame": min(held) >= 10,
        "handleFreeAfterRelease": max(released) == 0,
        "faceStable": face["pass"],
    }
    if prior:
        checks["identicalWalkAndFixedPixelsVsBefore"] = not compared
    return {
        "pass": all(checks.values()), "failures": [k for k, ok in checks.items() if not ok],
        "stage": str(stage), "before": str(before) if before else None, "checks": checks,
        "frames": len(files), "walkFrames": len(walk), "heldFrames": len(held),
        "releasedFrames": len(released), "armRasters": len(arm_images), "armSwitches": switches,
        "skinOnHandle": dict(reference=REFERENCE, arrival=held[0], minHeld=min(held),
                             maxHeld=max(held), maxReleased=max(released)),
        "unexpected": unexpected, "vsBefore": compared, "traceErrors": trace_errors,
        "walkFlashes": flashes, "entryMicDifferences": mic_edges, "face": face,
    }


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("stage", type=Path)
    cli.add_argument("--before", type=Path)
    cli.add_argument("--out", type=Path)
    args = cli.parse_args()
    if args.out and args.out.suffix.lower() != ".json":
        cli.error("--out must end in .json")
    result = inspect(args.stage, args.before)
    if args.out:
        args.out.write_text(json.dumps(result, indent=2)+"\n", encoding="utf-8")
    print("PASS" if result["pass"] else "FAIL", args.stage, ", ".join(result["failures"]))
    print("arm rasters", result["armRasters"], "switches", [e["frame"] for e in result["armSwitches"]])
    print("skin on handle", result["skinOnHandle"])
    face = result["face"]
    print("face rasters", face["distinctFaceRasters"], "eye changes", len(face["eyeTransitions"]),
          "lip changes", len(face["lipTransitions"]), "unexpected pixels", face["unexpectedPixels"])
    for key in ("unexpected", "traceErrors", "walkFlashes", "vsBefore"):
        if key != "vsBefore" or args.before:
            print(key, len(result[key]), *result[key][:1])
    raise SystemExit(0 if result["pass"] else 1)


if __name__ == "__main__":
    main()
