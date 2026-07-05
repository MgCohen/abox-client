import { defineConfig, devices } from '@playwright/test';
import { existsSync, readdirSync } from 'node:fs';

// The Morph showcase serves on :5210 (src/ABox.Morph.Demo/Properties/launchSettings.json).
const PORT = 5210;
const BASE = `http://localhost:${PORT}`;

// Cloud sessions (Claude Code on the web) ship a fixed Chromium under PLAYWRIGHT_BROWSERS_PATH whose
// build rarely matches the revision @playwright/test pins, so Playwright's own lookup fails ("Executable
// doesn't exist at .../chromium_headless_shell-<rev>/..."). Browser downloads are blocked there, so
// point the runner at the image's binary instead. The revision dir isn't stable across image bumps,
// so resolve it by glob rather than hardcoding. No-op locally (CLAUDE_CODE_REMOTE unset): local runs
// use the Chromium that `tools/setup-worktree.ps1` installed via `playwright install chromium`.
function cloudChromiumPath() {
  const root = process.env.PLAYWRIGHT_BROWSERS_PATH;
  if (process.env.CLAUDE_CODE_REMOTE !== 'true' || !root || !existsSync(root)) return undefined;
  const rev = readdirSync(root).filter(n => n.startsWith('chromium-')).sort().pop();
  if (!rev) return undefined;
  const exe = `${root}/${rev}/chrome-linux/chrome`;
  return existsSync(exe) ? exe : undefined;
}
const executablePath = cloudChromiumPath();

export default defineConfig({
  testDir: './specs',
  // These probes share a live demo and walk a stateful index — never parallelize them.
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  timeout: 60_000,
  expect: {
    timeout: 10_000,
    // Settled-state screenshots; the demo animates, so allow a small subpixel delta.
    toHaveScreenshot: { maxDiffPixelRatio: 0.02 },
  },
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: BASE,
    trace: 'on-first-retry',
    video: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    // Chromium only — Firefox/WebKit are deliberately not installed (see README). In cloud, launch
    // the image-provided Chromium (executablePath); locally this is undefined and Playwright picks
    // its own installed build.
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], ...(executablePath ? { launchOptions: { executablePath } } : {}) },
      testIgnore: /mobile-viewport/,
    },
    // Phone profile — the responsiveness guardrail (specs/mobile-viewport.spec.mjs) only. 390×844
    // is the iPhone-ish default; hasTouch makes `@media (pointer: coarse)` match, so the touch
    // floor (Theme/controls.css) is active exactly like on a real phone. deviceScaleFactor stays 1
    // so the committed baselines are viewport-sized, not retina-doubled.
    {
      name: 'mobile-chromium',
      use: {
        viewport: { width: 390, height: 844 },
        hasTouch: true,
        isMobile: true,
        deviceScaleFactor: 1,
        ...(executablePath ? { launchOptions: { executablePath } } : {}),
      },
      testMatch: /mobile-viewport/,
    },
  ],
  // Auto-boot the demo if it isn't already running; reuse a `dotnet watch` you started by hand.
  webServer: {
    command: 'dotnet run --project ../../src/ABox.Morph.Demo',
    url: `${BASE}/layout`,
    reuseExistingServer: true,
    timeout: 180_000,
    stdout: 'ignore',
    stderr: 'pipe',
  },
});
