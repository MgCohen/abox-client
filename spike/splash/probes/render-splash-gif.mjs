import { chromium } from 'playwright';
import { mkdirSync, rmSync } from 'node:fs';

const dir = 'C:/Unity/A.Box-client/artifacts/splash-storyboard';
const frameDir = `${dir}/gif-frames`;
rmSync(frameDir, { recursive: true, force: true });
mkdirSync(frameDir, { recursive: true });

const step = 70;     // ms between frames
const end = 4600;    // total duration captured
const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });
await page.setViewportSize({ width: 1180, height: 740 });
await page.goto('file:///' + dir + '/preview.html', { waitUntil: 'networkidle' });

let i = 0;
for (let t = 0; t <= end; t += step) {
  await page.evaluate((ms) => {
    for (const a of document.getAnimations()) { a.pause(); a.currentTime = ms; }
  }, t);
  await page.screenshot({ path: `${frameDir}/f-${String(i).padStart(3, '0')}.png` });
  i++;
}
await browser.close();
console.log('captured ' + i + ' frames');
