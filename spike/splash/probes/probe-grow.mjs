import { chromium } from 'playwright';

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
await page.setViewportSize({ width: 1280, height: 800 });
await page.goto('http://localhost:5210', { waitUntil: 'domcontentloaded' });
await page.waitForSelector('#splash .splash__board');

// travel window = pop(0.6)+hold(0.5) .. +travel(1.7) = 1.1s .. 2.8s
async function size(ms) {
  await page.evaluate((t) => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = t; } }, ms);
  return page.evaluate(() => {
    const r = document.querySelector('.splash__board').getBoundingClientRect();
    return { w: Math.round(r.width), yTop: Math.round(r.top) };
  });
}
// sample across the travel: start, 40%, 70%, 90%, end
const s = {
  t1_10: await size(1100),   // travel start
  t1_50: await size(1500),   // before grow-delay elapses (should still be speck)
  t1_60: await size(1600),   // grow starts (~speck)
  t2_20: await size(2200),   // growth window
  t2_80: await size(2800),   // travel end (full board)
};

await browser.close();
console.log(JSON.stringify(s, null, 2));
