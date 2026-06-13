import { chromium } from 'playwright';

const dir = 'C:/Unity/A.Box-client/artifacts/splash-storyboard';
const times = [400, 1300, 2800, 3350, 3650, 4300];
const W = 1180, H = 740;

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1.5 });
await page.setViewportSize({ width: W, height: H });
await page.goto('file:///' + dir + '/preview.html', { waitUntil: 'networkidle' });

const frames = [];
for (const t of times) {
  await page.evaluate((ms) => {
    for (const a of document.getAnimations()) { a.pause(); a.currentTime = ms; }
  }, t);
  const path = `${dir}/frame-${t}.png`;
  await page.screenshot({ path });
  frames.push({ t, path: 'file:///' + path });
}

const cells = frames.map(f =>
  `<div class="cell"><img src="${f.path}"/><div class="lab">${(f.t/1000).toFixed(2)}s</div></div>`
).join('');
const sheet = `<!doctype html><html><head><meta charset="utf-8"><style>
  body{margin:0;background:#ded2bd;font-family:'Segoe UI',system-ui,sans-serif;}
  #grid{display:grid;grid-template-columns:repeat(3,1fr);gap:14px;padding:16px;width:1320px;box-sizing:border-box;}
  .cell{background:#000;border-radius:8px;overflow:hidden;position:relative;}
  .cell img{display:block;width:100%;}
  .lab{position:absolute;left:8px;top:8px;background:rgba(0,0,0,.55);color:#fff;font-size:13px;font-weight:600;padding:2px 8px;border-radius:6px;}
</style></head><body><div id="grid">${cells}</div></body></html>`;
await page.setContent(sheet, { waitUntil: 'networkidle' });
const grid = await page.$('#grid');
await grid.screenshot({ path: `${dir}/splash-frames.png` });

await browser.close();
console.log('wrote splash-frames.png');
