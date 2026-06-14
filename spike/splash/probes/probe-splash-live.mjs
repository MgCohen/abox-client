import { chromium } from 'playwright';

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1.5 });
const errors = [];
page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
page.on('pageerror', e => errors.push('pageerror: ' + e.message));

await page.goto('http://localhost:5210', { waitUntil: 'domcontentloaded' });

// Splash should exist immediately, with the engrave filter resolving.
await page.waitForSelector('#splash .splash__board', { timeout: 5000 });
const hasFilter = await page.evaluate(() => !!document.getElementById('splash-engrave'));
const dotBg = await page.evaluate(() => {
  const d = document.querySelector('.splash__dot');
  return d ? getComputedStyle(d).backgroundImage.slice(0, 40) : 'NO DOT';
});

// Grab the intro mid-reveal (freeze ~2.05s) for a live screenshot.
await page.evaluate(() => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = 4300; } });
await page.screenshot({ path: 'C:/Unity/A.Box-client/artifacts/splash-storyboard/live-splash.png' });

// Let it run and confirm the handoff eventually removes the splash.
await page.evaluate(() => { for (const a of document.getAnimations()) a.play(); });
let removed = false;
try { await page.waitForSelector('#splash', { state: 'detached', timeout: 12000 }); removed = true; } catch {}

await browser.close();
console.log(JSON.stringify({ hasFilter, dotBg, removedAfterBoot: removed, errors }, null, 2));
