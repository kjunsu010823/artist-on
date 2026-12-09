// Vertical images sized for the GitLab reading column (960 CSS px wide, drawn at 2x).
//   node vertical.js flows <flows.json> <wireframes_dir>   -> <wireframes_dir>/flow-NN.png
//   node vertical.js map <wireframes_dir>                  -> <wireframes_dir>/screen-map.png
const fs = require('fs');
const path = require('path');
const puppeteer = require('puppeteer-core');

const CHROME = process.env.CHROME || 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const FONT = "'Malgun Gothic', 'Apple SD Gothic Neo', 'Noto Sans KR', sans-serif";
const C = { bg: '#0F1117', panel: '#1A1D27', card: '#242836', line: '#2A2E3D', strong: '#4A5068', text: '#F2F0EA', muted: '#A9ADBD', amber: '#F5B544', ink: '#1A1406', teal: '#4FD1C5' };
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;');
const page = (body) => `<!doctype html><html lang="ko"><head><meta charset="utf-8"><style>
*{box-sizing:border-box} body{margin:0;background:${C.bg};color:${C.text};font-family:${FONT}}
.wrap{width:960px;padding:40px 48px 48px}
h1{margin:0 0 6px;font-size:30px;line-height:1.3} .desc{margin:0 0 28px;font-size:18px;color:${C.muted};line-height:1.5}
</style></head><body><div class="wrap">${body}</div></body></html>`;

async function shoot(browser, html, file) {
  const p = await browser.newPage();
  await p.setViewport({ width: 960, height: 800, deviceScaleFactor: 2 });
  await p.setContent(html, { waitUntil: 'load' });
  await p.evaluate(() => document.fonts.ready);
  await p.screenshot({ path: file, fullPage: true });
  await p.close();
  console.log(file);
}

// ---------- one flow: screens stacked top to bottom ----------
function flowHtml(f, dir) {
  const img = (comp) => 'data:image/png;base64,' + fs.readFileSync(path.join(dir, comp + '.png')).toString('base64');
  let body = `<h1>${esc(f.title)}</h1><p class="desc">${esc(f.desc)}</p>`;
  f.steps.forEach((s, i) => {
    const e = f.edges[i];
    const shot = s.comp
      ? `<img src="${img(s.comp)}" style="width:520px;height:292px;object-fit:cover;border-radius:12px;border:2px solid ${C.line};display:block">`
      : `<div style="width:520px;min-height:120px;border:2px dashed ${C.strong};border-radius:12px;display:flex;align-items:center;justify-content:center;text-align:center;padding:20px;font-size:22px;line-height:1.5;white-space:pre-line">${esc(s.caption)}</div>`;
    const name = s.comp ? s.caption : '결과';
    body += `<div style="display:flex;gap:28px;align-items:center">
      ${shot}
      <div style="flex:1">
        <div style="font-size:16px;font-weight:700;color:${C.amber}">${i + 1}</div>
        <div style="font-size:24px;font-weight:700;line-height:1.35">${esc(name)}</div>
      </div></div>`;
    if (e) {
      const col = e.auto ? C.muted : C.amber;
      const line = e.auto ? `border-left:4px dashed ${col}` : `border-left:4px solid ${col}`;
      body += `<div style="display:flex;gap:28px;align-items:center;height:96px">
        <div style="width:520px;display:flex;justify-content:center">
          <div style="position:relative;height:96px;${line}">
            <div style="position:absolute;left:-14px;bottom:-2px;width:0;height:0;border-left:12px solid transparent;border-right:12px solid transparent;border-top:16px solid ${col}"></div>
          </div></div>
        <div style="flex:1;display:flex;align-items:center;gap:12px;flex-wrap:wrap">
          <span style="padding:8px 16px;border-radius:10px;font-size:20px;font-weight:700;${e.auto ? `border:2px dashed ${C.muted};color:${C.muted}` : `background:${C.amber};color:${C.ink}`}">${esc(e.button)}</span>
          ${e.cond ? `<span style="font-size:18px;color:${C.muted}">${esc(e.cond)}</span>` : ''}
        </div></div>`;
    }
  });
  return page(body);
}

// ---------- screen map: one room per row ----------
function mapHtml() {
  const box = (t, opt = {}) => `<span style="display:inline-flex;align-items:center;min-height:52px;padding:10px 18px;border-radius:12px;font-size:20px;font-weight:600;line-height:1.3;background:${opt.bg || C.card};border:2px ${opt.dash ? 'dashed' : 'solid'} ${opt.border || C.line};color:${opt.color || C.text}">${t}</span>`;
  const arrow = (d = '→') => `<span style="font-size:26px;color:${C.teal};font-weight:700">${d}</span>`;
  const down = (label) => `<div style="display:flex;align-items:center;gap:16px;margin:10px 0 10px 40px"><span style="font-size:34px;color:${C.teal};line-height:1">↓</span>${label ? `<span style="font-size:17px;color:${C.muted}">${label}</span>` : ''}</div>`;
  const row = (room, color, items) => `<div style="display:flex;gap:18px;align-items:flex-start;margin-bottom:14px">
      <div style="width:230px;flex-shrink:0">${box(room, { bg: color, border: 'rgba(242,240,234,.25)' })}</div>
      <div style="flex:1;display:flex;flex-wrap:wrap;gap:10px;align-items:center">${items}</div></div>`;
  const chain = (...xs) => xs.map((x, i) => (i ? arrow() : '') + box(x)).join('');
  const list = (...xs) => xs.map((x) => box(x)).join('');
  const modal = { dash: true, border: C.amber };
  return page(`
    <h1>화면 지도</h1><p class="desc">허브에서 방을 누르면 방 내부, 방 안의 오브젝트나 버튼으로 기능 화면에 들어간다.</p>
    <div style="font-size:18px;font-weight:700;color:${C.muted};margin-bottom:10px">시작</div>
    <div style="display:flex;flex-wrap:wrap;gap:10px;align-items:center">${box('로그인')}${arrow()}${box('이름 입력 (처음 · 게스트)', modal)}${arrow()}${box('튜토리얼 7단계')}</div>
    ${down('기존 계정은 로그인에서 바로 허브')}
    <div style="padding:20px 24px;border-radius:16px;border:3px solid ${C.amber};background:${C.panel};font-size:26px;font-weight:700">메인 허브 <span style="font-size:18px;font-weight:500;color:${C.muted}">방 6개 · 다음 목표 카드 · HUD</span></div>
    <div style="display:flex;gap:12px;align-items:center;margin:10px 0 0 40px"><span style="font-size:20px;color:${C.amber}">⇢</span>${box('자리 비운 사이 (앱을 다시 열 때)', modal)}</div>
    ${down('방을 누르면')}
    ${row('사무실', '#55446A', list('시설', '일반 영입', '아티스트 상세 (팝업)'))}
    ${row('녹음실', '#6A422D', chain('장르 선택', '슬롯 보드', '제작 진행', '발매 결과', '해금 보상 씬'))}
    ${row('연습실', '#4A5227', list('훈련'))}
    ${row('FA 시장', '#1B594D', chain('경매 (열림 · 닫힘)', '입찰 확인 (모달)'))}
    ${row('음반 진열장', '#683E52', chain('음반 진열장 (목록)', '진엔딩'))}
    ${row('전광판', '#3E4C71', list('빌보드 차트'))}
    <div style="height:14px"></div>
    ${row('HUD (모든 화면 위)', C.panel, list('알림함', '우편함', '설정', '집 → 허브'))}
    <div style="margin-top:26px;padding:16px 20px;border-radius:12px;background:${C.panel};font-size:18px;line-height:1.6;color:${C.muted}">
      뒤로 가기: 기능 화면 → 그 방 → 허브 · 모달 · 팝업은 닫으면 연 화면으로 · 점선 = 모달
    </div>`);
}

(async () => {
  const [, , mode, a, b] = process.argv;
  const browser = await puppeteer.launch({ executablePath: CHROME, headless: 'new' });
  if (mode === 'flows') {
    for (const f of JSON.parse(fs.readFileSync(a, 'utf8'))) await shoot(browser, flowHtml(f, b), path.join(b, f.id + '.png'));
  } else if (mode === 'map') {
    await shoot(browser, mapHtml(), path.join(a, 'screen-map.png'));
  }
  await browser.close();
})();
