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

const COL_GAP = 420;   // corridor between table columns inside a domain
const ROW_GAP = 80;    // gap between tables stacked in one column
const PAD = 60;        // domain box padding
const TITLE_H = 64;    // domain title band
const BLOCK_GAP = 460; // corridor between domain boxes
const LANE = 22;       // spacing between parallel lines in one corridor
const OFF = 48;        // first lane's distance from the table edge
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;');

// Viewer for the downloadable SVG (runs only when the file is opened directly in a browser).
const VIEWER_CSS = `
#full g.node { cursor: pointer }
g.fk:hover .ln { stroke-width: 10 }
.focus #full g.fk { opacity: .07 }
.focus #full g.fk.on { opacity: 1 }
.focus #full g.fk.on .ln { stroke-width: 10 }
.focus #full g.node { opacity: .3 }
.focus #full g.node.on { opacity: 1 }
#help { font: 600 15px 'Malgun Gothic', 'Apple SD Gothic Neo', sans-serif }`;
const VIEWER_JS = `
(function () {
  var svg = document.documentElement, vp = document.getElementById('vp');
  if (!vp || !svg.getScreenCTM) return;
  svg.setAttribute('width', '100%'); svg.setAttribute('height', '100%');
  svg.style.background = '#FFFFFF';
  var s = 1, tx = 0, ty = 0;
  function apply() { vp.setAttribute('transform', 'translate(' + tx + ',' + ty + ') scale(' + s + ')'); }
  function toRoot(ev) { var m = svg.getScreenCTM(); return { x: (ev.clientX - m.e) / m.a, y: (ev.clientY - m.f) / m.d }; }
  // help box in screen pixels, top-left corner
  var NS = 'http://www.w3.org/2000/svg', help = document.createElementNS(NS, 'g'); help.id = 'help';
  var bg = document.createElementNS(NS, 'rect'), tx1 = document.createElementNS(NS, 'text');
  bg.setAttribute('fill', '#1F2328'); bg.setAttribute('rx', '8'); tx1.setAttribute('fill', '#FFFFFF');
  tx1.textContent = '휠 = 확대 · 축소   드래그 = 이동   테이블 클릭 = 연결선 강조   빈 곳 클릭 = 해제   더블클릭 = 처음 크기';
  help.appendChild(bg); help.appendChild(tx1); svg.appendChild(help);
  function placeHelp() {
    var m = svg.getScreenCTM(), k = 1 / m.a, x0 = -m.e * k, y0 = -m.f * k;
    help.setAttribute('transform', 'translate(' + (x0 + 12 * k) + ',' + (y0 + 12 * k) + ') scale(' + k + ')');
    tx1.setAttribute('x', 14); tx1.setAttribute('y', 26);
    var w = tx1.getComputedTextLength ? tx1.getComputedTextLength() : 700;
    bg.setAttribute('width', w + 28); bg.setAttribute('height', 40);
  }
  placeHelp(); window.addEventListener('resize', placeHelp);
  svg.addEventListener('wheel', function (ev) {
    ev.preventDefault();
    var p = toRoot(ev), k = ev.deltaY < 0 ? 1.2 : 1 / 1.2;
    tx = p.x - (p.x - tx) * k; ty = p.y - (p.y - ty) * k; s *= k; apply();
  }, { passive: false });
  var down = null, moved = false;
  svg.addEventListener('mousedown', function (ev) { down = { x: ev.clientX, y: ev.clientY, tx: tx, ty: ty }; moved = false; });
  window.addEventListener('mousemove', function (ev) {
    if (!down) return;
    var m = svg.getScreenCTM(), dx = (ev.clientX - down.x) / m.a, dy = (ev.clientY - down.y) / m.d;
    if (Math.abs(ev.clientX - down.x) + Math.abs(ev.clientY - down.y) > 4) moved = true;
    tx = down.tx + dx; ty = down.ty + dy; apply();
  });
  window.addEventListener('mouseup', function () { down = null; });
  svg.addEventListener('dblclick', function () { s = 1; tx = 0; ty = 0; apply(); });
  svg.addEventListener('click', function (ev) {
    if (moved) return;
    var node = ev.target.closest && ev.target.closest('#full g.node');
    var fks = svg.querySelectorAll('#full g.fk'), nodes = svg.querySelectorAll('#full g.node');
    var i;
    for (i = 0; i < fks.length; i++) fks[i].classList.remove('on');
    for (i = 0; i < nodes.length; i++) nodes[i].classList.remove('on');
    if (!node) { svg.classList.remove('focus'); return; }
    var name = node.querySelector('title').textContent, near = {}; near[name] = 1;
    for (i = 0; i < fks.length; i++) {
      var a = fks[i].getAttribute('data-a'), b = fks[i].getAttribute('data-b');
      if (a === name || b === name) { fks[i].classList.add('on'); near[a] = 1; near[b] = 1; }
    }
    for (i = 0; i < nodes.length; i++) if (near[nodes[i].querySelector('title').textContent]) nodes[i].classList.add('on');
    svg.classList.add('focus');
  });
})();`;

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
  // lines running along the same street get their own lane, alternating above and below its middle
  const streetY = (ys) => { const n = peekLane('S' + ys); return ys + (n % 2 ? 1 : -1) * Math.ceil(n / 2) * LANE; };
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
      const x1 = colOf[e.ref].r + OFF + LANE * peekLane(kR), x2 = colOf[e.t].l - OFF - LANE * peekLane(kL);
      const s = [P.r, yp], t = [C.l, yc];
      cands.push({ p: [s, [x1, yp], [x1, yc], t], use: [kR] });
      cands.push({ p: [s, [x2, yp], [x2, yc], t], use: [kL] });
      for (const ys of streets) { const y = streetY(ys); cands.push({ p: [s, [x1, yp], [x1, y], [x2, y], [x2, yc], t], use: [kR, kL, 'S' + ys], street: true }); }
    } else if (C.r < P.l) {                // child to the left
      const kL = 'L' + colOf[e.ref].l, kR = 'R' + colOf[e.t].r;
      const x1 = colOf[e.ref].l - OFF - LANE * peekLane(kL), x2 = colOf[e.t].r + OFF + LANE * peekLane(kR);
      const s = [P.l, yp], t = [C.r, yc];
      cands.push({ p: [s, [x1, yp], [x1, yc], t], use: [kL] });
      cands.push({ p: [s, [x2, yp], [x2, yc], t], use: [kR] });
      for (const ys of streets) { const y = streetY(ys); cands.push({ p: [s, [x1, yp], [x1, y], [x2, y], [x2, yc], t], use: [kL, kR, 'S' + ys], street: true }); }
    } else {                               // same column: loop on the right side
      const k = 'R' + colOf[e.ref].r;
      const x1 = Math.max(colOf[e.ref].r, colOf[e.t].r) + OFF + LANE * peekLane(k);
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
  // A table with many outgoing keys (agency has 15) gets one distinct color per line, so a bundle can be told apart.
  const PALETTE = ['#E8590C', '#1971C2', '#2F9E44', '#C2255C', '#7048E8', '#0C8599', '#E67700', '#5C940D',
    '#D6336C', '#3B5BDB', '#862E9C', '#087F5B', '#C92A2A', '#495057', '#A61E4D', '#1864AB'];
  const fanOut = {};
  for (const { e } of paths) fanOut[e.ref] = (fanOut[e.ref] || 0) + 1;
  const seen = {};
  const out = [];
  const W = 5; // line width
  for (const { e, p, dirStart, dirEnd } of paths) {
    const i = (seen[e.ref] = (seen[e.ref] || 0) + 1) - 1;
    const col = fanOut[e.ref] >= 4 ? PALETTE[i % PALETTE.length] : e.color;
    const label = `${e.ref}.${e.rc} → ${e.t}.${e.c}`;
    out.push(`<g class="fk" data-a="${esc(e.ref)}" data-b="${esc(e.t)}"><title>${esc(label)}</title>`);
    out.push(`<path class="ln" d="M${p.map((q) => `${sx(q[0])},${sy(q[1])}`).join(' L')}" fill="none" stroke="${col}" stroke-width="${W}" stroke-linejoin="round"/>`);
    // parent end: 1 = two ticks, 0..1 = tick + circle
    const [x0, y0] = p[0], d0 = dirStart;
    out.push(`<path d="M${sx(x0 + d0 * 12)},${sy(y0 - 13)} L${sx(x0 + d0 * 12)},${sy(y0 + 13)}" stroke="${col}" stroke-width="${W}"/>`);
    if (e.tl === '1') out.push(`<path d="M${sx(x0 + d0 * 24)},${sy(y0 - 13)} L${sx(x0 + d0 * 24)},${sy(y0 + 13)}" stroke="${col}" stroke-width="${W}"/>`);
    else out.push(`<circle cx="${sx(x0 + d0 * 34)}" cy="${sy(y0)}" r="9" fill="#FFFFFF" stroke="${col}" stroke-width="4"/>`);
    out.push(`<text x="${sx(x0 + d0 * 14)}" y="${sy(y0 - 20)}" text-anchor="${d0 > 0 ? 'start' : 'end'}" font-family="${spec.font}" font-size="24" font-weight="bold" fill="${col}">${e.tl}</text>`);
    // child end: N = crow's foot + circle, 0..1 = tick + circle
    const [x9, y9] = p[p.length - 1], d9 = dirEnd;
    if (e.hl === 'N') out.push(`<path d="M${sx(x9 - d9 * 26)},${sy(y9)} L${sx(x9)},${sy(y9 - 14)} M${sx(x9 - d9 * 26)},${sy(y9)} L${sx(x9)},${sy(y9 + 14)} M${sx(x9 - d9 * 26)},${sy(y9)} L${sx(x9)},${sy(y9)}" stroke="${col}" stroke-width="${W}" fill="none"/>`);
    else out.push(`<path d="M${sx(x9 - d9 * 12)},${sy(y9 - 13)} L${sx(x9 - d9 * 12)},${sy(y9 + 13)}" stroke="${col}" stroke-width="${W}"/>`);
    out.push(`<circle cx="${sx(x9 - d9 * 38)}" cy="${sy(y9)}" r="9" fill="#FFFFFF" stroke="${col}" stroke-width="4"/>`);
    out.push(`<text x="${sx(x9 - d9 * 18)}" y="${sy(y9 - 20)}" text-anchor="${d9 > 0 ? 'end' : 'start'}" font-family="${spec.font}" font-size="24" font-weight="bold" fill="${col}">${e.hl}</text>`);
    out.push('</g>');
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
${nest(svg, 0, 0, fw, fh).replace(/viewBox="[^"]*"/, `viewBox="0 0 ${fw} ${fh}"`).replace('<svg x=', '<svg id="full" x=')}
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
    // Same picture as one SVG file. GitLab shows it as a plain image; opened from disk in a browser it
    // runs the viewer below: wheel zoom, drag to move, click a table to highlight its keys.
    const zoomOut = process.argv[6];
    if (zoomOut) {
      const open = pngSvg.match(/^<svg[^>]*>/)[0];
      const body = pngSvg.slice(open.length).replace(/<\/svg>\s*$/, '');
      fs.writeFileSync(zoomOut, `${open}\n<style>${VIEWER_CSS}</style>\n<g id="vp">${body}</g>\n<script><![CDATA[${VIEWER_JS}]]></script>\n</svg>\n`);
      line += ` + ${zoomOut} ${(fs.statSync(zoomOut).size / 1024).toFixed(0)}KB`;
    }
  }
  console.log(line);
});
