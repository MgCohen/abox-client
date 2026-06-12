import { defineConfig, devices } from '@playwright/test';

// The Morph showcase serves on :5210 (src/ABox.Morph.Demo/Properties/launchSettings.json).
const PORT = 5210;
const BASE = `http://localhost:${PORT}`;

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
    // Chromium only — Firefox/WebKit are deliberately not installed (see README).
    { name: 'chromium', use: { ...devices['Desktop Chrome'] } },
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
