import { chromium } from 'playwright';

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
await page.setViewportSize({ width: 1280, height: 800 });
await page.goto('http://localhost:5210', { waitUntil: 'domcontentloaded' });
await page.waitForSelector('#splash .splash__board');

// Measure the board at three points: start (speck), mid-travel, settled.
async function boardAt(ms) {
  await page.evaluate((t) => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = t; } }, ms);
  return page.evaluate(() => {
    const r = document.querySelector('.splash__board').getBoundingClientRect();
    return { w: Math.round(r.width), h: Math.round(r.height) };
  });
}
const speck = await boardAt(200);
const mid = await boardAt(1800);
const settled = await boardAt(4200);

await page.evaluate(() => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = 4200; } });
await page.screenshot({ path: 'C:/Unity/A.Box-client/artifacts/splash-storyboard/live-splash.png' });

await browser.close();
console.log(JSON.stringify({ speck, mid, settled, grew: settled.w > 400 }, null, 2));
