import { test, expect } from '@playwright/test';

// MorphKnob is the one control with JS interop (pointer-angle math + key handling in morph.js),
// so a settled screenshot can't prove it works — this probe drives a real drag and real keystrokes
// and asserts the bound value + ARIA follow. Mirrors the live-DOM style of morph-layout.spec.mjs.

const boot = async (page) => {
  await page.goto('/components', { waitUntil: 'networkidle' });
  await page.waitForFunction(() => document.querySelectorAll('.morph-knob').length > 0, null, { timeout: 30000 });
};

test.describe('MorphKnob — interactive rotary control', () => {
  test('ARIA, keyboard stepping, and pointer drag all drive @bind', async ({ page }) => {
    const consoleErrors = [];
    page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('pageerror', (e) => consoleErrors.push(String(e)));

    await boot(page);
    const knob = page.locator('.morph-knob').first(); // the bound "Gain" knob (seeded at 40)

    await test.step('exposes a slider role, value range, and an accessible name', async () => {
      await expect(knob).toHaveAttribute('role', 'slider');
      await expect(knob).toHaveAttribute('aria-valuemin', '0');
      await expect(knob).toHaveAttribute('aria-valuemax', '100');
      await expect(knob).toHaveAttribute('aria-label', 'Gain');
      await expect(knob).toHaveAttribute('aria-valuenow', '40');
    });

    await test.step('keyboard stepping round-trips through @bind (arrows / Home / End / PageDown)', async () => {
      await knob.focus();
      await page.keyboard.press('ArrowRight');
      await expect(knob).toHaveAttribute('aria-valuenow', '41');
      await expect(page.getByText('gain: 41')).toBeVisible(); // bound C# field updated
      await page.keyboard.press('ArrowLeft');
      await expect(knob).toHaveAttribute('aria-valuenow', '40');
      await page.keyboard.press('Home');
      await expect(knob).toHaveAttribute('aria-valuenow', '0');
      await page.keyboard.press('End');
      await expect(knob).toHaveAttribute('aria-valuenow', '100');
      await page.keyboard.press('PageDown'); // -10
      await expect(knob).toHaveAttribute('aria-valuenow', '90');
    });

    await test.step('pointer drag rotates the knob and updates the bound value', async () => {
      const box = await knob.boundingBox();
      const cx = box.x + box.width / 2;
      const cy = box.y + box.height / 2;
      // Press at ~12 o'clock (fraction 0.5 → ~50), then drag to ~3 o'clock (fraction ~0.83 → ~83).
      await page.mouse.move(cx, cy - box.height * 0.42);
      await page.mouse.down();
      await expect.poll(async () => Number(await knob.getAttribute('aria-valuenow'))).toBeGreaterThan(40);
      await page.mouse.move(cx + box.width * 0.42, cy);
      await page.mouse.up();
      const now = Number(await knob.getAttribute('aria-valuenow'));
      expect(now, 'drag toward 3 o\'clock lands in the upper range').toBeGreaterThan(70);
      expect(now).toBeLessThanOrEqual(92);
      await expect(page.getByText(`gain: ${now}`)).toBeVisible();
    });

    await test.step('disabled knob is inert (not focusable, ignores pointer)', async () => {
      const disabled = page.locator('.morph-knob[aria-disabled="true"]');
      await expect(disabled).toHaveAttribute('tabindex', '-1');
      const before = await disabled.getAttribute('aria-valuenow');
      // Click near the top (would jump a live knob to ~50); a disabled knob must not budge.
      const box = await disabled.boundingBox();
      await page.mouse.click(box.x + box.width / 2, box.y + box.height * 0.12);
      expect(await disabled.getAttribute('aria-valuenow'), 'disabled knob ignores the click').toBe(before);
    });

    await test.step('no console / page errors throughout', async () => {
      expect(consoleErrors).toEqual([]);
    });
  });
});
