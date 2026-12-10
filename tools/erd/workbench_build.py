# Builds the MySQL Workbench model (ERD.mwb) from docs/05-data/schema.sql inside MySQL Workbench 8.0.
# Runs as a Workbench script; paths come from environment variables (see workbench_build.cmd):
#   ERD_SQL      schema.sql            ERD_LAYOUT  layout.json (table columns, left to right)
#   ERD_MWB      output .mwb           ERD_LOG     log file
#   ERD_POS      table positions (wb_layout.js)   ERD_SHIFTS  middle-segment corrections (wb_fix.py)
#
# 1. Workbench 8.0's SQL import cannot read generated columns, so they (and the unique keys that use them)
#    are taken out of the script before the import and added to the model afterwards.
# 2. Every table is placed by layout.json: agency in the middle, the tables that point at it in the columns
#    right beside it, every other table one column away from the tables it links to. Inside a column the
#    order is tuned so linked tables sit at the same height, which keeps relationship lines short.
import grt, json, os, re, traceback

SQL, LAYOUT, MWB, LOGF = (os.environ[k] for k in ("ERD_SQL", "ERD_LAYOUT", "ERD_MWB", "ERD_LOG"))
COL_GAP = int(os.environ.get("ERD_COL_GAP", "170"))   # corridor between table columns
ROW_GAP = int(os.environ.get("ERD_ROW_GAP", "46"))    # gap between tables in one column
MARGIN = 60

LOG = open(LOGF, "w", encoding="utf-8")
def log(*a):
    LOG.write(" ".join(str(x) for x in a) + "\n"); LOG.flush()

def split_generated(sql):
    """Remove generated columns and the unique keys that use them. Returns (sql, columns, keys)."""
    gen, keys = [], []
    out = []
    for m in re.finditer(r"CREATE TABLE `(\w+)` \((.*?)\n\) ENGINE=InnoDB;", sql, re.S):
        out.append((m.start(), m.end(), m.group(1), m.group(2)))
    pieces, last = [], 0
    for start, end, table, body in out:
        names = []
        def col(mm):
            names.append(mm.group(1))
            prev = re.findall(r"^\s*`(\w+)` ", body[:mm.start()], re.M)
            gen.append({"table": table, "name": mm.group(1), "type": mm.group(2), "after": prev[-1] if prev else None,
                        "expr": " ".join(mm.group(3).split()), "storage": mm.group(4)})
            return ""
        new = re.sub(r"\n\s*`(\w+)` (\w+) GENERATED ALWAYS AS\s*\((.*?)\)\s*(STORED|VIRTUAL),", col, body, flags=re.S)
        def key(mm):
            cols = re.findall(r"`(\w+)`", mm.group(2))
            if any(c in names for c in cols):
                keys.append({"table": table, "name": mm.group(1), "cols": cols})
                return ""
            return mm.group(0)
        new = re.sub(r"\n\s*UNIQUE KEY `(\w+)` \(([^)]*)\),", key, new)
        pieces.append(sql[last:start] + sql[start:end].replace(body, new))
        last = end
    pieces.append(sql[last:])
    return "".join(pieces), gen, keys

class Done(Exception):
    pass

def rect(f):
    return {"l": f.left, "t": f.top, "r": f.left + f.width, "b": f.top + f.height,
            "cx": f.left + f.width / 2.0, "cy": f.top + f.height / 2.0}

def side(A, x, y):
    """Side of A crossed by the line from A's centre to (x, y), the way Workbench picks it."""
    dx, dy = x - A["cx"], y - A["cy"]
    hw, hh = (A["r"] - A["l"]) / 2.0, (A["b"] - A["t"]) / 2.0
    tx = hw / abs(dx) if dx else float("inf")
    ty = hh / abs(dy) if dy else float("inf")
    if tx <= ty:
        return "R" if dx >= 0 else "L"
    return "B" if dy >= 0 else "T"

def spread_middle_segments(dg, log):
    """Give each middle segment a lane where it does not run on top of a line from another table.
    Workbench spreads the lines that meet one side of a table evenly along that side (ordered by where
    the other table is), so legs are computed at those points. L-shaped lines and the legs of Z-shaped
    lines are fixed obstacles; only the middle segment of a Z can move (middleSegmentOffset)."""
    conns = list(dg.connections)
    ends = {}   # (figure id, side) -> [(other centre, connection, is_start)]
    info = {}
    for c in conns:
        A, B = rect(c.startFigure), rect(c.endFigure)
        sa, sb = side(A, B["cx"], B["cy"]), side(B, A["cx"], A["cy"])
        info[c.__id__] = (A, B, sa, sb)
        ends.setdefault((c.startFigure.__id__, sa), []).append(((B["cx"], B["cy"]), c, True))
        ends.setdefault((c.endFigure.__id__, sb), []).append(((A["cx"], A["cy"]), c, False))
    anchor = {}
    for (fid, sd), lst in ends.items():
        R = rect(lst[0][1].startFigure if lst[0][2] else lst[0][1].endFigure)
        lst.sort(key=lambda e: e[0][1] if sd in "LR" else e[0][0])
        n = len(lst)
        for k, (_, c, is_start) in enumerate(lst):
            f = (k + 1.0) / (n + 1.0)
            if sd in "LR":
                pt = (R["r"] if sd == "R" else R["l"], R["t"] + f * (R["b"] - R["t"]))
            else:
                pt = (R["l"] + f * (R["r"] - R["l"]), R["b"] if sd == "B" else R["t"])
            anchor[(c.__id__, is_start)] = pt
    fixed, movable = [], []
    for c in conns:
        A, B, sa, sb = info[c.__id__]
        parent = c.endFigure.table.name
        p, q = anchor[(c.__id__, True)], anchor[(c.__id__, False)]
        ha, hb = sa in "LR", sb in "LR"
        if ha and hb:
            mx = (p[0] + q[0]) / 2.0
            movable.append(["V", mx, min(p[1], q[1]), max(p[1], q[1]), parent, c, min(p[0], q[0]), max(p[0], q[0])])
            fixed.append(("H", p[1], min(p[0], mx), max(p[0], mx), parent))
            fixed.append(("H", q[1], min(q[0], mx), max(q[0], mx), parent))
        elif not ha and not hb:
            my = (p[1] + q[1]) / 2.0
            movable.append(["H", my, min(p[0], q[0]), max(p[0], q[0]), parent, c, min(p[1], q[1]), max(p[1], q[1])])
            fixed.append(("V", p[0], min(p[1], my), max(p[1], my), parent))
            fixed.append(("V", q[0], min(q[1], my), max(q[1], my), parent))
        elif ha:   # sideways out of the start, into the end from top/bottom
            fixed.append(("H", p[1], min(p[0], q[0]), max(p[0], q[0]), parent))
            fixed.append(("V", q[0], min(p[1], q[1]), max(p[1], q[1]), parent))
        else:
            fixed.append(("V", p[0], min(p[1], q[1]), max(p[1], q[1]), parent))
            fixed.append(("H", q[1], min(p[0], q[0]), max(p[0], q[0]), parent))
    def clash(o, kind, pos, lo, hi, parent):
        return o[0] == kind and o[4] != parent and abs(o[1] - pos) < 10 and min(hi, o[3]) - max(lo, o[2]) > 4
    placed = list(fixed)
    moved = 0
    for m in sorted(movable, key=lambda m: -(m[3] - m[2])):
        kind, base, lo, hi, parent, c, room_lo, room_hi = m
        best = None
        for off in (0, 24, -24, 48, -48, 72, -72, 96, -96, 120, -120):
            pos = base + off
            if not (room_lo + 16 < pos < room_hi - 16):
                continue
            n = sum(1 for o in placed if clash(o, kind, pos, lo, hi, parent))
            if best is None or n < best[0]:
                best = (n, off, pos)
            if n == 0:
                break
        off, pos = (best[1], best[2]) if best else (0, base)
        c.middleSegmentOffset = off
        moved += off != 0
        placed.append((kind, pos, lo, hi, parent))
    left = sum(1 for i, a in enumerate(placed) for b in placed[i + 1:] if clash(a, b[0], b[1], b[2], b[3], b[4]))
    log("middle segments", len(movable), "moved", moved, "overlaps left", left)

o_kind = [None]

def finish(model, wbm, log):
    # draw a hop where two relationship lines cross
    model.options["useglobal"] = 0
    model.options["workbench.physical.Diagram:DrawLineCrossings"] = 1
    grt.root.wb.options.options["workbench.physical.Diagram:DrawLineCrossings"] = 1
    log("saved", wbm.saveModelAs(MWB), MWB)

try:
    src = open(SQL, encoding="utf-8").read()
    sql, gen, keys = split_generated(src)
    log("generated columns", [(g["table"], g["name"]) for g in gen], "keys", [k["name"] for k in keys])

    wbm = grt.modules.Workbench
    wbm.newDocument()
    model = grt.root.wb.doc.physicalModels[0]
    cat = model.catalog
    errors = grt.modules.MysqlSqlFacade.parseSqlScriptString(cat, sql)
    sch = [s for s in cat.schemata if s.name == "music_agency_erd"][0]
    for s in list(cat.schemata):
        if s is not sch and len(s.tables) == 0:
            cat.schemata.remove(s)
    cat.defaultSchema = sch
    tables = {t.name: t for t in sch.tables}
    log("parse errors", errors, "tables", len(tables), "fks", sum(len(t.foreignKeys) for t in sch.tables))

    # put the generated columns and their unique keys back
    for g in gen:
        t = tables[g["table"]]
        c = grt.classes.db_mysql_Column()
        c.owner = t
        c.name = c.oldName = g["name"]
        c.setParseType(g["type"], cat.simpleDatatypes)
        c.isNotNull = 0
        c.generated = 1
        c.expression = g["expr"]
        c.generatedStorage = g["storage"]
        pos = [i for i, x in enumerate(t.columns) if x.name == g["after"]][0] + 1
        t.columns.insert(pos, c)
    for k in keys:
        t = tables[k["table"]]
        ix = grt.classes.db_mysql_Index()
        ix.owner = t
        ix.name = ix.oldName = k["name"]
        ix.indexType = "UNIQUE"
        ix.unique = 1
        for cn in k["cols"]:
            ic = grt.classes.db_mysql_IndexColumn()
            ic.owner = ix
            ic.referencedColumn = [x for x in t.columns if x.name == cn][0]
            ix.columns.append(ic)
        t.indices.append(ix)
    log("columns", sum(len(t.columns) for t in sch.tables), "indices", sum(len(t.indices) for t in sch.tables))

    # diagram with every table
    grt.modules.WbModel.createDiagramWithCatalog(model, cat)
    dg = model.diagrams[-1]
    dg.name = "ERD"
    fig = {f.table.name: f for f in dg.figures}

    # ---- sizes as Workbench draws them (input for wb_layout.js) ----
    json.dump({t: [fig[t].left, fig[t].top, fig[t].width, fig[t].height] for t in tables}, open(LOGF + ".sizes.json", "w"))

    POS = os.environ.get("ERD_POS")
    if POS:
        # positions found by wb_layout.js
        pos = json.load(open(POS, encoding="utf-8"))
        for t, (l, tp) in pos["tables"].items():
            fig[t].left, fig[t].top = l, tp
        dg.width, dg.height = pos["size"]
        spread_middle_segments(dg, log)
        SHIFTS = os.environ.get("ERD_SHIFTS")
        if SHIFTS and os.path.exists(SHIFTS):
            # corrections measured on the diagram Workbench actually drew (wb_overlaps.py + wb_fix.py)
            sh = json.load(open(SHIFTS, encoding="utf-8"))
            n = 0
            for c in dg.connections:
                # "fk:<name>" picks one relationship; "tableA|tableB" (sorted) picks the lines between two tables
                k = "|".join(sorted([c.startFigure.table.name, c.endFigure.table.name]))
                for key in ("fk:" + c.foreignKey.name, k):
                    if key in sh:
                        c.middleSegmentOffset = c.middleSegmentOffset + sh[key]; n += 1
                        break
            log("shifts applied", n)
        finish(model, wbm, log)
        raise Done()

    # ---- layout ----
    cols = json.load(open(LAYOUT, encoding="utf-8"))
    assert sorted(sum(cols, [])) == sorted(tables), set(sum(cols, [])) ^ set(tables)
    nb = {t: [] for t in tables}
    for t in sch.tables:
        for fk in t.foreignKeys:
            nb[t.name].append(fk.referencedTable.name); nb[fk.referencedTable.name].append(t.name)
    h = {t: fig[t].height for t in tables}
    w = {t: fig[t].width for t in tables}
    def centres():
        y = {}
        for c in cols:
            acc = -(sum(h[t] + ROW_GAP for t in c) - ROW_GAP) / 2.0
            for t in c:
                y[t] = acc + h[t] / 2.0; acc += h[t] + ROW_GAP
        return y
    for _ in range(25):
        y = centres()
        for c in cols:
            def bary(t):
                n = [y[x] for x in nb[t] if x != t]
                return sum(n) / len(n) if n else y[t]
            b = {t: bary(t) for t in c}
            c.sort(key=lambda t: b[t])
    y = centres()
    colw = [max(w[t] for t in c) for c in cols]
    xs, x = [], MARGIN
    for i, c in enumerate(cols):
        xs.append(x); x += colw[i] + COL_GAP
    top = min(y[t] - h[t] / 2.0 for t in tables)
    for i, c in enumerate(cols):
        for t in c:
            fig[t].left = xs[i] + (colw[i] - w[t]) / 2.0        # centred in its column
            fig[t].top = y[t] - h[t] / 2.0 - top + MARGIN
    dg.width = x - COL_GAP + MARGIN
    dg.height = max(fig[t].top + h[t] for t in tables) + MARGIN
    log("layout", json.dumps(cols), "size", dg.width, dg.height)
    json.dump({t: [fig[t].left, fig[t].top, w[t], h[t]] for t in tables}, open(LOGF + ".pos.json", "w"))

    finish(model, wbm, log)
except Done:
    pass
except Exception:
    log(traceback.format_exc())
LOG.close()
