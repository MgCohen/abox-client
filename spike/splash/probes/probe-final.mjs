import { chromium } from 'playwright';

const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
const errors = [];
page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
page.on('pageerror', e => errors.push('pageerror: ' + e.message));

await page.goto('http://localhost:5210', { waitUntil: 'domcontentloaded' });
await page.waitForSelector('#splash .splash__board');

async function at(ms) {
  await page.evaluate((t) => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = t; } }, ms);
  return page.evaluate(() => {
    const b = document.querySelector('.splash__board').getBoundingClientRect();
    const floor = document.querySelector('.splash__dot-floor');
    const ring = document.querySelector('.splash__dot-ring');
    return {
      board: { w: Math.round(b.width), h: Math.round(b.height) },
      dotParts: { floor: !!floor, ring: !!ring },
      ringHasBevel: ring ? getComputedStyle(ring).boxShadow.split('inset').length - 1 : 0
    };
  });
}
const speck = await at(400);
const settled = await at(4300);

await browser.close();
console.log(JSON.stringify({ speckBoard: speck.board, settledBoard: settled.board, dotParts: settled.dotParts, ringInsetShadows: settled.ringHasBevel, grew: settled.board.w > 400, errors }, null, 2));
