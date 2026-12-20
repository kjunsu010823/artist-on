"""Check a 20 Hz hand-on-heart vocal take using its lossless PNGs and poses.csv.

python -B verify_vocal.py LV2 [--before PREVIOUS/LV2] [--out vocal.json]
Run beside verify_mic.py and verify_mic_face.py or put those on PYTHONPATH.
Coordinates in the report are screen pixels from the upper left.
"""
import argparse
import json
from pathlib import Path

import numpy as np

import verify_mic as mic
from verify_mic_face import components


ARRIVAL, STOP, REF = 34, 120, 152
UPPER = mic.rect(473, 191, 708, 620)
FIXED = ~(UPPER | mic.WEATHER)
MIC = {"head": mic.HEAD, "handle": mic.HANDLE, "shaft": mic.SHAFT,
       "base": mic.REGIONS["micBase"]}
MIC_INDEX = {k: np.nonzero(v) for k, v in MIC.items()}
# Include enough context around the moving atlas for the island test.
LEFT, TOP = 405, 108
BOX = np.s_[TOP:498, LEFT:630]
X, Y = mic.X[:, BOX[1]], mic.Y[BOX[0]]
HAIR = np.nonzero(mic.rect(535, 235, 618, 279))
COAT = np.nonzero(mic.rect(565, 378, 625, 463))


def expression(dx, dy):
    # haramFaceCoverage evaluated in the shifted actor's local coordinates.
    u, v = X-480-dx, Y-198-dy
    split = v-131.5 + .6*(u-155)
    near = (u>116) & (u<158.5) & (v>np.maximum(101, 213-.8*u)) & (v<136) & (split<0)
    far = (u>165) & (u<187) & (v>91) & (v<120) & (u<184+.35*(v-101))
    lips = (u>154) & (u<180) & (v>124) & (v<148) & (split>0) & (u+v<320)
    return near | far, lips


def chest(frame, dx, dy):
    # Skin over the left edge of the shirt. Plain jacket or shirt alone
    # fails the color and coverage test.
    region = (X-dx>=615) & (X-dx<629) & (Y-dy>=398) & (Y-dy<424)
    r, g, b = frame[BOX][region].astype(np.int16).T
    return int(((r>210) & (g>128) & (b>78) & (r-g>45) & (g-b>19)).sum())


def displacement(current, reference, region, dx, dy):
    # Confirm the declared paper-pixel translation in the raster. Integer
    # screen offsets leave up to half a pixel of subpixel sampling error.
    y, x = region
    sx, sy = (round(d * mic.WIDTH / 1672) for d in (dx, dy))
    unaligned = mic.delta(current[region], reference[region])
    aligned = mic.delta(current[y+sy, x+sx], reference[region])
    return {"pixelsAt12": int((unaligned >= mic.VISIBLE).sum()),
            "meanDelta": round(float(unaligned.mean()), 3),
            "meanAligned": round(float(aligned.mean()), 3)}


def inspect(stage, before):
    files, trace = mic.frames(stage), mic.poses(stage)
    prior = mic.frames(before) if before else None
    if not trace or not {"arm", "step", "eyes", "lip", "lean", "lift", "singing"} <= trace[0].keys():
        raise ValueError("Expected the vocal poses.csv with lean, lift and singing")
    reference = mic.read(files[REF])
    empty = mic.read(stage/"empty.png") if (stage/"empty.png").exists() else mic.read(files[0])
    fixed_before = ~(UPPER | mic.ARM)
    fixed_before |= mic.HEAD | mic.SHAFT
    peak_empty, peak_rest = {k:0 for k in MIC}, {k:0 for k in MIC}
    spills, repeated, prior_diff, bad_trace, excursions, face_points = [], [], [], [], [], []
    movement, walk, mic_walk, skin, shifts, eye, lip = [], [], [], [], [], [], []
    expression_samples = {"eyes": [], "lip": []}
    refs = {(0,0):(REF, reference[BOX].copy())}
    tested = set()
    previous = older = walk_mask = None
    for f, path in enumerate(files):
        current = mic.read(path)
        row = trace[f]
        vocal = ARRIVAL <= f < STOP
        shift = (row["lean"], row["lift"])
        if (row["singing"] != int(vocal) or (row["step"] != 0) != (f < ARRIVAL)
                or (f >= ARRIVAL and row["arm"] != 3)
                or any(not d.is_integer() or abs(d)>7 for d in shift)
                or (not vocal and shift != (0,0))
                or (f >= STOP and (row["eyes"], row["lip"]) != (0,2))):
            bad_trace.append(row)
        if prior:
            event = mic.describe(mic.delta(current, mic.read(prior[f])),
                                 True if f < ARRIVAL else fixed_before, f)
            if event:
                prior_diff.append(event)

        if f <= ARRIVAL:
            bounds = mic.walker(f) if f < ARRIVAL else UPPER | mic.rect(480, 620, 768, 708)
            d = mic.delta(empty, current)
            event = mic.describe(d, ~(bounds | mic.WEATHER), f)
            if event:
                spills.append(event)
            if f < ARRIVAL:
                walk.append(int(np.count_nonzero(bounds & (d >= mic.VISIBLE))))
                event = mic.describe(d, mic.MIC_SOLID, f)
                if event:
                    mic_walk.append(event)
            if older is not None:
                cols = np.flatnonzero(walk_mask.any(0))
                if len(cols):
                    left = max(0, int(cols[0])-6)
                    part = np.s_[:, left:int(cols[-1])+7]
                    event = mic.islands(older[part], previous[part], current[part],
                                        (walk_mask & ~mic.WEATHER)[part], f-1, (left, 0), True)
                    if event:
                        excursions.append(event)
            walk_mask = bounds

        if f >= ARRIVAL:
            # Check legs, feet, floor shadow and scenery even across distinct
            # shifts. After stop every non-weather pixel must equal frame 152.
            d = mic.delta(reference, current)
            event = mic.describe(d, FIXED if vocal else ~mic.WEATHER, f)
            if event:
                spills.append(event)
            for name, idx in MIC_INDEX.items():
                peak_empty[name] = max(peak_empty[name], int(mic.delta(current[idx], empty[idx]).max()))
                peak_rest[name] = max(peak_rest[name], int(d[idx].max()))
            skin.append(chest(current, *shift))
            if vocal:
                shifts.append(shift)
                eye.append(int(row["eyes"]>0))
                lip.append(int(row["lip"]))
            if shift not in tested and all(abs(d)<=7 for d in shift):
                tested.add(shift)
                movement.append(dict(frame=f, shift=shift,
                                     hair=displacement(current, reference, HAIR, *shift),
                                     coat=displacement(current, reference, COAT, *shift)))

            # Within a shift, every pixel must repeat exactly except the
            # particular channels whose rendered pose actually changed.
            pixels = current[BOX]
            eyes, lips = expression(*shift)
            keys = [(shift, np.ones_like(eyes), "body"),
                    ((shift, "eyes", row["eyes"]>0), eyes, "eyes"),
                    ((shift, "lip", row["lip"]), lips, "lip")]
            for key, mask, channel in keys:
                if key not in refs:
                    refs[key] = (f, pixels.copy())
                    continue
                original, prior_pixels = refs[key]
                if f == original:
                    continue
                diff = mic.delta(pixels, prior_pixels)
                if channel == "body":
                    mask = ~(eyes | lips)
                    for feature, region in (("eyes", eyes), ("lip", lips)):
                        cue = int(row[feature])
                        old = int(trace[original][feature])
                        if feature == "eyes":
                            cue, old = int(cue>0), int(old>0)
                        if cue == old:
                            continue
                        expression_samples[feature].append(int(np.count_nonzero(diff[region]>=mic.VISIBLE)))
                        for group in components(region & (diff>=4)):
                            if len(group) <= 4 and max(diff[y,x] for x,y in group) >= mic.VISIBLE:
                                face_points.append(dict(frame=f, reference=original, region=feature,
                                    pixels=[[x+LEFT,y+TOP,int(diff[y,x])] for x,y in group]))
                event = mic.describe(diff, mask, f, (LEFT,TOP))
                if event:
                    repeated.append(dict(event, reference=original, channel=channel))
            if f >= ARRIVAL+2:
                # A whole moving head has high-contrast details. Require a
                # sparse local neighborhood to call a brief return a flash.
                event = mic.islands(older[BOX], previous[BOX], current[BOX], UPPER[BOX],
                                    f-1, (LEFT,TOP), True)
                if event:
                    excursions.append(event)
        older, previous = previous, current

    def changes(values):
        return sum(a != b for a, b in zip(values, values[1:]))

    diverse = len(set(shifts)) >= 3 and all(len(set(axis)) >= 2 for axis in zip(*shifts))
    motion_ok = all(m[k]["pixelsAt12"] >= 30 and m[k]["meanAligned"] < m[k]["meanDelta"]
                    for m in movement if m["shift"] != (0,0) for k in ("hair","coat"))
    checks = {
        "poseTrace": not bad_trace, "walkVisible": max(walk)>12000,
        "walkMic": not any(r["at12"] for r in mic_walk),
        "fixedRoomFeetAndRest": not spills, "sameShiftStable": not repeated,
        "handOnHeart": min(skin)>=100, "micUncovered": max(peak_empty.values())<mic.VISIBLE,
        "micFixed": max(peak_rest.values())==0,
        "leanAndLift": diverse and changes(shifts)>=4 and motion_ok,
        "facialDiversity": set(eye)=={0,1} and set(lip)=={0,1,2} and changes(lip)>=4
                            and all(min(samples,default=0)>=30 for samples in expression_samples.values()),
        "noIsolatedFlashes": not excursions and not face_points,
    }
    if prior:
        checks["walkAndFixedVsBefore"] = not prior_diff
    return {"pass": all(checks.values()), "failures":[k for k,v in checks.items() if not v],
            "stage":str(stage), "before":str(before) if before else None, "checks":checks,
            "walkFrames":len(walk), "singingFrames":len(shifts), "restFrames":len(files)-STOP,
            "motion":{"shifts":len(set(shifts)), "transitions":changes(shifts),
                      "eyeChanges":changes(eye), "lipChanges":changes(lip),
                      "minChestSkin":min(skin), "maxChestSkin":max(skin)},
            "micDeltaFromEmpty":peak_empty, "micDeltaFromRest":peak_rest, "movement":movement,
            "sameShiftExpressionPixels":expression_samples,
            "unexpected":spills, "sameShiftDifferences":repeated, "facePoints":face_points,
            "flashes":excursions, "traceErrors":bad_trace, "vsBefore":prior_diff}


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
    for k in ("motion", "micDeltaFromEmpty", "micDeltaFromRest"):
        print(k, result[k])
    for k in ("unexpected", "sameShiftDifferences", "facePoints", "flashes", "traceErrors", "vsBefore"):
        if k != "vsBefore" or args.before:
            print(k, len(result[k]), *result[k][:2])
    raise SystemExit(0 if result["pass"] else 1)


if __name__ == "__main__":
    main()
