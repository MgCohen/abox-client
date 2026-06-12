import { chromium } from 'playwright';

const URL = 'http://localhost:5210/layout';
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// Expected arrangements — must mirror Layout.razor's Layouts[] and Next() (index++).
const LAYOUTS = [
  ['A', 'B', 'C', 'D', 'E'],
  ['B', 'A', 'E', 'C', 'F'],
  ['E', 'F', 'G'],
  ['G', 'A', 'C', 'E', 'H', 'B'],
  ['A', 'C', 'E', 'G'],
];
const at = (i) => LAYOUTS[i % LAYOUTS.length];

const results = [];
const ok = (name, pass, detail = '') => { results.push({ name, pass, detail }); console.log(`[${pass ? 'PASS' : 'FAIL'}] ${name}${detail ? ' · ' + detail : ''}`); };

const browser = await chromium.launch();
const page = await browser.newPage();
const consoleErrors = [];
page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
page.on('pageerror', (e) => consoleErrors.push(String(e)));

await page.goto(URL, { waitUntil: 'networkidle' });
// Wait for Blazor boot + the initial layout (5 hosts).
await page.waitForFunction(() => document.querySelectorAll('.layout-grid [data-morph-key]').length === 5, null, { timeout: 30000 });

const keys = () => page.$$eval('.layout-grid [data-morph-key]', (els) => els.map((e) => e.dataset.morphKey));
const settledState = () => page.evaluate(() => {
  const hosts = [...document.querySelectorAll('.layout-grid [data-morph-key]')];
  return {
    keys: hosts.map((h) => h.dataset.morphKey),
    abs: hosts.filter((h) => getComputedStyle(h).position === 'absolute').length,        // stuck leavers
    transformed: hosts.filter((h) => { const t = getComputedStyle(h).transform; return t && t !== 'none'; }).length, // stuck FLIP
    running: document.getAnimations().filter((a) => a.playState === 'running').length,
    dupes: hosts.length !== new Set(hosts.map((h) => h.dataset.morphKey)).size,
  };
});

// Click a demo button by its text.
const click = (label) => page.click(`.btn-row button:has-text("${label}")`);

// Sample, across a window, the peak running-animation count and the peak scale deviation
// of any host transform from identity (proves the FLIP scale path actually animates).
async function sampleTransition(ms) {
  let peakAnims = 0, peakScale = 0;
  const end = Date.now() + ms;
  while (Date.now() < end) {
    const m = await page.evaluate(() => {
      const anims = document.getAnimations().filter((a) => a.playState === 'running').length;
      let scale = 0;
      for (const h of document.querySelectorAll('.layout-grid [data-morph-key]')) {
        const t = getComputedStyle(h).transform;
        if (t && t.startsWith('matrix')) {
          const n = t.slice(t.indexOf('(') + 1, t.indexOf(')')).split(',').map(Number);
          scale = Math.max(scale, Math.abs(n[0] - 1), Math.abs(n[3] - 1)); // |a-1|,|d-1| of the matrix
        }
      }
      return { anims, scale };
    });
    peakAnims = Math.max(peakAnims, m.anims);
    peakScale = Math.max(peakScale, m.scale);
    await sleep(16);
  }
  return { peakAnims, peakScale };
}

const eq = (a, b) => a.length === b.length && a.every((x, i) => x === b[i]);
const sorted = (a) => [...a].sort();
const sameSet = (a, b) => eq(sorted(a), sorted(b));

// 0) Initial render is the first layout, in order.
ok('initial layout renders L0 in order', eq(await keys(), at(0)), (await keys()).join(','));

// 1) Single transition L0→L1: move + enter + leave concurrent, and B (survivor) grows → scale.
const transition = click('Next layout');
const { peakAnims: peak, peakScale } = await sampleTransition(550);
await transition;
ok('single transition · animations run concurrently', peak >= 3, `peak=${peak}`);
ok('single transition · survivor resize runs the FLIP scale path', peakScale > 0.02, `peakScale=${peakScale.toFixed(3)}`);

// ... and settles to exactly L1, no orphans / stuck transforms / dupes.
await page.waitForFunction(() => document.getAnimations().filter((a) => a.playState === 'running').length === 0, null, { timeout: 5000 });
let s = await settledState();
ok('single transition · settles to exactly L1', eq(s.keys, at(1)), s.keys.join(','));
ok('single transition · 0 stuck leavers / transforms / dupes / running',
   s.abs === 0 && s.transformed === 0 && !s.dupes && s.running === 0,
   `abs=${s.abs} transform=${s.transformed} dupes=${s.dupes} running=${s.running}`);

// 2) Pure reorder — Shuffle reverses; every card survives and moves, none enter/leave.
const reorderBefore = await keys();
const shuffle = click('Shuffle');
const r2 = await sampleTransition(550);
await shuffle;
await page.waitForFunction(() => document.getAnimations().filter((a) => a.playState === 'running').length === 0, null, { timeout: 5000 });
s = await settledState();
ok('reorder (Shuffle) · all survivors move', r2.peakAnims >= 1, `peak=${r2.peakAnims}`);
ok('reorder (Shuffle) · settles to the reversed order',
   eq(s.keys, [...reorderBefore].reverse()) && s.abs === 0 && s.transformed === 0,
   s.keys.join(','));

// 3) Rapid ×7 interrupts settle to the exact final layout, no leaks.
// Index is 1 (one Next); Shuffle didn't touch _index. Rapid does 7 Nexts → index 8 → L(8).
await click('Rapid ×7');
await sleep(7 * 85 + 1200);
await page.waitForFunction(() => document.getAnimations().filter((a) => a.playState === 'running').length === 0, null, { timeout: 6000 }).catch(() => {});
s = await settledState();
ok('rapid ×7 · settles to exactly L8', eq(s.keys, at(8)), `${s.keys.join(',')} vs ${at(8).join(',')}`);
ok('rapid ×7 · 0 orphan leavers / transforms / dupes / running',
   s.abs === 0 && s.transformed === 0 && !s.dupes && s.running === 0,
   `abs=${s.abs} transform=${s.transformed} dupes=${s.dupes} running=${s.running}`);

// 3b) Shared-element hero — promote a tile; that one element both translates and scales.
await click('Reset');
await sleep(600);
// Sample per-host translate+scale while promoting tile C (currently at slot 3 → flies to slot 1).
const heroBtn = page.locator('.hero-grid [data-morph-key="C"] button');
const heroSample = (async () => { await heroBtn.click(); })();
let heroPeak = { dist: 0, scale: 0 };
{
  const end = Date.now() + 550;
  while (Date.now() < end) {
    const m = await page.evaluate(() => {
      const h = document.querySelector('.hero-grid [data-morph-key="C"]');
      const t = h && getComputedStyle(h).transform;
      if (!t || !t.startsWith('matrix')) return { dist: 0, scale: 0 };
      const n = t.slice(t.indexOf('(') + 1, t.indexOf(')')).split(',').map(Number);
      return { dist: Math.hypot(n[4], n[5]), scale: Math.max(Math.abs(n[0] - 1), Math.abs(n[3] - 1)) };
    });
    heroPeak.dist = Math.max(heroPeak.dist, m.dist);
    heroPeak.scale = Math.max(heroPeak.scale, m.scale);
    await sleep(16);
  }
}
await heroSample;
await page.waitForFunction(() => document.getAnimations().filter((a) => a.playState === 'running').length === 0, null, { timeout: 5000 });
const heroKeys = await page.$$eval('.hero-grid [data-morph-key]', (els) => els.map((e) => e.dataset.morphKey));
ok('hero · one element both moves and resizes', heroPeak.dist > 20 && heroPeak.scale > 0.02, `dist=${heroPeak.dist.toFixed(0)} scale=${heroPeak.scale.toFixed(3)}`);
ok('hero · promoted tile sorts to the front', eq(heroKeys, ['C', 'A', 'B', 'D']), heroKeys.join(','));

// 4) No console / page errors.
ok('no console / page errors', consoleErrors.length === 0, consoleErrors.slice(0, 3).join(' | '));

await browser.close();
const passed = results.filter((r) => r.pass).length;
console.log(`\n${passed}/${results.length}`);
process.exit(passed === results.length ? 0 : 1);
