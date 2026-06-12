# Morph.Browser — browser end-to-end tests

The one test category that asserts **runtime animation behavior**: `document.getAnimations()`,
computed transforms, and settle/leak checks. These are browser-native and can only be observed
in a live browser, so they live here as **Playwright (Node)** tests rather than inside the
xUnit projects — a .NET Playwright port would buy toolchain unification but not capability.

They run on the **`@playwright/test`** runner (**Chromium only** — Firefox/WebKit are not
installed). Because they're Node, they are **not** part of `dotnet test` / CI — they run
manually against a live demo. (Wiring into CI is a separate, future decision; see `CLAUDE.md`.)

## Layout

```
playwright.config.mjs          runner config — Chromium project, :5210 baseURL, auto-boots the demo
specs/
  morph-layout.spec.mjs        the /layout probe + a settled-grid visual baseline
specs/morph-layout.spec.mjs-snapshots/   committed screenshot baselines (the "before")
```

- **`specs/morph-layout.spec.mjs`** drives the `/layout` page, samples `getAnimations()` +
  computed transforms across each transition, and asserts the FLIP/layout engine settles
  cleanly (no orphan leavers, stuck transforms, dupes, or console errors). Its `LAYOUTS[]` and
  the `Next()` index math **mirror `src/ABox.Morph.Demo/Pages/Layout.razor`** — keep them in sync
  when that page changes. The final `visual:` test stores a `toHaveScreenshot` baseline of the
  settled grid; it's the before/after diff surface.

## Run

```
cd tests/Morph.Browser
npm install                  # once per checkout (node_modules is gitignored)
npx playwright install chromium   # once — fetch the browser binary

npm test                     # runs the suite; auto-boots the demo if :5210 is down
```

Useful variants:

```
npm run test:ui        # Playwright UI mode — watch, time-travel, pick tests
npm run test:headed    # see the browser drive the demo
npm run test:update    # accept intended visual changes (rewrite screenshot baselines)
npm run report         # open the HTML report (traces/video on failure)
npm run codegen        # record selectors against the live /layout page
```

The runner's `webServer` auto-starts `dotnet run --project ../../src/ABox.Morph.Demo` when nothing is
serving `:5210`, and **reuses** a `dotnet watch` you already have running — so day-to-day you can
just `npm test`. First boot builds the Blazor app, so allow up to ~3 min on a cold run.
