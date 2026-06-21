import { test, expect } from '@playwright/test';

// Expected per-step offsets (ms) the storyboard resolves, mirroring
// src/ABox.Morph.Demo/Pages/Sequence.razor's Steps/ExitSteps and the default hold (500ms).
//   Steps:     bg(0) → header(500) → Wait(800) → cards(1800)   [ends: bg 500, header 1000, cards 2300, total 2300]
//   ExitSteps: cards(0) → header(500) → bg(1000)               [Direction.Both only]
const EXPECT = {
  Enter:   { enter: { Background: '0ms', Header: '500ms', One: '1800ms' }, exit: {} },
  Reverse: { enter: { Background: '0ms', Header: '500ms', One: '1800ms' },
             exit:  { Background: '1800ms', Header: '1300ms', One: '0ms' } },   // total 2300 - each end
  Exit:    { enter: {}, exit: { Background: '0ms', Header: '500ms', One: '1800ms' } },
  Both:    { enter: { Background: '0ms', Header: '500ms', One: '1800ms' },
             exit:  { Background: '1000ms', Header: '500ms', One: '0ms' } },
};

const settle = (page, timeout = 6000) =>
  page.waitForFunction(
    () => document.getAnimations().filter((a) => a.playState === 'running').length === 0,
    null, { timeout },
  );

// The inline --seq-enter / --seq-exit a labelled .morph-item carries (read by heading text).
const seqFor = (page, heading) =>
  page.evaluate((h) => {
    const head = [...document.querySelectorAll('.seq-stage .morph-item h2')]
      .find((e) => e.textContent.trim() === h);
    let el = head;
    while (el && !el.classList.contains('morph-item')) el = el.parentElement;
    const cs = getComputedStyle(el);
    return {
      enter: cs.getPropertyValue('--seq-enter').trim(),
      exit: cs.getPropertyValue('--seq-exit').trim(),
    };
  }, heading);

test.describe('Morph /sequence storyboard', () => {
  test('each direction resolves the declared per-step offsets; footer stays unscripted', async ({ page }) => {
    const consoleErrors = [];
    page.on('console', (m) => { if (m.type() === 'error') consoleErrors.push(m.text()); });
    page.on('pageerror', (e) => consoleErrors.push(String(e)));

    await page.goto('/sequence', { waitUntil: 'networkidle' });
    // Blazor boot: the storyboard's tagged items are present.
    await page.waitForFunction(
      () => document.querySelectorAll('.seq-stage .morph-item').length >= 5,
      null, { timeout: 30000 },
    );

    for (const [dir, want] of Object.entries(EXPECT)) {
      await test.step(`direction ${dir}`, async () => {
        await page.click(`.btn-row button:has-text("${dir}")`);
        // Wait for the re-render to flow the new timeline into the inline styles.
        await page.waitForFunction(
          ([d, bgEnter]) => {
            const head = [...document.querySelectorAll('.seq-stage .morph-item h2')]
              .find((e) => e.textContent.trim() === 'Background');
            let el = head;
            while (el && !el.classList.contains('morph-item')) el = el.parentElement;
            const cs = getComputedStyle(el);
            // For Enter/Reverse/Both bg.enter is "0ms"; for Exit it's empty and bg.exit is "0ms".
            return d === 'Exit'
              ? cs.getPropertyValue('--seq-exit').trim() === '0ms'
              : cs.getPropertyValue('--seq-enter').trim() === bgEnter;
          },
          [dir, want.enter.Background ?? ''],
          { timeout: 5000 },
        );

        for (const heading of ['Background', 'Header', 'One']) {
          const got = await seqFor(page, heading);
          expect(got.enter, `${dir} · ${heading} --seq-enter`).toBe(want.enter[heading] ?? '');
          expect(got.exit, `${dir} · ${heading} --seq-exit`).toBe(want.exit[heading] ?? '');
        }

        // The footer carries no Step → neither seq var is set, in every direction.
        const footer = await seqFor(page, 'Footer');
        expect(footer, `${dir} · footer is unscripted`).toEqual({ enter: '', exit: '' });
      });
    }

    await test.step('replaying the Enter storyboard settles clean, no console errors', async () => {
      await page.click('.btn-row button:has-text("Enter")');
      await page.click('.btn-row button:has-text("Replay")');
      await settle(page);
      expect(consoleErrors).toEqual([]);
    });
  });
});
