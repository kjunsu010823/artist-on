// Full ERD laid out for readable connections (no domain boxes).
// usage: node full.js <full.json> <svg_out> [png_out] [domain_map_svg] [zoom_svg_out]
//
// 1. Measure every table (size and the height of each column row).
// 2. Put the tables in the columns given by spec.layout: agency in the middle, the tables that point at it right
//    beside it, every other table one column away from the tables it links to. Inside a column the order is tuned
//    so linked tables sit at the same height.
// 3. Every foreign key then joins neighbouring columns (or stays in one column). The keys leaving one table through
//    one corridor share a single trunk: a stub out of the parent's key row, one vertical trunk with its own lane,
//    and one branch into each child's key row. One color per parent table.
// 4. Draw the tables with Graphviz at those positions, the lines underneath.
const fs = require('fs');
const { Resvg } = require('@resvg/resvg-js');

const [, , specPath, svgOut, pngOut] = process.argv;
const spec = JSON.parse(fs.readFileSync(specPath, 'utf8'));

const ROW_GAP = 90;         // gap between tables stacked in one column
const LANE = 34;            // spacing between trunks in one corridor
const OFF = 70;             // first trunk's distance from the corridor's left edge
const MIN_CORRIDOR = 220;
const W = 6;                // line width
const PALETTE = ['#E8590C', '#1971C2', '#2F9E44', '#C2255C', '#7048E8', '#0C8599', '#E67700', '#5C940D',
  '#D6336C', '#3B5BDB', '#862E9C', '#087F5B', '#C92A2A', '#495057', '#A61E4D', '#1864AB'];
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
      var bs = (b || '').split(' ');
      if (a === name) { fks[i].classList.add('on'); for (var k = 0; k < bs.length; k++) near[bs[k]] = 1; }
      else if (bs.indexOf(name) >= 0) { fks[i].classList.add('on'); near[a] = 1; }
    }
    for (i = 0; i < nodes.length; i++) if (near[nodes[i].querySelector('title').textContent]) nodes[i].classList.add('on');
    svg.classList.add('focus');
  });
})();`;
require('@viz-js/viz').instance().then((viz) => {
  // ---------- 1) measure every table ----------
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

  // ---------- 2) order tables inside each column so linked tables sit at the same height ----------
  const cols = spec.layout.map((c) => c.slice());
  const colOf = {};
  cols.forEach((c, i) => c.forEach((t) => (colOf[t] = i)));
  const nbrs = {};
  for (const t of Object.keys(spec.nodes)) nbrs[t] = [];
  for (const e of spec.edges) { nbrs[e.ref].push(e.t); nbrs[e.t].push(e.ref); }
  const centres = () => {
    const y = {};
    for (const c of cols) {
      let acc = -(c.reduce((s, t) => s + size[t].h + ROW_GAP, 0) - ROW_GAP) / 2;
      for (const t of c) { y[t] = acc + size[t].h / 2; acc += size[t].h + ROW_GAP; }
    }
    return y;
  };
  for (let it = 0; it < 20; it++) {
    const y = centres();
    const bary = (t) => { const n = nbrs[t].filter((x) => x !== t); return n.length ? n.reduce((s, x) => s + y[x], 0) / n.length : y[t]; };
    for (const c of cols) { const b = Object.fromEntries(c.map((t) => [t, bary(t)])); c.sort((p, q) => b[p] - b[q]); }
  }

  // ---------- 3) one trunk per (parent table, corridor) ----------
  // corridor k lies between column k and k+1. Every key joins neighbouring columns or stays in one column.
  const groups = {}; // key -> {ref, k, edges}
  for (const e of spec.edges) {
    const pc = colOf[e.ref], cc = colOf[e.t];
    let k;
    if (cc === pc + 1) k = pc;
    else if (cc === pc - 1) k = cc;
    else if (cc === pc) k = pc < cols.length - 1 ? pc : pc - 1;
    else throw new Error(`${e.ref} -> ${e.t} skips a column; fix spec.layout`);
    const key = e.ref + '|' + k;
    (groups[key] = groups[key] || { ref: e.ref, k, edges: [] }).edges.push(e);
  }
  const lanesIn = cols.slice(0, -1).map(() => []);
  for (const g of Object.values(groups)) lanesIn[g.k].push(g);
  // parents on the left of the corridor take the lanes nearest the left, then top to bottom
  const y0 = centres();
  for (const L of lanesIn) L.sort((a, b) => (colOf[a.ref] - colOf[b.ref]) * -1 || y0[a.ref] - y0[b.ref]);
  lanesIn.forEach((L) => L.forEach((g, i) => (g.lane = i)));
  const corridorW = lanesIn.map((L) => Math.max(MIN_CORRIDOR, OFF * 2 + LANE * Math.max(0, L.length - 1)));

  // ---------- 4) place ----------
  const colW = cols.map((c) => Math.max(...c.map((t) => size[t].w)));
  const colX = [0];
  for (let i = 0; i < cols.length - 1; i++) colX.push(colX[i] + colW[i] + corridorW[i]);
  const y = centres();
  const rect = {};
  let minTop = Infinity, maxBottom = -Infinity;
  for (const c of cols) for (const t of c) {
    const top = y[t] - size[t].h / 2;
    rect[t] = { l: colX[colOf[t]], t: top, r: colX[colOf[t]] + size[t].w, b: top + size[t].h };
    minTop = Math.min(minTop, top); maxBottom = Math.max(maxBottom, top + size[t].h);
  }
  for (const t in rect) { rect[t].t -= minTop; rect[t].b -= minTop; }
  const H = maxBottom - minTop, Wd = colX[cols.length - 1] + colW[cols.length - 1];

  // ---------- 5) draw the tables with Graphviz at those positions ----------
  const g = [
    'digraph ERD {',
    `  graph [layout=neato, notranslate=true, overlap=true, pad=1.2, bgcolor="#FFFFFF", fontname="${spec.font}"];`,
    `  node [shape=plain, fontname="${spec.font}"];`,
    `  label=${spec.label}; labelloc=t; labeljust=l;`,
    `  "__tl" [shape=point, style=invis, pos="${(-60 / 72).toFixed(3)},${(60 / 72).toFixed(3)}!"];`,
    `  "__br" [shape=point, style=invis, pos="${((Wd + 60) / 72).toFixed(3)},${(-(H + 60) / 72).toFixed(3)}!"];`,
  ];
  for (const [t, label] of Object.entries(spec.nodes)) {
    const cx = (rect[t].l + rect[t].r) / 2, cy = (rect[t].t + rect[t].b) / 2;
    g.push(`  "${t}" [label=${label}, pos="${(cx / 72).toFixed(3)},${(-cy / 72).toFixed(3)}!"];`);
  }
  g.push('}');
  const r = viz.render(g.join('\n'), { format: 'svg', engine: 'neato' });
  const errors = r.errors.filter((x) => x.level === 'error');
  if (r.status !== 'success' || errors.length) { console.error(JSON.stringify(errors)); process.exit(1); }
  const ref0 = Object.keys(spec.nodes)[0];
  const pm = r.output.match(new RegExp(`<title>${ref0}</title>\\s*<polygon[^>]*points="([^"]+)"`));
  const pts = pm[1].trim().split(/\s+/).map((p) => p.split(',').map(Number));
  const DX = Math.min(...pts.map((p) => p[0])) - rect[ref0].l;
  const DY = Math.min(...pts.map((p) => p[1])) - rect[ref0].t;
  const sx = (v) => (v + DX).toFixed(1), sy = (v) => (v + DY).toFixed(1);

  // ---------- 6) draw trunks and branches ----------
  const parents = [...new Set(spec.edges.map((e) => e.ref))];
  const colorOf = Object.fromEntries(parents.map((p, i) => [p, PALETTE[i % PALETTE.length]]));
  const out = [];
  for (const gr of Object.values(groups)) {
    const col = colorOf[gr.ref];
    const left = colX[gr.k] + colW[gr.k];                  // corridor's left boundary
    const x = left + OFF + LANE * gr.lane;                 // trunk
    const P = rect[gr.ref];
    const pRight = colOf[gr.ref] === gr.k;                 // parent sits left of the corridor
    const px = pRight ? P.r : P.l, pd = pRight ? 1 : -1;
    const pys = [...new Set(gr.edges.map((e) => P.t + rowY[gr.ref][e.rc]))];
    const ends = gr.edges.map((e) => {
      const C = rect[e.t], cRight = colOf[e.t] === gr.k;
      return { e, cx: cRight ? C.r : C.l, cd: cRight ? 1 : -1, cy: C.t + rowY[e.t][e.c] };
    });
    const ys = [...pys, ...ends.map((v) => v.cy)];
    const kids = [...new Set(gr.edges.map((e) => e.t))].join(' ');
    // trunk + stub from the parent's key row, with the parent-side "one" mark
    out.push(`<g class="fk" data-a="${esc(gr.ref)}" data-b="${esc(kids)}"><title>${esc(gr.ref)} → ${esc(kids.split(' ').join(', '))}</title>`);
    out.push(`<path class="ln" d="M${sx(x)},${sy(Math.min(...ys))} L${sx(x)},${sy(Math.max(...ys))}" stroke="${col}" stroke-width="${W}" fill="none" stroke-linecap="round"/>`);
    for (const py of pys) {
      out.push(`<path class="ln" d="M${sx(px)},${sy(py)} L${sx(x)},${sy(py)}" stroke="${col}" stroke-width="${W}" fill="none"/>`);
      for (const o of [14, 26]) out.push(`<path d="M${sx(px + pd * o)},${sy(py - 11)} L${sx(px + pd * o)},${sy(py + 11)}" stroke="${col}" stroke-width="${W}"/>`);
      out.push(`<circle cx="${sx(x)}" cy="${sy(py)}" r="10" fill="${col}"/>`);
    }
    out.push('</g>');
    // one branch per key, ending in the child's key row
    for (const { e, cx, cd, cy } of ends) {
      out.push(`<g class="fk" data-a="${esc(e.ref)}" data-b="${esc(e.t)}"><title>${esc(`${e.ref}.${e.rc} → ${e.t}.${e.c}`)}</title>`);
      out.push(`<path class="ln" d="M${sx(x)},${sy(cy)} L${sx(cx)},${sy(cy)}" stroke="${col}" stroke-width="${W}" fill="none"/>`);
      out.push(`<circle cx="${sx(x)}" cy="${sy(cy)}" r="8" fill="${col}"/>`);
      if (e.hl === 'N') out.push(`<path d="M${sx(cx + cd * 30)},${sy(cy)} L${sx(cx)},${sy(cy - 11)} M${sx(cx + cd * 30)},${sy(cy)} L${sx(cx)},${sy(cy + 11)}" stroke="${col}" stroke-width="${W}" fill="none"/>`);
      else out.push(`<path d="M${sx(cx + cd * 14)},${sy(cy - 11)} L${sx(cx + cd * 14)},${sy(cy + 11)}" stroke="${col}" stroke-width="${W}"/>`);
      out.push(`<circle cx="${sx(cx + cd * 44)}" cy="${sy(cy)}" r="8" fill="#FFFFFF" stroke="${col}" stroke-width="4"/>`);
      out.push('</g>');
    }
  }

  // ---------- 7) assemble: lines under the tables ----------
  const svg = r.output.replace(/(<g id="graph0"[^>]*>\s*<title>[^<]*<\/title>\s*<polygon[^>]*\/>)/, `$1\n${out.join('\n')}`);
  if (svg === r.output) { console.error('insert point not found'); process.exit(1); }
  fs.writeFileSync(svgOut, svg);
  const m = svg.match(/<svg width="(\d+)pt" height="(\d+)pt"/);
  let line = `${svgOut} ${m[1]}x${m[2]}pt, corridors ${lanesIn.map((L) => L.length).join('/')} trunks`;
  if (pngOut) {
    // ERD.png: the full ERD on top and, if given, the domain map below it
    let pngSvg = svg;
    const mapPath = process.argv[5];
    if (mapPath && fs.existsSync(mapPath)) {
      const strip = (s) => s.replace(/<\?xml[^>]*>/, '').replace(/<!DOCTYPE[^>]*>/, '').replace(/<!--[\s\S]*?-->/g, '');
      const dims = (s) => s.match(/<svg width="(\d+)pt" height="(\d+)pt"/).slice(1).map(Number);
      const [fw, fh] = dims(svg);
      const map = fs.readFileSync(mapPath, 'utf8');
      const [mw, mh] = dims(map);
      const scale = Math.min((fw * 0.75) / mw, 2.2);
      const sw = Math.round(mw * scale), sh = Math.round(mh * scale);
      const gap = 160, total = fh + gap + sh + 60;
      const nest = (s, x, yy, w, h) => strip(s).replace(/<svg width="\d+pt" height="\d+pt"/, `<svg x="${x}" y="${yy}" width="${w}" height="${h}"`);
      pngSvg = `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="${fw}pt" height="${total}pt" viewBox="0 0 ${fw} ${total}">
<rect width="${fw}" height="${total}" fill="#FFFFFF"/>
${nest(svg, 0, 0, fw, fh).replace('<svg x=', '<svg id="full" x=')}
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
