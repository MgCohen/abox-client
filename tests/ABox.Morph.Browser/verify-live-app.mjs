// Throwaway probe: load the deployed main client and assert it renders REAL backend data.
// Loads https://abox-app.pages.dev, waits for project names served by api.duckduckweasel.com,
// and fails on any console/page error. Not part of the suite — run ad hoc with `node verify-live-app.mjs`.
import { chromium } from '@playwright/test';

const URL = process.argv[2] ?? 'https://abox-app.pages.dev';
// Real project names returned by GET /projects (verified independently).
const EXPECT = ['card-framework', 'scaffold', 'gear-engine'];

// Optional: map the backend host to a fixed IP inside Chromium, to bypass a flaky LOCAL
// resolver (this machine negative-caches the brand-new tunnel hostname; real devices resolve
// it fine via public DNS). Pass the CF edge IP as argv[3]. SNI/Host stay correct, so this is
// the same edge path a real visitor takes.
const mapIp = process.argv[3];
const launchArgs = mapIp
  ? { args: [`--host-resolver-rules=MAP api.duckduckweasel.com ${mapIp}`] }
  : {};
const browser = await chromium.launch(launchArgs);
const page = await browser.newPage();
const errors = [];
page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
page.on('pageerror', e => errors.push(`pageerror: ${e.message}`));
const apiCalls = [];
page.on('response', r => { if (r.url().includes('api.duckduckweasel.com')) apiCalls.push(`${r.status()} ${r.url()}`); });

console.log(`Loading ${URL} ...`);
await page.goto(URL, { waitUntil: 'networkidle', timeout: 60000 });

// Give the WASM runtime + first fetch time to settle.
let bodyText = '';
const deadline = Date.now() + 30000;
let found = [];
while (Date.now() < deadline) {
  bodyText = await page.evaluate(() => document.body.innerText);
  found = EXPECT.filter(n => bodyText.includes(n));
  if (found.length === EXPECT.length) break;
  await page.waitForTimeout(1000);
}

console.log('\n--- API calls to backend ---');
console.log(apiCalls.length ? apiCalls.join('\n') : '(none observed)');
console.log('\n--- Expected project names found ---');
console.log(`${found.length}/${EXPECT.length}: [${found.join(', ')}]`);
console.log('\n--- Console / page errors ---');
console.log(errors.length ? errors.join('\n') : '(none)');

await browser.close();

const ok = found.length === EXPECT.length && errors.length === 0;
console.log(`\n${ok ? 'PASS' : 'FAIL'} — live app ${ok ? 'renders real backend data with no errors' : 'did NOT render expected data / had errors'}`);
process.exit(ok ? 0 : 1);
