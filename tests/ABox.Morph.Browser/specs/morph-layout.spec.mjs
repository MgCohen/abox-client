import { test, expect } from '@playwright/test';

// Expected arrangements — must mirror src/ABox.Morph.Demo/Pages/Layout.razor's Layouts[] and Next() (index++).
const LAYOUTS = [
  ['A', 'B', 'C', 'D', 'E'],
  ['B', 'A', 'E', 'C', 'F'],
  ['E', 'F', 'G'],
  ['G', 'A', 'C', 'E', 'H', 'B'],
  ['A', 'C', 'E', 'G'],
];
const at = (i) => LAYOUTS[i % LAYOUTS.length];
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

// No running Web Animations anywhere on the page — the engine has settled.
const settle = (page, timeout = 5000) =>
  page.waitForFunction(
    () => document.getAnimations().filter((a) => a.playState === 'running').length === 0,
    null,
    { timeout },
  );

test.describe('Morph /layout engine', () => {
  test('runs transitions concurrently, animates FLIP scale, and settles leak-free', async ({ page }) => {
    const consoleErrors = [];
    page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('pageerror', (e) => consoleErrors.push(String(e)));

    await page.goto('/layout', { waitUntil: 'networkidle' });
    // Wait for Blazor boot + the initial layout (5 hosts).
    await page.waitForFunction(
      () => document.querySelectorAll('.layout-grid [data-morph-key]').length === 5,
      null,
      { timeout: 30000 },
    );

    const keys = (root = '.layout-grid') =>
      page.$$eval(`${root} [data-morph-key]`, (els) => els.map((e) => e.dataset.morphKey));

    const settledState = () => page.evaluate(() => {
      const hosts = [...document.querySelectorAll('.layout-grid [data-morph-key]')];
      return {
        keys: hosts.map((h) => h.dataset.morphKey),
        abs: hosts.filter((h) => getComputedStyle(h).position === 'absolute').length,            // stuck leavers
        transformed: hosts.filter((h) => { const t = getComputedStyle(h).transform; return t && t !== 'none'; }).length, // stuck FLIP
        running: document.getAnimations().filter((a) => a.playState === 'running').length,
        dupes: hosts.length !== new Set(hosts.map((h) => h.dataset.morphKey)).size,
      };
    });

    // Click a demo button by its text.
    const click = (label) => page.click(`.btn-row button:has-text("${label}")`);

    // THE mid-flight sampler — every transition assertion below reads from this one loop.
    // Across a window it records, for the hosts under `root`:
    //   peakAnims  — peak running-animation count (proves concurrency)
    //   peakScale  — peak |scale − 1| of ANY host transform (proves the FLIP scale path)
    //   track: key — additionally, that host's peak translate distance (trackDist) and its own
    //                peak scale (trackScale) — the shared-element hero assertions
    //   pin: {key,left,top} — while that host is absolutely positioned (a leaver mid-flight),
    //                that it was seen (pinSeen) and its max layout-box drift from the given
    //                FIRST offsets (pinDrift) — the containing-block regression gate
    async function sampleTransition(ms, { root = '.layout-grid', track = null, pin = null } = {}) {
      let peakAnims = 0, peakScale = 0, trackDist = 0, trackScale = 0, pinSeen = false, pinDrift = 0;
      const end = Date.now() + ms;
      while (Date.now() < end) {
        const m = await page.evaluate(({ root, track, pinKey }) => {
          const anims = document.getAnimations().filter((a) => a.playState === 'running').length;
          let scale = 0, dist = 0, tScale = 0, pin = null;
          for (const h of document.querySelectorAll(`${root} [data-morph-key]`)) {
            const t = getComputedStyle(h).transform;
            if (t && t.startsWith('matrix')) {
              const n = t.slice(t.indexOf('(') + 1, t.indexOf(')')).split(',').map(Number);
              const s = Math.max(Math.abs(n[0] - 1), Math.abs(n[3] - 1)); // |a-1|,|d-1| of the matrix
              scale = Math.max(scale, s);
              if (h.dataset.morphKey === track) {
                dist = Math.hypot(n[4], n[5]);
                tScale = s;
              }
            }
            if (h.dataset.morphKey === pinKey && getComputedStyle(h).position === 'absolute')
              pin = { left: h.offsetLeft, top: h.offsetTop };
          }
          return { anims, scale, dist, tScale, pin };
        }, { root, track, pinKey: pin?.key ?? null });
        peakAnims = Math.max(peakAnims, m.anims);
        peakScale = Math.max(peakScale, m.scale);
        trackDist = Math.max(trackDist, m.dist);
        trackScale = Math.max(trackScale, m.tScale);
        if (m.pin) {
          pinSeen = true;
          pinDrift = Math.max(pinDrift,
            Math.abs(m.pin.left - pin.left), Math.abs(m.pin.top - pin.top));
        }
        await sleep(16);
      }
      return { peakAnims, peakScale, trackDist, trackScale, pinSeen, pinDrift };
    }

    await test.step('initial render is L0, in order', async () => {
      expect(await keys()).toEqual(at(0));
    });

    await test.step('single transition L0→L1: concurrent move/enter/leave + survivor FLIP scale', async () => {
      // FIRST rect of the leaver (D leaves L0→L1) as layout-box offsets — transform-independent,
      // relative to .morph-layout (the offsetParent, and the origin measureRects reports from).
      const leaverFirst = await page.evaluate(() => {
        const h = document.querySelector('.layout-grid [data-morph-key="D"]');
        return { left: h.offsetLeft, top: h.offsetTop, width: h.offsetWidth, height: h.offsetHeight };
      });

      const transition = click('Next layout');
      // Sample concurrency/scale AND the leaver's pin: while D is absolutely positioned
      // mid-flight, its layout box must sit exactly on its FIRST rect — a containing-block or
      // measurement-origin regression (e.g. from CSS containment changes) shows up here as a jump.
      const s1 = await sampleTransition(550, { pin: { key: 'D', left: leaverFirst.left, top: leaverFirst.top } });
      await transition;
      expect(s1.peakAnims, 'animations run concurrently (move+enter+leave)').toBeGreaterThanOrEqual(3);
      expect(s1.peakScale, 'survivor resize runs the FLIP scale path').toBeGreaterThan(0.02);
      expect(s1.pinSeen, 'the leaver was observed pinned (position: absolute) mid-flight').toBe(true);
      expect(s1.pinDrift, 'the pinned leaver sits on its FIRST rect (no containing-block drift)').toBeLessThanOrEqual(1);

      await settle(page);
      const s = await settledState();
      expect(s.keys, 'settles to exactly L1').toEqual(at(1));
      expect(s, '0 stuck leavers / transforms / dupes / running')
        .toMatchObject({ abs: 0, transformed: 0, dupes: false, running: 0 });
    });

    await test.step('pure reorder (Shuffle): every card survives and moves, none enter/leave', async () => {
      const before = await keys();
      const shuffle = click('Shuffle');
      const { peakAnims } = await sampleTransition(550);
      await shuffle;
      await settle(page);
      const s = await settledState();
      expect(peakAnims, 'all survivors move').toBeGreaterThanOrEqual(1);
      expect(s.keys, 'settles to the reversed order').toEqual([...before].reverse());
      expect(s).toMatchObject({ abs: 0, transformed: 0 });
    });

    await test.step('rapid ×7 interrupts settle to the exact final layout, no leaks', async () => {
      // Index is 1 (one Next); Shuffle didn't touch _index. Rapid does 7 Nexts → index 8 → L(8).
      await click('Rapid ×7');
      await sleep(7 * 85 + 1200);
      await settle(page, 6000).catch(() => {});
      const s = await settledState();
      expect(s.keys, 'settles to exactly L8').toEqual(at(8));
      expect(s, '0 orphan leavers / transforms / dupes / running')
        .toMatchObject({ abs: 0, transformed: 0, dupes: false, running: 0 });
    });

    await test.step('shared-element hero: one tile both translates and scales to the front', async () => {
      await click('Reset');
      await sleep(600);
      // Promote tile C (currently at slot 3 → flies to slot 1); sample its translate+scale.
      const heroBtn = page.locator('.hero-grid [data-morph-key="C"] button');
      const heroClick = heroBtn.click();
      const hero = await sampleTransition(550, { root: '.hero-grid', track: 'C' });
      await heroClick;
      await settle(page);
      expect(hero.trackDist, 'hero tile moves').toBeGreaterThan(20);
      expect(hero.trackScale, 'hero tile resizes').toBeGreaterThan(0.02);
      expect(await keys('.hero-grid'), 'promoted tile sorts to the front').toEqual(['C', 'A', 'B', 'D']);
    });

    await test.step('no console / page errors throughout', async () => {
      expect(consoleErrors).toEqual([]);
    });
  });

  // Visual baseline of the settled grid. First run writes the snapshot; later runs diff against it
  // (this is the before/after capability — `npm run test:update` to accept an intended change).
  test('visual: settled /layout grid matches baseline', async ({ page }) => {
    await page.goto('/layout', { waitUntil: 'networkidle' });
    await page.waitForFunction(
      () => document.querySelectorAll('.layout-grid [data-morph-key]').length === 5,
      null,
      { timeout: 30000 },
    );
    await settle(page);
    await expect(page.locator('.layout-grid')).toHaveScreenshot('layout-grid-settled.png');
  });
});
