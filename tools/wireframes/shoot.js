// Render .dc.html artboards to PNG with a small in-page runtime and headless Chrome.
// usage: node shoot.js <dc_dir> <out_dir> <Name[:WxH]> ...
const fs = require('fs');
const path = require('path');
const puppeteer = require('puppeteer-core');

const [, , dcDir, outDir, ...targets] = process.argv;
const SRC = {};
for (const f of fs.readdirSync(dcDir).filter((x) => x.endsWith('.dc.html'))) {
  SRC[f.replace(/\.dc\.html$/, '')] = fs.readFileSync(path.join(dcDir, f), 'utf8');
}
fs.mkdirSync(outDir, { recursive: true });

// Runtime that runs inside the page. It understands the subset these files use:
// {{ path }} holes, <sc-for>, <sc-if>, <dc-import>, <helmet>, and the Component class.
const RUNTIME = `
class DCLogic { constructor(props) { this.props = props || {}; this.state = {}; } setState(o) { Object.assign(this.state, typeof o === 'function' ? o(this.state) : o); } forceUpdate() {} }
const DEFS = {}, HEAD_DONE = new Set();
function def(name) {
  if (DEFS[name]) return DEFS[name];
  const text = SRC[name].replace(/<sc-(for|if)\\b/g, '<template data-k="$1"').replace(/<\\/sc-(for|if)>/g, '</template>');
  const doc = new DOMParser().parseFromString(text, 'text/html');
  const xdc = doc.querySelector('x-dc');
  const script = doc.querySelector('script[data-dc-script]');
  const meta = JSON.parse((script && script.getAttribute('data-props')) || '{}');
  const Cls = new Function('DCLogic', (script ? script.textContent : 'class Component extends DCLogic { renderVals() { return {}; } }') + '\\nreturn Component;')(DCLogic);
  return (DEFS[name] = { xdc, meta, Cls });
}
function literal(p) {
  if (p === 'true') return [true]; if (p === 'false') return [false]; if (p === 'null') return [null];
  if (/^-?\\d+(\\.\\d+)?$/.test(p)) return [Number(p)];
  if (/^'.*'$|^".*"$/.test(p)) return [p.slice(1, -1)];
  return null;
}
function lookup(p, scopes) {
  p = p.trim(); const l = literal(p); if (l) return l[0];
  const parts = p.split('.');
  for (const s of scopes) if (s && Object.prototype.hasOwnProperty.call(s, parts[0])) {
    let v = s[parts[0]]; for (const k of parts.slice(1)) v = v == null ? undefined : v[k]; return v;
  }
  return undefined;
}
const HOLE = /\\{\\{\\s*([^}]+?)\\s*\\}\\}/g, WHOLE = /^\\s*\\{\\{\\s*([^}]+?)\\s*\\}\\}\\s*$/;
const interp = (s, scopes) => s.replace(HOLE, (_, p) => { const v = lookup(p, scopes); return v == null ? '' : String(v); });
function render(name, props) {
  const d = def(name);
  const defaults = {};
  for (const [k, v] of Object.entries(d.meta)) if (k !== '$preview' && v && 'default' in v) defaults[k] = v.default;
  const inst = new d.Cls(Object.assign({}, defaults, props));
  const vals = inst.renderVals() || {};
  const out = [];
  for (const n of d.xdc.childNodes) {
    if (n.nodeName === 'HELMET') {
      if (!HEAD_DONE.has(name)) { HEAD_DONE.add(name); for (const h of n.children) document.head.appendChild(document.importNode(h, true)); }
      continue;
    }
    out.push(...expand(n, [vals]));
  }
  return out;
}
function expand(node, scopes) {
  if (node.nodeType === 3) return [document.createTextNode(interp(node.textContent, scopes))];
  if (node.nodeType !== 1) return [];
  let tag = node.nodeName.toLowerCase();
  let kids = node.childNodes;
  if (tag === 'template') { tag = 'sc-' + node.getAttribute('data-k'); kids = node.content.childNodes; }
  if (tag === 'sc-for') {
    const list = lookup((node.getAttribute('list') || '').replace(HOLE, '$1'), scopes) || [];
    const as = node.getAttribute('as') || 'item'; const out = [];
    list.forEach((item, i) => { for (const c of kids) out.push(...expand(c, [{ [as]: item, $index: i }, ...scopes])); });
    return out;
  }
  if (tag === 'sc-if') {
    const v = lookup((node.getAttribute('value') || '').replace(HOLE, '$1'), scopes);
    if (!v) return []; const out = []; for (const c of kids) out.push(...expand(c, scopes)); return out;
  }
  if (tag === 'dc-import') {
    const props = {};
    for (const a of node.attributes) {
      if (a.name === 'name' || a.name.startsWith('hint-')) continue;
      const key = a.name.replace(/-([a-z])/g, (_, c) => c.toUpperCase());
      const m = a.value.match(WHOLE); props[key] = m ? lookup(m[1], scopes) : interp(a.value, scopes);
    }
    return render(node.getAttribute('name'), props);
  }
  const el = document.createElementNS(node.namespaceURI, node.localName);
  for (const a of node.attributes) {
    if (/^on/.test(a.name)) continue;
    const m = a.value.match(WHOLE); let v = m ? lookup(m[1], scopes) : interp(a.value, scopes);
    if (typeof v === 'function' || v == null || v === false) continue;
    el.setAttribute(a.name, v === true ? '' : String(v));
  }
  for (const c of node.childNodes) for (const x of expand(c, scopes)) el.appendChild(x);
  return [el];
}
window.__render = (name) => { const root = document.getElementById('root'); for (const n of render(name, {})) root.appendChild(n); };
`;

(async () => {
  const browser = await puppeteer.launch({
    executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    headless: 'new', args: ['--no-sandbox', '--font-render-hinting=none'],
  });
  for (const t of targets) {
    const [name, size] = t.split(':');
    const [w, h] = (size || '1280x720').split('x').map(Number);
    const page = await browser.newPage();
    await page.setViewport({ width: w, height: h, deviceScaleFactor: 1 });
    const html = `<!doctype html><html lang="ko"><head><meta charset="utf-8"><style>html,body{margin:0;background:#0F1117}#root{width:${w}px;height:${h}px;overflow:hidden}</style></head>
<body><div id="root"></div><script>const SRC=${JSON.stringify(SRC).replace(/</g, '\\u003c')};${RUNTIME}</script></body></html>`;
    const errs = [];
    page.on('pageerror', (e) => errs.push(e.message));
    await page.setContent(html, { waitUntil: 'load' });
    try { await page.evaluate((n) => window.__render(n), name); } catch (e) { errs.push(e.message); }
    await page.evaluate(() => document.fonts.ready);
    await new Promise((r) => setTimeout(r, 600));
    const file = path.join(outDir, name + '.png');
    await page.screenshot({ path: file, clip: { x: 0, y: 0, width: w, height: h } });
    console.log(name, `${w}x${h}`, errs.length ? 'ERR ' + errs.join(' | ') : 'ok');
    await page.close();
  }
  await browser.close();
})();
