import { chromium } from 'playwright';

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
const errors = [];
page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
page.on('pageerror', e => errors.push('pageerror: ' + e.message));

await page.goto('http://localhost:5210', { waitUntil: 'domcontentloaded' });
await page.waitForSelector('#splash .splash__board');

const vis = () => page.evaluate(() => {
  const s = document.getElementById('splash');
  return { present: !!s, done: s ? s.classList.contains('splash--done') : null };
});

// 1) Stays up well past the old auto-dismiss window (no handoff on its own).
await page.waitForTimeout(4000);
const afterWait = await vis();

// 2) Debug restart button is visible on localhost.
const restartShown = await page.evaluate(() => {
  const b = document.getElementById('splash-restart');
  return b ? !b.hidden : false;
});

// 3) Click the splash -> dismissed.
await page.click('#splash', { position: { x: 60, y: 60 } });
await page.waitForTimeout(700);
const afterClick = await vis();

// 4) Restart button -> splash back, animation reset (board small again at t~0).
await page.click('#splash-restart');
await page.waitForTimeout(150);
const afterRestart = await vis();
const boardW = await page.evaluate(() => {
  const b = document.querySelector('.splash__board');
  return b ? Math.round(b.getBoundingClientRect().width) : null;
});

await browser.close();
console.log(JSON.stringify({ afterWait, restartShown, afterClick, afterRestart, boardWidthAfterRestart: boardW, errors }, null, 2));
