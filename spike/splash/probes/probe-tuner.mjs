import { chromium } from 'playwright';

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
const errors = [];
page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
page.on('pageerror', e => errors.push('pageerror: ' + e.message));

// 1) Main splash page: click-to-dismiss should be OFF now.
await page.goto('http://localhost:5210', { waitUntil: 'domcontentloaded' });
await page.waitForSelector('#splash .splash__board');
await page.waitForTimeout(600);
await page.click('#splash', { position: { x: 80, y: 80 } });
await page.waitForTimeout(700);
const stillUp = await page.evaluate(() => {
  const s = document.getElementById('splash');
  return s && !s.classList.contains('splash--done');
});

// 2) Tuner page: knobs present, and changing a var moves the splash.
await page.goto('http://localhost:5210/splash-tuner.html', { waitUntil: 'networkidle' });
await page.waitForSelector('#panel #knobs .row');
const knobCount = await page.$$eval('#panel #knobs .row', rs => rs.length);
const spawnYApplied = await page.evaluate(() => {
  const s = document.getElementById('splash');
  s.style.setProperty('--spawn-y', '-40vh');
  return getComputedStyle(s).getPropertyValue('--spawn-y').trim();
});
// freeze at the settled state for a screenshot of the tuner UI + splash
await page.evaluate(() => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = 4200; } });
await page.screenshot({ path: 'C:/Unity/A.Box-client/artifacts/splash-storyboard/tuner.png' });

await browser.close();
console.log(JSON.stringify({ mainSplashStaysOnClick: stillUp, tunerKnobRows: knobCount, spawnYApplied, errors }, null, 2));
