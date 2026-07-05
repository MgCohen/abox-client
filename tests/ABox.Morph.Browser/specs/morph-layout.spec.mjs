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
      let peakAnims = 0, peakScale = 0, leaverSeen = false, leaverDrift = 0;
      const end = Date.now() + 550;
      while (Date.now() < end) {
        const m = await page.evaluate(() => {
          const anims = document.getAnimations().filter((a) => a.playState === 'running').length;
          let scale = 0;
          for (const h of document.querySelectorAll('.layout-grid [data-morph-key]')) {
            const t = getComputedStyle(h).transform;
            if (t && t.startsWith('matrix')) {
              const n = t.slice(t.indexOf('(') + 1, t.indexOf(')')).split(',').map(Number);
              scale = Math.max(scale, Math.abs(n[0] - 1), Math.abs(n[3] - 1));
            }
          }
          const d = document.querySelector('.layout-grid [data-morph-key="D"]');
          const leaver = d && getComputedStyle(d).position === 'absolute'
            ? { left: d.offsetLeft, top: d.offsetTop }
            : null;
          return { anims, scale, leaver };
        });
        peakAnims = Math.max(peakAnims, m.anims);
        peakScale = Math.max(peakScale, m.scale);
        if (m.leaver) {
          leaverSeen = true;
          leaverDrift = Math.max(leaverDrift,
            Math.abs(m.leaver.left - leaverFirst.left), Math.abs(m.leaver.top - leaverFirst.top));
        }
        await sleep(16);
      }
      await transition;
      expect(peakAnims, 'animations run concurrently (move+enter+leave)').toBeGreaterThanOrEqual(3);
      expect(peakScale, 'survivor resize runs the FLIP scale path').toBeGreaterThan(0.02);
      expect(leaverSeen, 'the leaver was observed pinned (position: absolute) mid-flight').toBe(true);
      expect(leaverDrift, 'the pinned leaver sits on its FIRST rect (no containing-block drift)').toBeLessThanOrEqual(1);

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
      const heroSample = heroBtn.click();
      const heroPeak = { dist: 0, scale: 0 };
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
      await heroSample;
      await settle(page);
      expect(heroPeak.dist, 'hero tile moves').toBeGreaterThan(20);
      expect(heroPeak.scale, 'hero tile resizes').toBeGreaterThan(0.02);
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
