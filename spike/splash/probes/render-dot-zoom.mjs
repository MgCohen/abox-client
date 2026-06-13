import { chromium } from 'playwright';

const dir = 'C:/Unity/A.Box-client/artifacts/splash-storyboard';
const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 4 });
await page.setViewportSize({ width: 1180, height: 740 });
await page.goto('file:///' + dir + '/preview.html', { waitUntil: 'networkidle' });
await page.evaluate(() => { for (const a of document.getAnimations()) { a.pause(); a.currentTime = 4300; } });

const word = await page.$('.splash__word');
await word.screenshot({ path: `${dir}/dot-zoom.png` });
await browser.close();
console.log('wrote dot-zoom.png');
