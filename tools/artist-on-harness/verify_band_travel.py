"""Verify walk / arrival / release captures produced by Solo.ps1 -Band."""
import json
import sys
from pathlib import Path

import numpy as np

from verify_band import SIZES, VISIBLE, SUPPORT, MAX_LOCAL, delta, dust, local_count, projection, read

SIZE = SIZES["wide"]
TRAVEL = (14, 17, 20, 27, 28, 31, 33, 189, 192, 198, 200, 203)


def verify(root):
    region, _, x, y = projection(SIZE)

    def image(name):
        return read(root / (name+".png"), SIZE)

    def frame(number):
        return image(f"frames/{number:03}")

    errors = []
    seats = {}
    for mode in ("ready", "seat"):
        empty = image(f"wide/{mode}00")
        full = image(f"wide/{mode}15")
        # The two complementary masks must cover exactly one full painting.
        # Allow one unit of quantization error in each composited RGB channel.
        target = empty.astype(np.int16)+full
        for k in range(8):
            a = image(f"wide/{mode}{k:02}")
            b = image(f"wide/{mode}{15-k:02}")
            worst = int(np.abs(a.astype(np.int16)+b-target).max())
            seats[mode+str(k)] = worst
            if worst>1:
                errors.append(f"{mode} {k} / {15-k} do not reconstruct the painting")
        # Each seat only replaces its own head. Also guard the adjacent
        # orange guitar body where the drummer's right shoe ends.
        faces = [(590,257,663,335), (395,428,454,489), (927,300,996,348), (1229,406,1284,467)]
        for i in range(4):
            solo = image(f"wide/{mode}{1<<i:02}")
            for j, face in enumerate(faces):
                ref = full if i==j else empty
                if delta(ref[region(face)],solo[region(face)]).any():
                    errors.append(f"{mode} seat {i} changed face {j}")
        drummer = image(f"wide/{mode}04")
        loc = region((1109,597,1132,633))
        if delta(drummer[loc],empty[loc]).any():
            errors.append(mode+" guitar leaks through the drummer")

    sky = {}
    for f in TRAVEL:
        name = f"travel/{f:03}-"
        ink, room = frame(f), image(name+"empty")
        silhouette = delta(ink,room)
        fragments = dust(silhouette,(0,0))
        # The same pose, first with and then without the musicians. Test
        # rain inside high-contrast opaque areas, away from their contour.
        inside = local_count(silhouette>24)==121
        behind = delta(image(name+"emptyWeather"),room)
        above = delta(image(name+"weather"),ink)
        hidden = int((behind[inside]>=VISIBLE).sum())
        leaked = int((above[inside]>=VISIBLE).sum())
        sky[f] = dict(behind=hidden, leaked=leaked, dust=fragments)
        if leaked or fragments:
            errors.append(f"walk {f} leaked={leaked} dust={fragments[:3]}")
    if sum(a["behind"] for a in sky.values())<1000:
        errors.append("weather did not change behind enough character pixels")

    # Screen-space controls for the shoe and trouser leg formerly sliced
    # off by the keyboard rack and the straight upper edge of the drums.
    probes = {}
    for f in (27,28,31,33):
        d = delta(frame(f),image(f"travel/{f:03}-empty"))
        area = d[480:532,365:412] if f<30 else d[338:368,808:880]
        probes[f] = int((area>24).sum())
        if probes[f]<(650 if f<30 else 400):
            errors.append(f"leg or shoe cut off at {f}")

    # Check the full clip, including entrances, pause, and exits. Exclude
    # the lit window and steam over the mug from the temporal detector.
    moving_sky = ((x>1236)&(y<292+.356*(x-1236))&(y>5+.23*(x-1236)))
    moving_sky[region((123,639,167,711))] = True
    older, previous = frame(0), frame(1)
    first = older
    ab = delta(older,previous)
    flashes = []
    for f in range(2,220):
        current = frame(f)
        bc = delta(previous,current)
        returns = (ab>=VISIBLE)&(bc>=VISIBLE)&(delta(older,current)<=3)&~moving_sky
        if returns.any():
            counts = local_count(np.maximum(ab,bc)>=SUPPORT)
            j,i = np.nonzero(returns&(counts<=MAX_LOCAL))
            if len(i):
                flashes.append([f-1, int(i[0]), int(j[0]), len(i)])
        older, previous, ab = previous, current, bc
    if flashes:
        errors.append(f"isolated frame changes {flashes[:3]}")
    # Ignore the outer doorway where the first sprite may be entering.
    center = region((250,340,1400,810))
    blank = image("wide/seat00")
    for index, plate in [(0,first), (219,previous)]:
        if (delta(plate,blank)[center] * ~moving_sky[center]).any():
            errors.append(f"room changed at {index}")
    return dict(frames=220, triples=218, flashes=flashes, weather=sky,
                complementarySeats=seats, silhouettePixels=probes, failures=errors)


if __name__ == "__main__":
    folder = Path(sys.argv[1])
    result = verify(folder)
    (folder/"travel.json").write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    print("Travel", result["failures"] or "PASS", "frames", result["frames"],
          "weather pairs",len(result["weather"]), "seat masks",2*len(result["complementarySeats"]))
    sys.exit(1 if result["failures"] else 0)
