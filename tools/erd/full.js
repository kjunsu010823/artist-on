// Full ERD with a planned layout and hand-routed foreign-key lines.
// usage: node full.js <full.json> <svg_out> [png_out]
//
// 1. Measure every table (size and the height of each column row).
// 2. Place domain blocks on a fixed grid: referenced tables on the left, referencing tables on the right.
// 3. Draw the tables with Graphviz at those fixed positions (no edges).
// 4. Draw each foreign key as a right-angle line: out of the parent's PK row, along an empty corridor,
//    into the child's FK row. Among a few candidate paths the one crossing the fewest tables wins,
//    lines sharing a corridor get their own lane, and lines are drawn under the tables.
const fs = require('fs');
const { Resvg } = require('@resvg/resvg-js');

const [, , specPath, svgOut, pngOut] = process.argv;
const spec = JSON.parse(fs.readFileSync(specPath, 'utf8'));

const COL_GAP = 210;   // corridor between table columns inside a domain
const ROW_GAP = 60;    // gap between tables stacked in one column
const PAD = 44;        // domain box padding
const TITLE_H = 64;    // domain title band
const BLOCK_GAP = 240; // corridor between domain boxes
const LANE = 9;        // spacing between parallel lines in one corridor
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;');

require('@viz-js/viz').instance().then((viz) => {
  // ---------- 1) measure ----------
  const mdot = ['digraph M { node [shape=plain, fontname="' + spec.font + '"];'];
  for (const [t, label] of Object.entries(spec.nodes)) mdot.push(`"${t}" [label=${label}];`);
  mdot.push('}');
  const msvg = viz.renderString(mdot.join('\n'), { format: 'svg', engine: 'dot' });
  const size = {}, rowY = {};
  for (const chunk of msvg.split('<g id="node').slice(1)) {
    const t = chunk.match(/<title>([^<]+)<\/title>/)[1];
    const pts = chunk.match(/points="([^"]+)"/)[1].trim().split(/\s+/).map((p) => p.split(',').map(Number));
    const xs = pts.map((p) => p[0]), ys = pts.map((p) => p[1]);
    const top = Math.min(...ys);
    size[t] = { w: Math.max(...xs) - Math.min(...xs), h: Math.max(...ys) - top };
    rowY[t] = {};
    for (const m of chunk.matchAll(/<text[^>]*y="([-\d.]+)"[^>]*>([^<]+)<\/text>/g)) {
      const name = m[2].trim();
      if (!(name in rowY[t])) rowY[t][name] = Number(m[1]) - 4 - top; // baseline → row middle
    }
  }

  // ---------- 2) place ----------
  const rect = {};   // table rectangles (x right, y down)
  const colOf = {};  // the table column each table sits in: {l, r}
  const boxes = [];
  let gx = 0;
  for (const gridCol of spec.grid) {
    let gy = 0, colWidth = 0;
    for (const code of gridCol) {
      const b = spec.blocks[code];
      const colW = b.cols.map((c) => Math.max(...c.map((t) => size[t].w)));
      const colH = b.cols.map((c) => c.reduce((s, t) => s + size[t].h, 0) + ROW_GAP * (c.length - 1));
      const bw = colW.reduce((s, w) => s + w, 0) + COL_GAP * (b.cols.length - 1) + PAD * 2;
      const bh = Math.max(...colH) + PAD * 2 + TITLE_H;
      let x = gx + PAD;
      b.cols.forEach((c, i) => {
        let y = gy + TITLE_H + PAD;
        for (const t of c) {
          rect[t] = { l: x, t: y, r: x + size[t].w, b: y + size[t].h };
          colOf[t] = { l: x, r: x + colW[i] };
          y += size[t].h + ROW_GAP;
        }
        x += colW[i] + COL_GAP;
      });
      boxes.push({ x: gx, y: gy, w: bw, h: bh, b });
      gy += bh + BLOCK_GAP;
      colWidth = Math.max(colWidth, bw);
    }
    gx += colWidth + BLOCK_GAP;
  }
  const allBoxesBottom = Math.max(...boxes.map((b) => b.y + b.h));
  const streets = [-BLOCK_GAP / 2, allBoxesBottom + BLOCK_GAP / 2, ...boxes.map((b) => b.y + b.h + BLOCK_GAP / 2)];

  // ---------- 3) draw tables at fixed positions ----------
  const g = [
    'digraph ERD {',
    `  graph [layout=neato, notranslate=true, overlap=true, pad=1.2, bgcolor="#FFFFFF", fontname="${spec.font}"];`,
    `  node [shape=plain, fontname="${spec.font}"];`,
    `  label=${spec.label}; labelloc=t; labeljust=l;`,
    // invisible corner points so the drawing area includes corridors and boxes
    `  "__tl" [shape=point, style=invis, pos="${(-80 / 72).toFixed(3)},${(BLOCK_GAP / 72).toFixed(3)}!"];`,
    `  "__br" [shape=point, style=invis, pos="${((gx - BLOCK_GAP + 80) / 72).toFixed(3)},${(-(allBoxesBottom + BLOCK_GAP) / 72).toFixed(3)}!"];`,
  ];
  for (const [t, label] of Object.entries(spec.nodes)) {
    const cx = (rect[t].l + rect[t].r) / 2, cy = (rect[t].t + rect[t].b) / 2;
    g.push(`  "${t}" [label=${label}, pos="${(cx / 72).toFixed(3)},${(-cy / 72).toFixed(3)}!"];`);
  }
  g.push('}');
  const r = viz.render(g.join('\n'), { format: 'svg', engine: 'neato' });
  const errors = r.errors.filter((x) => x.level === 'error');
  if (r.status !== 'success' || errors.length) { console.error(JSON.stringify(errors)); process.exit(1); }
  // the engine shifts the drawing: measure the shift on one table
  const ref = Object.keys(spec.nodes)[0];
  const pm = r.output.match(new RegExp(`<title>${ref}</title>\\s*<polygon[^>]*points="([^"]+)"`));
  const pts = pm[1].trim().split(/\s+/).map((p) => p.split(',').map(Number));
  const DX = Math.min(...pts.map((p) => p[0])) - rect[ref].l;
  const DY = Math.min(...pts.map((p) => p[1])) - rect[ref].t;

  // ---------- 4) route foreign keys ----------
  const lanes = {};
  const takeLane = (key) => (lanes[key] = (lanes[key] || 0) + 1) - 1;
  const peekLane = (key) => lanes[key] || 0;
  const tables = Object.keys(rect);
  const crosses = (path, skip) => {
    let n = 0;
    for (let i = 0; i < path.length - 1; i++) {
      const [a, b] = [path[i], path[i + 1]];
      for (const t of tables) {
        if (skip.includes(t)) continue;
        const q = rect[t];
        if (a[1] === b[1]) { // horizontal
          if (a[1] > q.t - 6 && a[1] < q.b + 6 && Math.max(a[0], b[0]) > q.l && Math.min(a[0], b[0]) < q.r) n++;
        } else if (a[0] > q.l - 6 && a[0] < q.r + 6 && Math.max(a[1], b[1]) > q.t && Math.min(a[1], b[1]) < q.b) n++;
      }
    }
    return n;
  };
  const length = (p) => p.slice(1).reduce((s, q, i) => s + Math.abs(q[0] - p[i][0]) + Math.abs(q[1] - p[i][1]), 0);

  const paths = [];
  for (const e of spec.edges) {
    const P = rect[e.ref], C = rect[e.t];
    const yp = P.t + rowY[e.ref][e.rc], yc = C.t + rowY[e.t][e.c];
    const cands = [];
    if (C.l > P.r) {                       // child to the right
      const kR = 'R' + colOf[e.ref].r, kL = 'L' + colOf[e.t].l;
      const x1 = colOf[e.ref].r + 26 + LANE * peekLane(kR), x2 = colOf[e.t].l - 26 - LANE * peekLane(kL);
      const s = [P.r, yp], t = [C.l, yc];
      cands.push({ p: [s, [x1, yp], [x1, yc], t], use: [kR] });
      cands.push({ p: [s, [x2, yp], [x2, yc], t], use: [kL] });
      for (const ys of streets) cands.push({ p: [s, [x1, yp], [x1, ys], [x2, ys], [x2, yc], t], use: [kR, kL], street: true });
    } else if (C.r < P.l) {                // child to the left
      const kL = 'L' + colOf[e.ref].l, kR = 'R' + colOf[e.t].r;
      const x1 = colOf[e.ref].l - 26 - LANE * peekLane(kL), x2 = colOf[e.t].r + 26 + LANE * peekLane(kR);
      const s = [P.l, yp], t = [C.r, yc];
      cands.push({ p: [s, [x1, yp], [x1, yc], t], use: [kL] });
      cands.push({ p: [s, [x2, yp], [x2, yc], t], use: [kR] });
      for (const ys of streets) cands.push({ p: [s, [x1, yp], [x1, ys], [x2, ys], [x2, yc], t], use: [kL, kR], street: true });
    } else {                               // same column: loop on the right side
      const k = 'R' + colOf[e.ref].r;
      const x1 = Math.max(colOf[e.ref].r, colOf[e.t].r) + 26 + LANE * peekLane(k);
      cands.push({ p: [[P.r, yp], [x1, yp], [x1, yc], [C.r, yc]], use: [k] });
    }
    let best = null, bestScore = Infinity;
    for (const c of cands) {
      const score = crosses(c.p, [e.ref, e.t]) * 100000 + length(c.p) + (c.street ? 400 : 0);
      if (score < bestScore) { best = c; bestScore = score; }
    }
    // claim lanes and rebuild the chosen path with the claimed lane positions
    const p = best.p.map((q) => q.slice());
    best.use.forEach((k) => takeLane(k));
    paths.push({ e, p, dirStart: Math.sign(p[1][0] - p[0][0]) || 1, dirEnd: Math.sign(p[p.length - 1][0] - p[p.length - 2][0]) || 1 });
  }

  const sx = (v) => (v + DX).toFixed(1), sy = (v) => (v + DY).toFixed(1);
  const out = [];
  for (const { e, p, dirStart, dirEnd } of paths) {
    const col = e.color;
    out.push(`<path d="M${p.map((q) => `${sx(q[0])},${sy(q[1])}`).join(' L')}" fill="none" stroke="${col}" stroke-width="2" stroke-linejoin="round" stroke-opacity="0.9"><title>${esc(e.ref)}.${esc(e.rc)} → ${esc(e.t)}.${esc(e.c)}</title></path>`);
    // parent end: 1 = two ticks, 0..1 = tick + circle
    const [x0, y0] = p[0], d0 = dirStart;
    out.push(`<path d="M${sx(x0 + d0 * 8)},${sy(y0 - 7)} L${sx(x0 + d0 * 8)},${sy(y0 + 7)}" stroke="${col}" stroke-width="2"/>`);
    if (e.tl === '1') out.push(`<path d="M${sx(x0 + d0 * 14)},${sy(y0 - 7)} L${sx(x0 + d0 * 14)},${sy(y0 + 7)}" stroke="${col}" stroke-width="2"/>`);
    else out.push(`<circle cx="${sx(x0 + d0 * 19)}" cy="${sy(y0)}" r="4.5" fill="#FFFFFF" stroke="${col}" stroke-width="2"/>`);
    out.push(`<text x="${sx(x0 + d0 * 10)}" y="${sy(y0 - 11)}" text-anchor="${d0 > 0 ? 'start' : 'end'}" font-family="${spec.font}" font-size="14" font-weight="bold" fill="${col}">${e.tl}</text>`);
    // child end: N = crow's foot + circle, 0..1 = tick + circle
    const [x9, y9] = p[p.length - 1], d9 = dirEnd;
    if (e.hl === 'N') out.push(`<path d="M${sx(x9 - d9 * 14)},${sy(y9)} L${sx(x9)},${sy(y9 - 7)} M${sx(x9 - d9 * 14)},${sy(y9)} L${sx(x9)},${sy(y9 + 7)} M${sx(x9 - d9 * 14)},${sy(y9)} L${sx(x9)},${sy(y9)}" stroke="${col}" stroke-width="2" fill="none"/>`);
    else out.push(`<path d="M${sx(x9 - d9 * 8)},${sy(y9 - 7)} L${sx(x9 - d9 * 8)},${sy(y9 + 7)}" stroke="${col}" stroke-width="2"/>`);
    out.push(`<circle cx="${sx(x9 - d9 * 21)}" cy="${sy(y9)}" r="4.5" fill="#FFFFFF" stroke="${col}" stroke-width="2"/>`);
    out.push(`<text x="${sx(x9 - d9 * 12)}" y="${sy(y9 - 11)}" text-anchor="${d9 > 0 ? 'end' : 'start'}" font-family="${spec.font}" font-size="14" font-weight="bold" fill="${col}">${e.hl}</text>`);
  }

  // ---------- 5) assemble: backgrounds, then lines, then tables ----------
  const bg = boxes.map(({ x, y, w, h, b }) =>
    `<rect x="${sx(x)}" y="${sy(y)}" width="${w}" height="${h}" rx="18" fill="${b.fill}" fill-opacity="0.35" stroke="${b.strong}" stroke-width="2"/>` +
    `<text x="${sx(x + 24)}" y="${sy(y + 44)}" font-family="${spec.font}" font-size="28" font-weight="bold" fill="${b.strong}">${esc(b.title)}</text>`).join('\n');
  const svg = r.output.replace(/(<g id="graph0"[^>]*>\s*<title>[^<]*<\/title>\s*<polygon[^>]*\/>)/, `$1\n${bg}\n${out.join('\n')}`);
  if (svg === r.output) { console.error('insert point not found'); process.exit(1); }
  fs.writeFileSync(svgOut, svg);
  const m = svg.match(/<svg width="(\d+)pt" height="(\d+)pt"/);
  let line = `${svgOut} ${m[1]}x${m[2]}pt`;
  if (pngOut) {
    // The PNG (ERD.png) shows the full ERD on top and, if given, the domain map below it.
    let pngSvg = svg;
    const mapPath = process.argv[5];
    if (mapPath && fs.existsSync(mapPath)) {
      const strip = (s) => s.replace(/<\?xml[^>]*>/, '').replace(/<!DOCTYPE[^>]*>/, '').replace(/<!--[\s\S]*?-->/g, '');
      const size = (s) => s.match(/<svg width="(\d+)pt" height="(\d+)pt"/).slice(1).map(Number);
      const [fw, fh0] = size(svg);
      // graphviz leaves empty space under the planned layout: cut the full ERD just below the lowest domain box
      const ty = Number(svg.match(/<g id="graph0"[^>]*translate\([\d.-]+ ([\d.-]+)\)/)[1]);
      const fh = Math.min(fh0, Math.ceil(Math.max(...boxes.map(({ y, h }) => y + h + DY)) + ty + 60));
      const map = fs.readFileSync(mapPath, 'utf8');
      const [mw, mh] = size(map);
      const scale = Math.min((fw * 0.75) / mw, 2.2);       // the map is small: enlarge it, at most 3/4 of the width
      const sw = Math.round(mw * scale), sh = Math.round(mh * scale);
      const gap = 160, total = fh + gap + sh + 60;
      const nest = (s, x, y, w, h) => strip(s).replace(/<svg width="\d+pt" height="\d+pt"/, `<svg x="${x}" y="${y}" width="${w}" height="${h}"`);
      pngSvg = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="${fw}pt" height="${total}pt" viewBox="0 0 ${fw} ${total}">
<rect width="${fw}" height="${total}" fill="#FFFFFF"/>
${nest(svg, 0, 0, fw, fh).replace(/viewBox="[^"]*"/, `viewBox="0 0 ${fw} ${fh}"`)}
<line x1="60" y1="${fh + gap / 2}" x2="${fw - 60}" y2="${fh + gap / 2}" stroke="#D0D7DE" stroke-width="3"/>
${nest(map, 40, fh + gap, sw, sh)}
</svg>`;
      line += ` + domain map ${sw}x${sh}`;
    }
    const pw = Number(pngSvg.match(/<svg[^>]*width="(\d+)pt"/)[1]);
    const target = Math.min(Math.round(pw * 2), 8000);
    const png = new Resvg(pngSvg, { background: '#FFFFFF', fitTo: { mode: 'width', value: target },
      font: { loadSystemFonts: true, defaultFontFamily: 'Malgun Gothic' } }).render().asPng();
    fs.writeFileSync(pngOut, png);
    line += ` -> ${pngOut} ${target}px ${(png.length / 1024).toFixed(0)}KB`;
  }
  console.log(line);
});
