# CLAUDE.md

Guidance for working in this repo. See `README.md` for the project overview and
`Directory.Build.props` for build conventions (net10.0, nullable, warnings-as-errors,
single `/artifacts` output sink).

## Build & test

```
dotnet build ABox.Client.slnx
dotnet test  ABox.Client.slnx                     # ArchTests + ABox.Morph.Tests (xUnit)
dotnet watch --project src/ABox.Morph.Demo     # showcase on http://localhost:5210, hot reload
```

`src/Web` is parked and excluded from `ABox.Client.slnx` (see README) — don't try to build it.

## Verifying behavior in a real browser (Playwright)

Morph is an animation/FLIP engine, so the things that matter most — concurrent
transitions, FLIP scale, no stuck leavers/transforms — can only be checked by
running the demo and inspecting the live DOM. We use **Playwright (Node)** for this.

- The tests live at `tests/ABox.Morph.Browser/` on the **`@playwright/test`** runner
  (`^1.60.0`, **Chromium only** — Firefox/WebKit are not installed). `node_modules`
  is gitignored; `npm install` per checkout.
- The probe is `tests/ABox.Morph.Browser/specs/morph-layout.spec.mjs` — it drives the
  `/layout` page, samples `document.getAnimations()` + computed transforms across
  each transition, and asserts the engine settles cleanly (no orphan leavers, stuck
  FLIP transforms, dupes, or console errors). A final `visual:` test holds a
  `toHaveScreenshot` baseline of the settled grid (the before/after diff surface).

To run it:

```
cd tests/ABox.Morph.Browser
npm install && npx playwright install chromium     # once per checkout
npm test                                           # auto-boots the demo on :5210 if it's down
```

The runner's `webServer` starts `dotnet run --project src/ABox.Morph.Demo` itself when
nothing serves `:5210`, and reuses a `dotnet watch` you already have running. Other
scripts: `npm run test:ui` (UI mode), `npm run test:update` (accept intended visual
changes), `npm run report` (HTML report — traces/video captured on failure).

The probe assertions mirror `Layout.razor`'s `Layouts[]` / `Next()` — keep them in
sync when those change. It only runs when invoked manually; it is **not** wired into
`dotnet test` / CI.

Note: this is the Node binding, by design — the assertions are browser-native JS
(`getAnimations`, `getComputedStyle`), so a .NET Playwright port would buy toolchain
unification but not capability. Don't reach for the .NET integration without a
specific reason to.
