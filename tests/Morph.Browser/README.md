# Morph.Browser — browser end-to-end tests

The one test category that asserts **runtime animation behavior**: `document.getAnimations()`,
computed transforms, and settle/leak checks. These are browser-native and can only be observed
in a live browser, so they live here as **Playwright (Node)** scripts rather than inside the
xUnit projects — a .NET Playwright port would buy toolchain unification but not capability.

Because they're Node, they are **not** part of `dotnet test` / CI — they run manually via `node`
against a live demo. (Wiring into CI is a separate, future decision; see `CLAUDE.md`.)

## Probes

- **`probe-morph-layout.mjs`** — drives the `/layout` page, samples `getAnimations()` + computed
  transforms across each transition, and asserts the FLIP/layout engine settles cleanly (no orphan
  leavers, stuck transforms, dupes, or console errors). Its `LAYOUTS[]` and the `Next()` index math
  **mirror `src/Morph.Demo/Pages/Layout.razor`** — keep them in sync when that page changes.

## Run

```
dotnet watch --project src/Morph.Demo     # terminal 1 — serve demo on :5210
cd tests/Morph.Browser && npm install      # once — Chromium is the only verified browser
node probe-morph-layout.mjs                # terminal 2 — exits 0 if all checks pass
```

`npm install` / `node_modules` are gitignored; install is per-checkout.
