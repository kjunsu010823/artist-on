// One vertical "screen card" per screen for 화면정의서: wireframe on top, then purpose, key points and
// where each button goes, in large type for GitLab's narrow column (960 CSS px wide, drawn at 2x).
//   node cards.js <screens.json> <wireframes_dir> <out_dir>   -> <out_dir>/<file>.png
const fs = require('fs');
const path = require('path');
const puppeteer = require('puppeteer-core');

const CHROME = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const FONT = "'Malgun Gothic', 'Apple SD Gothic Neo', 'Noto Sans KR', sans-serif";
const C = { bg: '#0F1117', panel: '#1A1D27', card: '#242836', line: '#2A2E3D', strong: '#4A5068', text: '#F2F0EA', muted: '#A9ADBD', amber: '#F5B544', ink: '#1A1406', teal: '#4FD1C5' };
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;');

const CSS = `*{box-sizing:border-box} body{margin:0;background:${C.bg};color:${C.text};font-family:${FONT}}
.wrap{width:960px;padding:44px 48px 52px}
.tag{display:inline-block;padding:6px 14px;border-radius:10px;background:${C.amber};color:${C.ink};font-size:20px;font-weight:800;letter-spacing:.5px}
.area{margin-left:12px;font-size:19px;color:${C.muted}}
h1{margin:14px 0 6px;font-size:38px;line-height:1.25}
.purpose{margin:0 0 26px;font-size:24px;line-height:1.5;color:${C.muted}}
.shot{display:block;border-radius:14px;border:2px solid ${C.line}}
.cap{margin:0 0 10px;font-size:20px;font-weight:700;color:${C.amber}}
.sec{margin:34px 0 14px;font-size:20px;font-weight:800;color:${C.muted};letter-spacing:1px}
.points{margin:0;padding:22px 28px;list-style:none;background:${C.panel};border-radius:16px}
.points li{position:relative;padding-left:26px;font-size:24px;line-height:1.55}
.points li+li{margin-top:12px}
.points li:before{content:'';position:absolute;left:2px;top:15px;width:10px;height:10px;border-radius:50%;background:${C.teal}}
.sub{margin:22px 0 10px;font-size:21px;font-weight:700;color:${C.amber}}
.row{display:flex;align-items:center;gap:14px;padding:12px 0;border-top:1px solid ${C.line}}
.row:first-of-type{border-top:0}
.btn{width:350px;flex-shrink:0}
.btn b{display:inline-block;padding:9px 16px;border-radius:10px;border:2px solid ${C.amber};color:${C.amber};font-size:21px;line-height:1.3}
.cond{margin-top:6px;font-size:18px;color:${C.muted}}
.arr{width:44px;flex-shrink:0;text-align:center;font-size:30px;font-weight:700;line-height:1}
.to{flex:1;padding:12px 16px;border-radius:12px;font-size:21px;line-height:1.35}
.to small{display:block;font-size:16px;font-weight:700;opacity:.75;letter-spacing:.5px}
.legend{margin-top:30px;font-size:17px;color:${C.muted}}`;

function dest(r) {
  const t = r.to;
  if (t.style === 'stay') return `<div class="to" style="border:2px dashed ${C.strong};color:${C.muted}">그 자리에서 · ${esc(t.label)}</div>`;
  let st = `background:${C.card};border:2px solid ${C.strong}`;
  if (t.style.startsWith('room:')) st = `background:${t.style.slice(5)};border:2px solid rgba(242,240,234,.22)`;
  if (t.style === 'modal') st = `background:${C.card};border:2px dashed ${C.amber}`;
  if (t.style === 'ext') st = `background:transparent;border:2px dashed ${C.muted}`;
  if (r.kind === 'back') st += `;opacity:.85`;
  return `<div class="to" style="${st}">${t.id ? `<small>${esc(t.id)}</small>` : ''}${esc(t.label)}${r.kind === 'plan' ? ' (제안)' : ''}</div>`;
}

function arrow(kind) {
  if (kind === 'back') return `<div class="arr" style="color:${C.muted}">←</div>`;
  if (kind === 'stay') return `<div class="arr" style="color:${C.strong}">↻</div>`;
  return `<div class="arr" style="color:${kind === 'plan' ? C.amber : C.teal}">→</div>`;
}

function cardHtml(s, dir) {
  const img = (comp) => 'data:image/png;base64,' + fs.readFileSync(path.join(dir, comp + '.png')).toString('base64');
  let body = `<span class="tag">${esc(s.id)}</span><span class="area">${esc(s.area)}</span>
    <h1>${esc(s.title)}</h1><p class="purpose">${esc(s.purpose)}</p>`;
  s.shots.forEach((sh, i) => {
    const portrait = /Portrait/.test(sh.comp);
    body += `<div style="${i ? 'margin-top:26px;' : ''}${portrait ? 'display:flex;flex-direction:column;align-items:center' : ''}">
      ${sh.caption ? `<div class="cap">${esc(sh.caption)}</div>` : ''}
      <img class="shot" src="${img(sh.comp)}" style="width:${portrait ? 420 : 864}px"></div>`;
  });
  body += `<div class="sec">핵심</div><ul class="points">${s.points.map((p) => `<li>${esc(p)}</li>`).join('')}</ul>`;
  const groups = s.groups.filter((g) => g.rows.length);
  if (groups.length) {
    body += `<div class="sec">버튼 → 이동</div>`;
    for (const g of groups) {
      if (g.caption) body += `<div class="sub">${esc(g.caption)}</div>`;
      body += '<div>' + g.rows.map((r) => `<div class="row">
        <div class="btn"><b>${esc(r.button)}</b>${r.cond ? `<div class="cond">${esc(r.cond)}</div>` : ''}</div>
        ${arrow(r.kind)}${dest(r)}</div>`).join('') + '</div>';
    }
    body += `<div class="legend"><span style="color:${C.teal}">→</span> 이동 · ← 뒤로 · 닫기 · ↻ 화면 그대로 · 점선 테두리 = 모달</div>`;
  }
  return `<!doctype html><html lang="ko"><head><meta charset="utf-8"><style>${CSS}</style></head><body><div class="wrap">${body}</div></body></html>`;
}

(async () => {
  const [, , json, dir, out] = process.argv;
  fs.mkdirSync(out, { recursive: true });
  const only = process.env.ONLY;
  const browser = await puppeteer.launch({ executablePath: CHROME, headless: 'new' });
  for (const s of JSON.parse(fs.readFileSync(json, 'utf8'))) {
    const name = s.file;
    if (only && !name.includes(only)) continue;
    const p = await browser.newPage();
    await p.setViewport({ width: 960, height: 800, deviceScaleFactor: 2 });
    await p.setContent(cardHtml(s, dir), { waitUntil: 'load' });
    await p.evaluate(() => document.fonts.ready);
    const file = path.join(out, name + '.png');
    await p.screenshot({ path: file, fullPage: true });
    await p.close();
    console.log(file);
  }
  await browser.close();
})();
