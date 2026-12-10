// Finds table positions for the Workbench diagram (ERD.mwb) so that relationship lines stay clear.
// usage: node wb_layout.js <sizes.json> <full.json> <out.json> [seed]
//   sizes.json  {table: [left, top, width, height]}  (sizes as Workbench draws them; written by workbench_build.py)
//   full.json   gen_dot.py output (edges: child t, column c, parent ref)
//
// Workbench routes a relationship by itself: each end leaves through the side of its table that the line
// between the two table centres crosses, then goes straight, as an L, or as a Z with a middle segment.
// It does not avoid other tables. This script copies that rule and searches a grid placement (simulated
// annealing) where no line runs through another table, few lines bend or cross, and lines are short.
// It also gives every parent table its own lane in shared corridors (Workbench's middleSegmentOffset).
const fs = require('fs');
const [, , sizesPath, specPath, outPath, seedArg] = process.argv;
const sizes = JSON.parse(fs.readFileSync(sizesPath, 'utf8'));
const spec = JSON.parse(fs.readFileSync(specPath, 'utf8'));
const tables = Object.keys(sizes);
const W = Object.fromEntries(tables.map((t) => [t, sizes[t][2]]));
const H = Object.fromEntries(tables.map((t) => [t, sizes[t][3]]));
const edges = spec.edges.map((e) => ({ a: e.t, b: e.ref, key: `${e.t}.${e.c}` })); // a = child, b = parent

const NC = 9, NR = 8, GX = 130, GY = 60;
const HUB = 'agency', HUB_CELL = 4 * NC + 4; // the hub table stays in the middle cell
let seed = Number(seedArg || 1);
const rnd = () => ((seed = (seed * 1103515245 + 12345) % 2147483648) / 2147483648);

// ---------- geometry ----------
function place(cells) {
  const colW = Array(NC).fill(110), rowH = Array(NR).fill(60);
  cells.forEach((t, i) => { if (t) { const c = i % NC, r = Math.floor(i / NC); colW[c] = Math.max(colW[c], W[t]); rowH[r] = Math.max(rowH[r], H[t]); } });
  const xs = [0], ys = [0];
  for (let c = 1; c < NC; c++) xs.push(xs[c - 1] + colW[c - 1] + GX);
  for (let r = 1; r < NR; r++) ys.push(ys[r - 1] + rowH[r - 1] + GY);
  const R = {};
  cells.forEach((t, i) => {
    if (!t) return;
    const c = i % NC, r = Math.floor(i / NC);
    const l = xs[c] + (colW[c] - W[t]) / 2, tp = ys[r] + (rowH[r] - H[t]) / 2;
    R[t] = { l, t: tp, r: l + W[t], b: tp + H[t], cx: l + W[t] / 2, cy: tp + H[t] / 2 };
  });
  return { R, width: xs[NC - 1] + colW[NC - 1], height: ys[NR - 1] + rowH[NR - 1] };
}
// side of rect A crossed by the line from A's centre to point p: 'L','R','T','B'
function side(A, p) {
  const dx = p.x - A.cx, dy = p.y - A.cy, hw = (A.r - A.l) / 2, hh = (A.b - A.t) / 2;
  const tx = dx === 0 ? Infinity : hw / Math.abs(dx), ty = dy === 0 ? Infinity : hh / Math.abs(dy);
  if (tx <= ty) return dx >= 0 ? 'R' : 'L';
  return dy >= 0 ? 'B' : 'T';
}
const anchor = (A, s) => (s === 'L' ? { x: A.l, y: A.cy } : s === 'R' ? { x: A.r, y: A.cy } : s === 'T' ? { x: A.cx, y: A.t } : { x: A.cx, y: A.b });
function route(A, B) {
  const sa = side(A, { x: B.cx, y: B.cy }), sb = side(B, { x: A.cx, y: A.cy });
  const p = anchor(A, sa), q = anchor(B, sb);
  const ha = sa === 'L' || sa === 'R', hb = sb === 'L' || sb === 'R';
  let pts;
  if (ha && hb) { const mx = (p.x + q.x) / 2; pts = [p, { x: mx, y: p.y }, { x: mx, y: q.y }, q]; }
  else if (!ha && !hb) { const my = (p.y + q.y) / 2; pts = [p, { x: p.x, y: my }, { x: q.x, y: my }, q]; }
  else if (ha) pts = [p, { x: q.x, y: p.y }, q];
  else pts = [p, { x: p.x, y: q.y }, q];
  return { pts, kind: ha && hb ? 'HH' : !ha && !hb ? 'VV' : 'L' };
}
function segHitsRect(a, b, R, m) {
  const l = R.l - m, r = R.r + m, t = R.t - m, bt = R.b + m;
  if (a.y === b.y) return a.y > t && a.y < bt && Math.max(a.x, b.x) > l && Math.min(a.x, b.x) < r;
  return a.x > l && a.x < r && Math.max(a.y, b.y) > t && Math.min(a.y, b.y) < bt;
}

function cost(cells, detail) {
  const { R, width, height } = place(cells);
  let c = 0, through = 0, bends = 0, len = 0, cross = 0, overlap = 0;
  const segs = [];
  for (const e of edges) {
    const A = R[e.a], B = R[e.b];
    const { pts } = route(A, B);
    bends += pts.length - 2;
    for (let i = 0; i < pts.length - 1; i++) {
      const a = pts[i], b = pts[i + 1];
      len += Math.abs(a.x - b.x) + Math.abs(a.y - b.y);
      for (const t of tables) {
        if (t === e.a || t === e.b) continue;
        if (segHitsRect(a, b, R[t], 12)) through++;
      }
      segs.push({ a, b, parent: e.b, edge: e });
    }
  }
  for (let i = 0; i < segs.length; i++) for (let j = i + 1; j < segs.length; j++) {
    const s = segs[i], u = segs[j];
    if (s.edge === u.edge) continue;
    const sh = s.a.y === s.b.y, uh = u.a.y === u.b.y;
    if (sh === uh) {
      // collinear overlap of lines from different parents reads as one line
      if (s.parent === u.parent) continue;
      if (sh && Math.abs(s.a.y - u.a.y) < 6 && Math.min(Math.max(s.a.x, s.b.x), Math.max(u.a.x, u.b.x)) - Math.max(Math.min(s.a.x, s.b.x), Math.min(u.a.x, u.b.x)) > 6) overlap++;
      if (!sh && Math.abs(s.a.x - u.a.x) < 6 && Math.min(Math.max(s.a.y, s.b.y), Math.max(u.a.y, u.b.y)) - Math.max(Math.min(s.a.y, s.b.y), Math.min(u.a.y, u.b.y)) > 6) overlap++;
    } else {
      const h = sh ? s : u, v = sh ? u : s;
      if (v.a.x > Math.min(h.a.x, h.b.x) + 2 && v.a.x < Math.max(h.a.x, h.b.x) - 2 && h.a.y > Math.min(v.a.y, v.b.y) + 2 && h.a.y < Math.max(v.a.y, v.b.y) - 2) cross++;
    }
  }
  c = through * 10000 + overlap * 60 + cross * 120 + bends * 20 + len * 0.1 + (width + height) * 0.2;
  if (detail) return { c, through, overlap, cross, bends, len: Math.round(len), width: Math.round(width), height: Math.round(height), R };
  return c;
}

// ---------- search ----------
function anneal(start) {
  let cur = start.slice(), cc = cost(cur), best = cur.slice(), bc = cc;
  const N = 160000;
  for (let k = 0; k < N; k++) {
    const T = 3000 * Math.pow(0.0003, k / N);
    const i = Math.floor(rnd() * cur.length), j = Math.floor(rnd() * cur.length);
    if (i === j || (!cur[i] && !cur[j]) || i === HUB_CELL || j === HUB_CELL) continue;
    [cur[i], cur[j]] = [cur[j], cur[i]];
    const nc = cost(cur);
    if (nc < cc || rnd() < Math.exp((cc - nc) / T)) { cc = nc; if (cc < bc) { bc = cc; best = cur.slice(); } }
    else [cur[i], cur[j]] = [cur[j], cur[i]];
  }
  return { best, bc };
}
// random start with the hub in the middle cell
const start = Array(NC * NR).fill(null);
start[HUB_CELL] = HUB;
for (const t of tables) {
  if (t === HUB) continue;
  let k; do { k = Math.floor(rnd() * start.length); } while (start[k]);
  start[k] = t;
}

let best = null;
for (let run = 0; run < 3; run++) {
  const r = anneal(run === 0 ? start : best.best);
  if (!best || r.bc < best.bc) best = r;
  const d = cost(best.best, true);
  console.error(`run ${run}: cost ${Math.round(d.c)} through ${d.through} overlap ${d.overlap} cross ${d.cross} bends ${d.bends} size ${d.width}x${d.height}`);
}
const d = cost(best.best, true);
const M = 60;
const out = { size: [d.width + 2 * M, d.height + 2 * M], tables: {}, grid: [] };
for (const t of tables) out.tables[t] = [Math.round(d.R[t].l + M), Math.round(d.R[t].t + M)];
for (let r = 0; r < NR; r++) out.grid.push(best.best.slice(r * NC, r * NC + NC).map((t) => t || '.'));
fs.writeFileSync(outPath, JSON.stringify(out, null, 1));
console.log(JSON.stringify({ through: d.through, overlap: d.overlap, cross: d.cross, bends: d.bends, size: out.size }));
console.log(out.grid.map((r) => r.map((t) => t.slice(0, 14).padEnd(14)).join(' ')).join('\n'));
