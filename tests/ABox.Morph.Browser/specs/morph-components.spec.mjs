import { test, expect } from '@playwright/test';

// Verification net for the /components catalog. A static screenshot can't see the *states* that
// make a control a control — focus ring, disabled dimming, the press inset, and @bind round-trips —
// so this probe samples computed styles and drives real interaction, mirroring the getComputedStyle
// approach in morph-layout.spec.mjs. The demo is Blazor WebAssembly (standalone, no SSR prerender),
// so there is no inert-prerender phase: the page is blank until WASM boots, then fully interactive.

const ACCENT = 'rgb(109, 94, 252)'; // --accent #6d5efc

// No running Web Animations anywhere — the page has settled.
const settle = (page, timeout = 5000) =>
  page.waitForFunction(
    () => document.getAnimations().filter((a) => a.playState === 'running').length === 0,
    null,
    { timeout },
  );

async function bootComponents(page) {
  await page.goto('/components', { waitUntil: 'networkidle' });
  // Wait for WASM boot: the interactive controls are present in the live DOM.
  await page.waitForFunction(
    () => document.querySelectorAll('.morph-toggle').length > 0,
    null,
    { timeout: 30000 },
  );
  await settle(page);
}

test.describe('Morph /components catalog', () => {
  test('control-atom state vocabulary + @bind round-trips', async ({ page }) => {
    const consoleErrors = [];
    page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('pageerror', (e) => consoleErrors.push(String(e)));

    await bootComponents(page);

    await test.step('focus ring — keyboard focus on a control shows the shared accent outline', async () => {
      // :focus-visible only matches keyboard modality, so Tab in (programmatic .focus() would not).
      let found = null;
      for (let i = 0; i < 40 && !found; i++) {
        await page.keyboard.press('Tab');
        found = await page.evaluate(() => {
          const el = document.activeElement;
          if (!el || !el.classList.contains('morph-control')) return null;
          const s = getComputedStyle(el);
          return { width: s.outlineWidth, style: s.outlineStyle, color: s.outlineColor };
        });
      }
      expect(found, 'a .morph-control became keyboard-focused').not.toBeNull();
      expect(found.style).toBe('solid');
      expect(found.width).toBe('2px');
      expect(found.color).toBe(ACCENT);
    });

    await test.step('disabled — shared dimming token applies', async () => {
      const disabled = page.locator('.morph-button:disabled').first();
      expect(await disabled.evaluate((el) => getComputedStyle(el).opacity)).toBe('0.5');
    });

    await test.step('press — :active swaps the raised button to the canonical inset', async () => {
      const btn = page.locator('.morph-button:not(:disabled)').first();
      const rest = await btn.evaluate((el) => getComputedStyle(el).boxShadow);
      expect(rest, 'rests raised (no inset)').not.toContain('inset');
      const box = await btn.boundingBox();
      await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
      await page.mouse.down();
      const active = await btn.evaluate((el) => getComputedStyle(el).boxShadow);
      await page.mouse.up();
      expect(active, 'presses into an inset').toContain('inset');
    });

    await test.step('MorphToggle — @bind round-trips and tokens land on track + knob', async () => {
      const toggle = page.locator('.morph-toggle').first();
      // Token shadows: track is the inset groove, ::before knob is raised.
      const track = await toggle.evaluate((el) => getComputedStyle(el).boxShadow);
      const knob = await toggle.evaluate((el) => getComputedStyle(el, '::before').boxShadow);
      expect(track, 'track is an inset groove').toContain('inset');
      expect(knob, 'knob carries a raised shadow').not.toBe('none');

      // Bind: the demo card prints "on"/"off"; flipping the switch flips the bound label.
      await expect(page.getByText('on', { exact: true })).toBeVisible();
      const before = await toggle.isChecked();
      await toggle.click();
      expect(await toggle.isChecked()).toBe(!before);
      await expect(page.getByText('off', { exact: true })).toBeVisible();
    });

    await test.step('MorphSlider — keyboard step round-trips through @bind; min/max honoured', async () => {
      const slider = page.locator('.morph-slider').first();
      expect(await slider.getAttribute('min')).toBe('0');
      expect(await slider.getAttribute('max')).toBe('100');
      // (The inset-track / raised-thumb shadows live on the ::-webkit-slider-* shadow-DOM
      //  pseudo-elements, which Chromium does not expose via getComputedStyle — the visual
      //  baseline below is their regression net. Here we assert the functional @bind contract.)

      await slider.focus();
      const start = Number(await slider.inputValue());
      await page.keyboard.press('ArrowRight'); // Step = 1
      const after = Number(await slider.inputValue());
      expect(after, 'arrow steps the native value').toBe(start + 1);
      // The bound "value: N" label tracks the input live (oninput).
      await expect(page.getByText(`value: ${after}`)).toBeVisible();
    });

    await test.step('accessible names — controls expose a role + name to assistive tech', async () => {
      await expect(page.getByRole('checkbox', { name: 'Demo toggle' })).toBeVisible();
      await expect(page.getByRole('slider', { name: 'Demo level' })).toBeVisible();
    });

    await test.step('no console / page errors throughout', async () => {
      expect(consoleErrors).toEqual([]);
    });
  });

  // Visual baseline of the settled catalog. First run writes the snapshot; later runs diff it
  // (`npm run test:update` accepts an intended change). Snapshots are per-platform — the committed
  // baseline tracks the author's OS; other platforms generate their own on first run.
  test('visual: settled /components catalog matches baseline', async ({ page }) => {
    await bootComponents(page);
    await expect(page).toHaveScreenshot('components-settled.png', { fullPage: true });
  });

  // Dark-mode baseline: the same catalog with data-theme="dark" applied. Guards the dark token set
  // (Theme/theme.dark.css) from silent regressions, the way the light baseline guards the default.
  test('visual: settled /components catalog matches baseline (dark)', async ({ page }) => {
    await bootComponents(page);
    await page.evaluate(() => document.documentElement.setAttribute('data-theme', 'dark'));
    await settle(page);
    await expect(page).toHaveScreenshot('components-settled-dark.png', { fullPage: true });
  });
});
