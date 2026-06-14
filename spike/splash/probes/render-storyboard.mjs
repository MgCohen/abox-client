import { chromium } from 'playwright';

const dir = 'C:/Unity/A.Box-client/artifacts/splash-storyboard';
const browser = await chromium.launch();
const page = await browser.newPage({ deviceScaleFactor: 2 });
await page.goto('file:///' + dir + '/storyboard.html', { waitUntil: 'networkidle' });
const el = await page.$('#cap');
await el.screenshot({ path: `${dir}/storyboard.png` });
await browser.close();
console.log('wrote storyboard.png');
