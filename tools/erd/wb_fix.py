# Moves the middle segment of Workbench relationship lines (Z-shaped lines) to places where they neither run
# on top of another line nor through a table, using the geometry Workbench actually drew (wb_overlaps.py json).
# usage: python wb_fix.py <overlaps.json> <sizes.json> <positions.json> <out_shifts.json>
#   out_shifts.json: {"childTable|parentTable": shift_in_diagram_px}  (added to middleSegmentOffset)
import json, sys

ov_path, sizes_path, pos_path, out_path = sys.argv[1:5]
d = json.load(open(ov_path, encoding="utf-8"))
sizes = json.load(open(sizes_path, encoding="utf-8"))
pos = json.load(open(pos_path, encoding="utf-8"))["tables"]
NEAR = 7.0

# everything in diagram px
lines = []
for l in d["lines"]:
    segs = [list(x) for x in l["segs"]]
    lines.append({"tables": l["tables"], "segs": segs})
rect = {t: (pos[t][0], pos[t][1], pos[t][0] + sizes[t][2], pos[t][1] + sizes[t][3]) for t in pos}
def through(seg, own):
    k, at, lo, hi = seg
    n = 0
    for t, (l, tp, r, b) in rect.items():
        if t in own:
            continue
        if k == "V" and l + 2 < at < r - 2 and min(hi, b) - max(lo, tp) > 4:
            n += 1
        if k == "H" and tp + 2 < at < b - 2 and min(hi, r) - max(lo, l) > 4:
            n += 1
    return n

def clashes(li, segs):
    n = 0
    for j, o in enumerate(lines):
        if j == li:
            continue
        for s in segs:
            for u in o["segs"]:
                if s[0] == u[0] and abs(s[1] - u[1]) < NEAR and min(s[3], u[3]) - max(s[2], u[2]) > 3:
                    n += 1
    return n

def shifted(segs, k, delta):
    """Move segment k (the middle one) by delta and stretch its neighbours."""
    out = [list(s) for s in segs]
    m = out[k]
    m[1] += delta
    for nb in (k - 1, k + 1):
        if 0 <= nb < len(out):
            s = out[nb]
            # the neighbour ends where the middle segment is
            if abs(s[2] - (m[1] - delta)) < abs(s[3] - (m[1] - delta)):
                s[2] = m[1]
            else:
                s[3] = m[1]
            s[2], s[3] = min(s[2], s[3]), max(s[2], s[3])
    return out

def score(li, segs):
    return clashes(li, segs) * 10 + sum(through(s, lines[li]["tables"]) for s in segs) * 25

shifts = {}
for rnd in range(3):
    order = sorted(range(len(lines)), key=lambda i: -score(i, lines[i]["segs"]))
    for li in order:
        l = lines[li]
        segs = l["segs"]
        base = score(li, segs)
        if base == 0 or len(segs) < 3:
            continue
        k = len(segs) // 2
        lo_lim = min(segs[k - 1][2], segs[k - 1][3]); hi_lim = max(segs[k + 1][2], segs[k + 1][3])
        lo_lim = min(segs[k - 1][2], segs[k + 1][2]); hi_lim = max(segs[k - 1][3], segs[k + 1][3])
        best = (base, 0)
        for step in range(1, 16):
            for sign in (1, -1):
                delta = sign * step * 18
                if not (lo_lim + 15 < segs[k][1] + delta < hi_lim - 15):
                    continue
                sc = score(li, shifted(segs, k, delta))
                if sc < best[0] or (sc == best[0] and abs(delta) < abs(best[1])):
                    best = (sc, delta)
        if best[1]:
            l["segs"] = shifted(segs, k, best[1])
            key = "|".join(l["tables"])
            shifts[key] = shifts.get(key, 0) + best[1]

left = sum(score(i, l["segs"]) for i, l in enumerate(lines))
bad = [(l["tables"], score(i, l["segs"])) for i, l in enumerate(lines) if score(i, l["segs"])]
print("shifts", shifts, "problems left (predicted)", bad)
# add to the corrections already applied to this build
import os
total = json.load(open(out_path, encoding="utf-8")) if os.path.exists(out_path) else {}
for k, v in shifts.items():
    total[k] = total.get(k, 0) + v
json.dump(total, open(out_path, "w"), indent=1)
print("total shifts", total)
