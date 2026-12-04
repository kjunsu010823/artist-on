// Render every .dot in <dot_dir> to .svg in <out_dir>, plus .png for the names given.
// usage: node render.js <dot_dir> <out_dir> <pngName,...> [summary_dir]
// All SVGs go to out_dir. PNGs of 00-full / 00-domain-map go to summary_dir (repo root) as 02-erd-full.png / 02-erd-도메인맵.png.
const fs = require('fs');
const path = require('path');
const { Resvg } = require('@resvg/resvg-js');

const dir = process.argv[2];
const out = process.argv[3];
const pngs = new Set((process.argv[4] || '').split(',').filter(Boolean));
const summary = process.argv[5];
const SUMMARY_PNG = { '00-full': '02-erd-full.png', '00-domain-map': '02-erd-도메인맵.png' };
fs.mkdirSync(out, { recursive: true });

require('@viz-js/viz').instance().then((viz) => {
  for (const f of fs.readdirSync(dir).filter((x) => x.endsWith('.dot')).sort()) {
    const name = f.replace(/\.dot$/, '');
    const r = viz.render(fs.readFileSync(path.join(dir, f), 'utf8'), { format: 'svg', engine: 'dot' });
    const errors = r.errors.filter((e) => e.level === 'error');
    if (r.status !== 'success' || errors.length) {
      console.error(name, JSON.stringify(errors));
      process.exitCode = 1;
      continue;
    }
    const svg = r.output;
    const svgPath = path.join(out, name + '.svg');
    fs.writeFileSync(svgPath, svg);
    const m = svg.match(/<svg width="(\d+)pt" height="(\d+)pt"/);
    let line = `${path.relative(process.cwd(), svgPath)} ${m ? m[1] + 'x' + m[2] + 'pt' : ''}`;
    if (pngs.has(name)) {
      const target = Math.min(Math.round(Number(m[1]) * 2), 7000);
      const png = new Resvg(svg, {
        background: '#FFFFFF',
        fitTo: { mode: 'width', value: target },
        font: { loadSystemFonts: true, defaultFontFamily: 'Malgun Gothic' },
      }).render().asPng();
      const pngPath = summary && SUMMARY_PNG[name] ? path.join(summary, SUMMARY_PNG[name]) : path.join(out, name + '.png');
      fs.writeFileSync(pngPath, png);
      line += ` -> ${path.relative(process.cwd(), pngPath)} ${target}px ${(png.length / 1024).toFixed(0)}KB`;
    }
    console.log(line);
  }
});
