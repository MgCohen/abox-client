// Manual verification of the MAUI (PC) head: attach Playwright to the app's embedded
// WebView2 over CDP and inspect the real Blazor DOM rendered inside the native window.
// Launch the app first with WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=--remote-debugging-port=9222.
import { chromium } from '@playwright/test';

const CDP = process.env.CDP ?? 'http://localhost:9222';
const browser = await chromium.connectOverCDP(CDP);
const ctx = browser.contexts()[0];
const page = ctx.pages().find(p => p.url().startsWith('https://0.0.0')) ?? ctx.pages()[0];

const errors = [];
page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
page.on('pageerror', e => errors.push('pageerror: ' + e.message));

await page.waitForSelector('.morph-card-title', { timeout: 15000 });
const titles = await page.$$eval('.morph-card-title', els => els.map(e => e.textContent.trim()));
const subs = await page.$$eval('.morph-card-sub', els => els.map(e => e.textContent.trim()));

console.log('PAGE_URL=' + page.url());
console.log('CARD_TITLES=' + JSON.stringify(titles));
console.log('CARD_SUBS=' + JSON.stringify(subs));
console.log('CONSOLE_ERRORS=' + JSON.stringify(errors));

await page.screenshot({ path: process.env.OUT ?? 'maui-projects.png' });
console.log('wrote ' + (process.env.OUT ?? 'maui-projects.png'));

await browser.close(); // detaches CDP; does NOT close the MAUI app
process.exit(errors.length === 0 && titles.length > 0 ? 0 : 1);
