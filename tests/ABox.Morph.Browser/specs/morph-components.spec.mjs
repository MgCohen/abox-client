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

  // Grid step-down wiring gate. The CAPPED ladder only works if three files stay wired together:
  // MorphGrid.razor renders .morph-grid-host, containers.css declares its inline-size containment,
  // grid.css's @container steps query it. Break any link and the queries evaluate *unknown* — every
  // capped grid silently keeps its authored count at all widths, with no build error. This is the
  // one probe that fails when that happens. Edges (900/640/420) are the grid's content-driven
  // ladder (grid.css), asserted against the HOST's own width — hence the narrow-pane check, which
  // no viewport breakpoint could ever pass.
  test('capped grid steps columns by its own width, not the viewport', async ({ page }) => {
    await bootComponents(page);

    const cols = (locator) =>
      locator.evaluate((el) => getComputedStyle(el).gridTemplateColumns.split(' ').length);
    const demoGrid = page.locator('.morph-grid[style*="--morph-grid-cols:4"]');
    const paneGrid = page.locator('.narrow-pane-demo .morph-grid[style*="--morph-grid-cols:3"]');

    // Wide viewport (1280 default): host ≈ 1030px > 900 → the full authored count…
    expect(await cols(demoGrid)).toBe(4);
    // …while the SAME page's 300px pane is already on the ≤420 rung — the container-query proof.
    expect(await cols(paneGrid)).toBe(1);

    // Step the viewport so the host crosses each edge (host ≈ viewport − shell/panel chrome).
    await page.setViewportSize({ width: 950, height: 720 });   // host ≈ 840 → ≤900 rung
    expect(await cols(demoGrid)).toBe(3);
    await page.setViewportSize({ width: 700, height: 720 });   // host ≈ 595 → ≤640 rung
    expect(await cols(demoGrid)).toBe(2);
    await page.setViewportSize({ width: 460, height: 844 });   // host ≈ 370 → ≤420 rung
    expect(await cols(demoGrid)).toBe(1);

    // morph-grid-fixed opts out of the whole ladder (KpiStripWidget's contract): same tight slot,
    // authored count kept. Injected — the demo page has no fixed grid of its own.
    const fixedCols = await page.evaluate(() => {
      const pane = document.createElement('div');
      pane.className = 'morph-container';
      pane.style.width = '300px';
      pane.innerHTML =
        '<div class="morph-grid-host"><div class="morph-grid morph-grid-fixed" style="--morph-grid-cols:3"></div></div>';
      document.body.appendChild(pane);
      const n = getComputedStyle(pane.querySelector('.morph-grid')).gridTemplateColumns.split(' ').length;
      pane.remove();
      return n;
    });
    expect(fixedCols).toBe(3);
  });

  // The aperture geometry contract, cycled through EVERY style — the guard the cut-out floor
  // collapse taught us to want. The structure primitive promises "the frame is a pure bevel: the
  // floor fills it in both axes, the ring overlays it" (Surface/aperture.css) — but the consumer
  // Class lands on frame AND floor, so a consumer's layout CSS can silently break the promise,
  // and the visual baselines only ever render the DEFAULT style (Raised — flat, no floor). The
  // original bug chain: a row-flex consumer class leaked onto the frame → the floor became a
  // shrink-to-fit flex item → the containment roster's inline-size containment computed its
  // content width as zero → a padding-wide sliver. Column-flex consumers masked it by accident
  // of cross-axis stretch. This audit renders every style and asserts the invariant directly.
  test('aperture floors fill their frame in both axes under every style', async ({ page }) => {
    await bootComponents(page);

    const audit = () =>
      page.evaluate(() =>
        [...document.querySelectorAll('.aperture-floor')].map((f) => {
          const fr = f.getBoundingClientRect();
          const hr = f.parentElement.getBoundingClientRect();
          const spill = [...f.querySelectorAll('*')].some((el) => {
            const r = el.getBoundingClientRect();
            return r.width > 0 && (r.right > fr.right + 1 || r.bottom > fr.bottom + 1);
          });
          return {
            cls: [...f.classList].join('.'),
            fillsW: Math.abs(fr.width - hr.width) <= 1,
            fillsH: Math.abs(fr.height - hr.height) <= 1,
            spill,
          };
        }),
      );

    const MATERIALS = { Neumorphic: ['Raised', 'Inset', 'Cut-out'], Glass: ['Floaty', 'Tint', 'Well'] };
    let apertureStylesSeen = 0;
    for (const [material, styles] of Object.entries(MATERIALS)) {
      await page.locator('.seg-btn', { hasText: material }).first().click();
      for (const style of styles) {
        await page.locator('.seg-btn', { hasText: style }).first().click();
        await settle(page).catch(() => {});
        const floors = await audit();
        if (floors.length === 0) continue; // flat style — no aperture structure to audit
        apertureStylesSeen++;
        const broken = floors.filter((f) => !f.fillsW || !f.fillsH || f.spill);
        expect(broken, `${material}/${style}: every floor fills its frame, nothing spills`).toEqual([]);
      }
    }
    // The audit must actually have exercised the aperture styles (Cut-out + Well) — a selector
    // drift that skips them would otherwise go vacuously green.
    expect(apertureStylesSeen).toBeGreaterThanOrEqual(2);
  });

  // Dial shrink-safety gate. The dial caps at its slot intrinsically (min(size, 100%) +
  // aspect-ratio) — no container needed, so it must hold in a bare 100px box. The squareness
  // assertion is the load-bearing one: it fails if a block-axis percentage ever sneaks back into
  // the sizing (height would silently degrade to auto and collapse the gauge — the measured trap
  // that shaped this formulation).
  test('dial caps at a tight slot and stays square', async ({ page }) => {
    await bootComponents(page);

    const r = await page.evaluate(() => {
      const pane = document.createElement('div');
      pane.style.width = '100px';
      pane.innerHTML = document.querySelector('.morph-dial').outerHTML;
      document.body.appendChild(pane);
      const dial = pane.querySelector('.morph-dial').getBoundingClientRect();
      const well = pane.querySelector('.morph-dial-well').getBoundingClientRect();
      pane.remove();
      return { w: dial.width, h: dial.height, ww: well.width, wh: well.height };
    });
    expect(r.w).toBeLessThanOrEqual(100);
    expect(Math.abs(r.w - r.h)).toBeLessThan(1);   // dial square
    expect(Math.abs(r.ww - r.wh)).toBeLessThan(1); // well square (derives from the same var)
    expect(r.ww).toBeCloseTo(r.w - 48, 0);         // well tracks the effective size
  });
});
