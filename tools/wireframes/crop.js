// Cut FL-10-CoreFlows.png into one image per flow row.
const fs = require('fs'); const path = require('path'); const puppeteer = require('puppeteer-core');
const [, , src, outDir, counts] = process.argv;
const steps = counts.split(',').map(Number);
(async () => {
  const b = await puppeteer.launch({ executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe', headless: 'new' });
  const p = await b.newPage();
  await p.setViewport({ width: 4416, height: 4212 });
  const data = fs.readFileSync(src).toString('base64');
  await p.setContent(`<body style="margin:0;background:#0F1117"><img src="data:image/png;base64,${data}" style="display:block"></body>`);
  for (let i = 0; i < steps.length; i++) {
    const n = steps[i], w = 64 + n * 320 + (n - 1) * 176 + 64, top = 200 + i * 364 - 12;
    const file = path.join(outDir, `FLOW-row${String(i + 1).padStart(2, '0')}.png`);
    await p.screenshot({ path: file, clip: { x: 0, y: top, width: w, height: 352 } });
    console.log(file, w);
  }
  await b.close();
})();
