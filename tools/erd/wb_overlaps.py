# Reads a diagram exported by Workbench as SVG (workbench_export.py with ERD_SVG) and lists relationship
# lines that run on top of each other, so they can be moved apart with middleSegmentOffset.
# usage: python wb_overlaps.py <diagram.svg> <sizes.json> <positions.json> [out.json]
#   sizes.json / positions.json: table sizes and positions in diagram units (to tell which line joins which tables)
import json, math, re, sys

svg_path, sizes_path, pos_path = sys.argv[1:4]
out_path = sys.argv[4] if len(sys.argv) > 4 else None
svg = open(svg_path, encoding="utf-8").read()
body = svg[svg.index("</defs>"):]
sizes = json.load(open(sizes_path, encoding="utf-8"))
pos = json.load(open(pos_path, encoding="utf-8"))["tables"]

def matrix(attrs):
    m = re.search(r"matrix\(([^)]*)\)", attrs.get("transform", ""))
    return [float(v) for v in m.group(1).split(",")] if m else [1, 0, 0, 1, 0, 0]

def points(d, M):
    """Vertices of a path made of M/L (and hop arcs C, kept by their end points), mapped by M."""
    toks = re.findall(r"[MLCZ]|-?[\d.]+(?:e-?\d+)?", d)
    pts, i, cmd = [], 0, None
    while i < len(toks):
        t = toks[i]
        if t in "MLCZ":
            cmd = t; i += 1
            if t == "M" and pts:
                pts.append(None)   # a new sub-path
            continue
        n = 6 if cmd == "C" else 2
        vals = [float(v) for v in toks[i:i + n]]; i += n
        x, y = vals[-2], vals[-1]
        pts.append((M[0] * x + M[2] * y + M[4], M[1] * x + M[3] * y + M[5]))
    return pts

items = []
for p in re.findall(r"<path ([^>]*)/>", body):
    a = dict(re.findall(r'([\w-]+)="([^"]*)"', p))
    items.append((a, points(a.get("d", ""), matrix(a))))

# table boxes in SVG units: white-filled, grey-bordered rounded rectangles (one per table)
boxes = []
for a, pts in items:
    if a.get("fill", "").startswith("rgb(100%") and a.get("stroke", "").startswith("rgb(50%"):
        xs = [q[0] for q in pts if q]; ys = [q[1] for q in pts if q]
        boxes.append((min(xs), min(ys), max(xs), max(ys)))
# map SVG boxes to tables through their positions (same order after sorting by top-left)
def key(b): return (round(b[1] / 5), round(b[0] / 5))
tabs = sorted(pos, key=lambda t: (pos[t][1], pos[t][0]))
# scale from diagram units to SVG units
ys_d = sorted(pos[t][1] for t in pos); ys_s = sorted(b[1] for b in boxes)
xs_d = sorted(pos[t][0] for t in pos); xs_s = sorted(b[0] for b in boxes)
sx = (xs_s[-1] - xs_s[0]) / (xs_d[-1] - xs_d[0]); ox = xs_s[0] - xs_d[0] * sx
sy = (ys_s[-1] - ys_s[0]) / (ys_d[-1] - ys_d[0]); oy = ys_s[0] - ys_d[0] * sy
rect = {}
for t in pos:
    l, tp = pos[t][0] * sx + ox, pos[t][1] * sy + oy
    rect[t] = (l, tp, l + sizes[t][2] * sx, tp + sizes[t][3] * sy)

def near_table(pt):
    best = None
    for t, (l, tp, r, b) in rect.items():
        dx = max(l - pt[0], 0, pt[0] - r); dy = max(tp - pt[1], 0, pt[1] - b)
        dd = math.hypot(dx, dy)
        if best is None or dd < best[0]:
            best = (dd, t)
    return best

# relationship lines: black, unfilled, long
lines = []
for a, pts in items:
    if a.get("fill") != "none" or not a.get("stroke", "").startswith("rgb(0%"):
        continue
    poly = [q for q in pts if q]
    if len(poly) < 2:
        continue
    length = sum(abs(poly[i + 1][0] - poly[i][0]) + abs(poly[i + 1][1] - poly[i][1]) for i in range(len(poly) - 1))
    if length < 25:
        continue   # crow's feet and bars
    e1, e2 = near_table(poly[0]), near_table(poly[-1])
    segs = []
    for i in range(len(poly) - 1):
        (x1, y1), (x2, y2) = poly[i], poly[i + 1]
        if abs(x1 - x2) < 0.8 and abs(y1 - y2) > 1.5:
            segs.append(("V", (x1 + x2) / 2, min(y1, y2), max(y1, y2)))
        elif abs(y1 - y2) < 0.8 and abs(x1 - x2) > 1.5:
            segs.append(("H", (y1 + y2) / 2, min(x1, x2), max(x1, x2)))
    # merge consecutive collinear pieces split by hops
    merged = []
    for s in segs:
        if merged and merged[-1][0] == s[0] and abs(merged[-1][1] - s[1]) < 0.8 and s[2] - merged[-1][3] < 12:
            merged[-1] = (s[0], s[1], merged[-1][2], max(merged[-1][3], s[3]))
        else:
            merged.append(s)
    lines.append({"tables": sorted([e1[1], e2[1]]), "dash": "stroke-dasharray" in a, "segs": merged, "gap": round(max(e1[0], e2[0]), 1)})

# from here on everything is in diagram px
def to_diagram(seg):
    k, at, lo, hi = seg
    if k == "V":
        return (k, (at - ox) / sx, (lo - oy) / sy, (hi - oy) / sy)
    return (k, (at - oy) / sy, (lo - ox) / sx, (hi - ox) / sx)
for l in lines:
    l["segs"] = [to_diagram(s) for s in l["segs"]]

NEAR = 7.0   # diagram px: lines closer than this read as one
over = []
for i in range(len(lines)):
    for j in range(i + 1, len(lines)):
        for s in lines[i]["segs"]:
            for u in lines[j]["segs"]:
                if s[0] == u[0] and abs(s[1] - u[1]) < NEAR and min(s[3], u[3]) - max(s[2], u[2]) > 3:
                    over.append({"a": lines[i]["tables"], "b": lines[j]["tables"], "kind": s[0],
                                 "at": round(s[1], 1), "len": round(min(s[3], u[3]) - max(s[2], u[2]), 1),
                                 "a_mid": len(lines[i]["segs"]) >= 3 and s == lines[i]["segs"][len(lines[i]["segs"]) // 2],
                                 "b_mid": len(lines[j]["segs"]) >= 3 and u == lines[j]["segs"][len(lines[j]["segs"]) // 2]})
def through(seg, own):
    k, at, lo, hi = seg
    n = []
    for t in pos:
        if t in own:
            continue
        l, tp, r, b = pos[t][0], pos[t][1], pos[t][0] + sizes[t][2], pos[t][1] + sizes[t][3]
        if k == "V" and l + 2 < at < r - 2 and min(hi, b) - max(lo, tp) > 4:
            n.append(t)
        if k == "H" and tp + 2 < at < b - 2 and min(hi, r) - max(lo, l) > 4:
            n.append(t)
    return n
thru = [(l["tables"], t) for l in lines for sg in l["segs"] for t in through(sg, l["tables"])]
print("lines", len(lines), "overlaps", len(over), "through tables", len(thru))
for a, t in thru:
    print("  through", t, ":", " / ".join(a))
for o in over:
    print(" ", o["kind"], o["at"], "len", o["len"], " / ".join(o["a"]), "(mid)" if o["a_mid"] else "", "<->", " / ".join(o["b"]), "(mid)" if o["b_mid"] else "")
if out_path:
    json.dump({"lines": lines, "overlaps": over}, open(out_path, "w"), ensure_ascii=False, indent=1)
