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

// Everything a finger can hit — the strategy's pillar is "every visible interactive element",
// not just Morph controls: shell nav links, back-links and raw inputs are held to the same
// floor (their coarse-pointer rules live in the shells' app.css). Dense controls opt out.
const TAP_TARGETS =
  ':is(a, button, input, select, textarea, [role="button"], .morph-control):not(.morph-control-dense)';

// The demo routes. Spikes are out of scope (throwaway); the client screens are the gated stage below.
const DEMO_PAGES = ['/', '/morph', '/styles', '/components', '/dashboard', '/layout', '/sequence', '/glass', '/profile'];

// path → one-line symptom. An entry here = expected failure (see header). Currently empty:
// the initial entries (/, /components, /layout) were fixed by the narrow-form and demo-CSS work.
const EXPECTED_BROKEN = {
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
  const undersized = await page.evaluate(({ min, sel }) => {
    const out = [];
    for (const el of document.querySelectorAll(sel)) {
      const r = el.getBoundingClientRect();
      const s = getComputedStyle(el);
      if (r.width === 0 || r.height === 0 || s.visibility === 'hidden') continue; // not rendered
      if (r.height < min - 0.5 || r.width < min - 0.5) {
        out.push(`${el.tagName}.${[...el.classList].join('.')} ${Math.round(r.width)}×${Math.round(r.height)}`);
      }
    }
    return out;
  }, { min: TAP_MIN, sel: TAP_TARGETS });
  expect(undersized, `every visible interactive element ≥ ${TAP_MIN}px in both dimensions`).toEqual([]);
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

      // Narrow baseline — animations disabled so idle pulses can't flake the diff. Quirk to
      // know: toHaveScreenshot's full-page capture path suspends the touch emulation, so the
      // image shows the FINE-pointer layout (no --tap-min floors). The floors are still
      // guarded — by assertTapFloor on the live page above — and the baseline stays stable
      // either way; just don't expect to SEE the floors in these pngs.
      const name = `mobile-${path === '/' ? 'explore' : path.slice(1)}.png`;
      await expect(page).toHaveScreenshot(name, { fullPage: true, animations: 'disabled' });
    });
  }
});

// MorphActionRow — the probe additions the action-overflow memo pins for when the pattern lands
// (docs/action-overflow-research.md): at phone width the header-hosted 5-action row must have
// collapsed something into the ⋯ menu; the trigger meets the tap floor (it's a .morph-control,
// but assert it — it's the one control that appears only when needed); CONSERVATION OF ACTIONS
// (visible row buttons + menu items = N, labels matching); and the visible set is STABLE across
// settled frames (the anti-oscillation guarantee: cached widths + reserved ⋯ width).
test.describe('phone viewport — MorphActionRow overflow', () => {
  test('390×844: /components action rows collapse, conserve and settle', async ({ page }) => {
    await boot(page, '/components');

    const rows = page.locator('.morph-action-row');
    expect(await rows.count()).toBeGreaterThan(0);

    const snapshot = () =>
      page.evaluate(() =>
        [...document.querySelectorAll('.morph-action-row')].map((row) => ({
          total: row.querySelectorAll('[data-overflow-item]').length,
          visible: [...row.querySelectorAll('[data-overflow-item]:not([data-overflow-hidden])')]
            .map((el) => el.textContent.trim()),
          menu: [...row.querySelectorAll('.morph-menu-item')].map((el) => el.textContent.trim()),
          moreHidden: row.querySelector('[data-overflow-more]').hasAttribute('data-overflow-hidden'),
          moreRect: row.querySelector('[data-overflow-more]').getBoundingClientRect().toJSON(),
        })),
      );

    const first = await snapshot();
    for (const row of first) {
      // Conservation: every action renders exactly once — as a row button or a menu item.
      expect(row.visible.length + row.menu.length).toBe(row.total);
      // When anything overflowed, the ⋯ trigger is present and at the tap floor.
      if (row.menu.length > 0) {
        expect(row.moreHidden).toBe(false);
        expect(row.moreRect.width).toBeGreaterThanOrEqual(TAP_MIN - 0.5);
        expect(row.moreRect.height).toBeGreaterThanOrEqual(TAP_MIN - 0.5);
      }
    }
    // At 390px the 7-action mail row cannot hold everything — the menu is genuinely exercised.
    expect(first.some((row) => row.menu.length > 0)).toBe(true);

    // Stability: two frames later the visible sets are identical (no measure→hide→show cycling).
    await page.evaluate(
      () => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(r))),
    );
    const second = await snapshot();
    expect(second.map((row) => row.visible)).toEqual(first.map((row) => row.visible));

    // The one-line contract: a MorphHeader hosting a row keeps its text and actions on ONE line
    // (the wrap/stack narrow forms are replaced), with nothing painting outside the band.
    const headerBands = await page.evaluate(() =>
      [...document.querySelectorAll('.morph-header')]
        .filter((h) => h.querySelector('.morph-action-row'))
        .map((h) => {
          const band = h.getBoundingClientRect();
          const text = h.querySelector('.morph-header-text').getBoundingClientRect();
          const actions = h.querySelector('.morph-header-actions').getBoundingClientRect();
          return {
            sideBySide: actions.left >= text.left,
            overlap: Math.min(text.bottom, actions.bottom) - Math.max(text.top, actions.top),
            inside: actions.right <= band.right + 0.5 && text.left >= band.left - 0.5,
          };
        }),
    );
    expect(headerBands.length).toBeGreaterThan(0);
    for (const b of headerBands) {
      expect(b.sideBySide, 'actions sit beside the text, not below it').toBe(true);
      expect(b.overlap, 'text and actions share the same line').toBeGreaterThan(0);
      expect(b.inside, 'nothing paints outside the band').toBe(true);
    }
  });
});

// Client screens — the same three assertions against the real app (projects, inbox, command
// center). Gated like the manual probes: this stage needs the ABox.Server (or a stub) on :5179
// for data, and the web head itself — by default on :5210 in place of the demo (`dotnet run
// --project src/ABox.Client.Web`), or wherever ABOX_CLIENT_BASE points if the demo is occupying
// :5210 (e.g. ABOX_CLIENT_BASE=http://localhost:5211). The API base is pinned per-page via the
// head's documented localStorage override so the stage works without the same-origin /api proxy.
// No baselines here yet: screens are being reshaped by the sweep; assertions are the net.
const CLIENT_BASE = process.env.ABOX_CLIENT_BASE ?? '';
const CLIENT_PAGES = ['/', '/inbox', '/projects/11111111-1111-1111-1111-111111111111'];

test.describe('phone viewport — client screens (gated on live server)', () => {
  test.beforeAll(async () => {
    const up = await fetch('http://localhost:5179/projects', { signal: AbortSignal.timeout(3000) })
      .then((r) => r.ok, () => false);
    test.skip(!up, 'ABox.Server not running on :5179 — start it (and the web head) to run this stage');
  });

  for (const path of CLIENT_PAGES) {
    test(`390×844 client: ${path}`, async ({ page }) => {
      const consoleErrors = [];
      page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
      page.on('pageerror', (e) => consoleErrors.push(String(e)));

      await page.addInitScript(() => localStorage.setItem('aboxApiBase', 'http://localhost:5179/'));
      await page.goto(`${CLIENT_BASE}${path}`, { waitUntil: 'networkidle' });
      // Which app is this? The client's topbar has .brand; the demo has none anywhere, so the
      // demo resolves 'demo' fast (no dead 30s wait) while a cold-booting client still gets the
      // full WASM-boot budget the demo stage grants (30s) before we conclude anything.
      const served = await page
        .waitForFunction(
          () => (document.querySelector('.brand')?.textContent?.includes('A.Box') ? 'client'
            : document.querySelector('.morph-stage') && !document.querySelector('.boot') ? 'demo' : null),
          null,
          { timeout: 30000 },
        )
        .then((h) => h.jsonValue(), () => 'unknown');
      test.skip(served !== 'client', `the client web head is not what is serving here (got: ${served})`);

      await settle(page);
      await assertNoHorizontalOverflow(page);
      await assertTapFloor(page);
      expect(consoleErrors).toEqual([]);
    });
  }
});
