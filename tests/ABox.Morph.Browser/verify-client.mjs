// One-off manual verification of the ABox.Client.Web seam (not part of the test suite).
// Loads the web head, waits for the Projects cards fetched from the live server, and
// reports rendered card titles + any console errors. Run: node verify-client.mjs
import { chromium } from '@playwright/test';

const URL = process.env.CLIENT_URL ?? 'http://localhost:5210/';

const browser = await chromium.launch();
const page = await browser.newPage();
const errors = [];
page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
page.on('pageerror', e => errors.push('pageerror: ' + e.message));

await page.goto(URL, { waitUntil: 'networkidle' });

// Morph cards render the project name in .morph-card-title once the fetch resolves.
await page.waitForSelector('.morph-card-title', { timeout: 15000 });
const titles = await page.$$eval('.morph-card-title', els => els.map(e => e.textContent.trim()));
const subs = await page.$$eval('.morph-card-sub', els => els.map(e => e.textContent.trim()));

console.log('CARD_TITLES=' + JSON.stringify(titles));
console.log('CARD_SUBS=' + JSON.stringify(subs));
console.log('CONSOLE_ERRORS=' + JSON.stringify(errors));

await browser.close();
process.exit(errors.length === 0 && titles.length > 0 ? 0 : 1);
