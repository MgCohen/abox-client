import { test, expect } from '@playwright/test';

// The phone-viewport guardrail (docs/mobile-responsiveness-strategy.md §guardrail): walks the demo
// pages at 390×844 with touch and asserts, per page, the three things that keep the system
// responsive: (1) no horizontal overflow — the #1 phone-breakage symptom; (2) every visible
// interactive control meets the --tap-min floor; (3) a narrow visual baseline, so a narrow
// regression becomes a reviewable image diff exactly like the desktop `visual:` tests.
//
// Runs ONLY in the `mobile-chromium` project (playwright.config.mjs) — the desktop project
// ignores this file, and this file is the only thing the mobile project runs.
//
// Known-broken pages carry a test.fail() annotation (EXPECTED_BROKEN below): the suite stays
// green while the annotated list IS the to-fix checklist for the narrow-form/page-sweep phases.
// Fixing a page makes its test "pass unexpectedly" and fail the suite until its entry is removed
// here — the checklist can't silently rot.

const TAP_MIN = 44;

// The demo routes. Spikes are out of scope (throwaway); the client screens are the gated stage below.
const DEMO_PAGES = ['/', '/morph', '/styles', '/components', '/dashboard', '/layout', '/sequence', '/glass', '/profile'];

// path → one-line symptom. An entry here = expected failure (see header).
const EXPECTED_BROKEN = {
  '/': 'the Explore gallery hand-rolls `.grid` as repeat(2, 1fr) and overflows at 390px (~45px) — WP-7: compose with MorphGrid',
  '/components': 'MorphHeader actions and the avatar/circle row overflow the 390px viewport (~95px) — WP-3 narrow forms',
  '/layout': 'the FLIP layout demo grid overflows the 390px viewport (~136px) — WP-3 grid container queries',
};

// The page has settled: no running Web Animations. Some pages keep an infinite idle pulse, so
// don't fail on a settle timeout — the screenshot assertion disables animations anyway.
const settle = (page, timeout = 6000) =>
  page
    .waitForFunction(
      () => document.getAnimations().filter((a) => a.playState === 'running').length === 0,
      null,
      { timeout },
    )
    .catch(() => {});

async function boot(page, path) {
  await page.goto(path, { waitUntil: 'networkidle' });
  // WASM boot: the framework placeholder is gone and a stage is mounted (the root gallery's
  // layout has no nav, so the stage — present in every layout — is the boot signal).
  await page.waitForFunction(
    () => document.querySelector('.morph-stage') && !document.querySelector('.boot'),
    null,
    { timeout: 30000 },
  );
  await settle(page);
}

async function assertNoHorizontalOverflow(page) {
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  );
  expect(overflow, 'page must not scroll horizontally at 390px').toBeLessThanOrEqual(0);
}

async function assertTapFloor(page) {
  const undersized = await page.evaluate((min) => {
    const out = [];
    for (const el of document.querySelectorAll('.morph-control:not(.morph-control-dense)')) {
      const r = el.getBoundingClientRect();
      const s = getComputedStyle(el);
      if (r.width === 0 || r.height === 0 || s.visibility === 'hidden') continue; // not rendered
      if (r.height < min - 0.5 || r.width < min - 0.5) {
        out.push(`${el.tagName}.${[...el.classList].join('.')} ${Math.round(r.width)}×${Math.round(r.height)}`);
      }
    }
    return out;
  }, TAP_MIN);
  expect(undersized, `every visible control ≥ ${TAP_MIN}px in both dimensions`).toEqual([]);
}

test.describe('phone viewport — Morph demo', () => {
  for (const path of DEMO_PAGES) {
    test(`390×844: ${path}`, async ({ page }) => {
      test.fail(Boolean(EXPECTED_BROKEN[path]), EXPECTED_BROKEN[path]);

      const consoleErrors = [];
      page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
      page.on('pageerror', (e) => consoleErrors.push(String(e)));

      await boot(page, path);
      await assertNoHorizontalOverflow(page);
      await assertTapFloor(page);
      expect(consoleErrors).toEqual([]);

      // Narrow baseline — animations disabled so idle pulses can't flake the diff.
      const name = `mobile-${path === '/' ? 'explore' : path.slice(1)}.png`;
      await expect(page).toHaveScreenshot(name, { fullPage: true, animations: 'disabled' });
    });
  }
});

// Client screens — the same three assertions against the real app (projects, inbox, command
// center). Gated like the manual probes: the web head shares :5210 with the demo and needs the
// ABox.Server on :5179 for data, so this stage runs only when both are actually up — i.e. you
// started `dotnet run --project src/ABox.Client.Web` (plus the server) instead of the demo.
// No baselines here yet: screens are being reshaped by the sweep; assertions are the net.
const CLIENT_PAGES = ['/', '/inbox'];

test.describe('phone viewport — client screens (gated on live server)', () => {
  test.beforeAll(async () => {
    const up = await fetch('http://localhost:5179/projects').then((r) => r.ok, () => false);
    test.skip(!up, 'ABox.Server not running on :5179 — start it (and the web head) to run this stage');
  });

  for (const path of CLIENT_PAGES) {
    test(`390×844 client: ${path}`, async ({ page }) => {
      const consoleErrors = [];
      page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
      page.on('pageerror', (e) => consoleErrors.push(String(e)));

      await page.goto(path, { waitUntil: 'networkidle' });
      const isClient = await page
        .waitForFunction(() => document.querySelector('.brand')?.textContent?.includes('A.Box'), null, { timeout: 15000 })
        .then(() => true, () => false);
      test.skip(!isClient, ':5210 is serving the demo, not the client web head');

      await settle(page);
      await assertNoHorizontalOverflow(page);
      await assertTapFloor(page);
      expect(consoleErrors).toEqual([]);
    });
  }
});
