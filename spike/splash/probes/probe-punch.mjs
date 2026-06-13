import { chromium } from 'playwright';

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
await page.setViewportSize({ width: 1280, height: 800 });
await page.goto('http://localhost:5210', { waitUntil: 'domcontentloaded' });
await page.waitForSelector('#splash .splash__board');

// pop is 0..0.45s. Sample the rendered speck width to catch the overshoot (>20px) then settle (=20px).
async function w(ms) {
  await page.evaluate((t) => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = t; } }, ms);
  return page.evaluate(() => Math.round(document.querySelector('.splash__board').getBoundingClientRect().width * 100) / 100);
}
const samples = {};
for (const t of [60, 150, 250, 320, 450, 600]) samples['t' + t] = await w(t);
const peak = Math.max(...Object.values(samples));

await browser.close();
console.log(JSON.stringify({ samples, peakWidth: peak, overshot: peak > 20.5, settlesTo20: samples.t600 >= 19.5 && samples.t600 <= 20.5 }, null, 2));
