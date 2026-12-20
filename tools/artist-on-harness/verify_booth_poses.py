"""Check isolated vocal expressions. Run verify_booth_poses.py DIR after capture.

DIR/poses/LV1..3/{native,wide,small}-{base,blink,close,half}.png are RGB24.
Report coordinates are zero-based screen pixels, measured from upper left.
"""
import argparse
import json
from pathlib import Path

import numpy as np

from verify_rooms import SIZES, SUPPORT, VISIBLE, delta, isolated_points, read


def check(folder, size):
    w, h = SIZES[size]
    scale = min(w/1672, h/941)
    # Full painting fitted centrally, including the two side margins.
    x = 836 + (np.arange(w)+.5-w/2)/scale
    y = 470.5 + (np.arange(h)+.5-h/2)/scale
    l, r = x.searchsorted([777, 888])
    t, b = y.searchsorted([223, 329])
    x, y = x[None, l:r], y[t:b, None]
    origin = (int(l), int(t))
    face = np.s_[t:b, l:r]
    errors, metrics = [], {}

    def inspect(label, mask):
        count = int(np.count_nonzero(mask))
        if count:
            j, i = np.argwhere(mask)[0]
            errors.append(dict(check=label, pixels=count, xy=[int(l+i), int(t+j)]))
        return count

    def load(name):
        return read(folder/f"{size}-{name}.png", (w, h))

    def local(cx, cy, cos, sin):
        return cos*(x-cx)-sin*(y-cy), sin*(x-cx)+cos*(y-cy)

    eyes = {}
    for key, cx, cy, reach in (("near", 814.5, 271.6, 17.7), ("far", 856.4, 254.6, 9.9)):
        u, v = local(cx, cy, .94, .342)
        eyes[key] = (u/reach, v, (abs(u) < reach+2.5) & (abs(v) < 16.5))
    lids = eyes["near"][2] | eyes["far"][2]
    u, v = local(848, 286, .934, .357)
    lips = (u > -19.5) & (u < 17.5) & (v > -5.8) & (v < 20.7)
    # Keep even antialiasing off the cheek and the fixed jawline.
    cheek = (x > 798) & (x < 826) & (y > 291) & (y < 304)
    contour = (x > 871) | ((x > 830) & (y > 310)) | ((x > 855) & (y > 294) & (x+.74*(y-293) > 870.5))
    base = load("base")
    diffs, poses = {}, {"base": base[face].copy()}
    for name in ("blink", "close", "half"):
        img = load(name)
        poses[name] = img[face].copy()
        full = delta(base, img)
        d = diffs[name] = full[face].copy()
        full[face] = 0
        outside = int(np.count_nonzero(full))
        if outside:
            j, i = np.unravel_index(full.argmax(), full.shape)
            errors.append(dict(check=name+".outsideFace", pixels=outside, xy=[int(i), int(j)]))
        mask = lids if name == "blink" else lips
        spill = inspect(name+".spill", (d > 0) & ~mask)
        fixed = inspect(name+".cheekOrContour", (d > 0) & (cheek | contour))
        dust = isolated_points(d, d >= SUPPORT, origin)
        if dust:
            errors.append(dict(check=name+".isolated", **dust))
        metrics[name] = dict(changed=int(np.count_nonzero(d)), outside=outside+spill,
                             cheekOrContour=fixed, dust=dust)
    overlap = inspect("overlap", (diffs["blink"] > 0) & ((diffs["close"] > 0) | (diffs["half"] > 0)))

    for key, (ex, ey, area) in eyes.items():
        # The curved lash is expected to stay dark. Inspect both sides of it
        # in the iris core, away from the antialiased lid and hair edges.
        core = (abs(ex) < .65) & (abs(ey) < 9) & (abs(ey-(3.9-4.4*ex*ex)) > 2.6)
        blink = poses["blink"]
        dark = inspect(key+".pupil", core & (blink[..., 0] < 150))
        glint = inspect(key+".glint", core & (blink[..., 1] > 188) & (blink[..., 2] > 120))
        changed = int(np.count_nonzero(area & (diffs["blink"] >= VISIBLE)))
        if changed < 55*scale**2:
            errors.append(dict(check=key+".inactive", pixels=changed))
        metrics[key] = dict(changedAt12=changed, pupilResidue=dark, highlightResidue=glint)

    teeth = poses["close"]
    white = inspect("closed.teeth", lips & (teeth[..., 1] > 188) & (teeth[..., 2] > 120))
    openings = {}
    for name in ("base", "half", "close"):
        # Skin has a much higher green component than the oral cavity.
        openings[name] = int(np.count_nonzero((abs(u) < 12) & (v > -1) & (v < 16) &
                                              (poses[name][..., 1] < 118)))
    if not openings["base"] > openings["half"] > openings["close"]:
        errors.append(dict(check="mouth.openingOrder", pixels=openings))
    return dict(failures=errors, metrics=metrics, overlap=overlap, closedTeeth=white, openingPixels=openings)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    args = parser.parse_args()
    rows, failed = {}, []
    for level in ("LV1", "LV2", "LV3"):
        for size in SIZES:
            name = f"{level}.{size}"
            try:
                row = check(args.folder/"poses"/level, size)
            except (OSError, ValueError) as exc:
                row = {"failures": [str(exc)]}
            rows[name] = row
            if row["failures"]:
                failed.append(name)
            print(name, row["failures"] or "PASS", row.get("openingPixels"))
    report = {"pass": not failed, "failures": failed, "results": rows}
    (args.folder/"poses.json").write_text(json.dumps(report, indent=2)+"\n", encoding="utf-8")
    raise SystemExit(1 if failed else 0)


if __name__ == "__main__":
    main()
