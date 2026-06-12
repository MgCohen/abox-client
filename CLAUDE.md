# CLAUDE.md

Guidance for working in this repo. See `README.md` for the project overview and
`Directory.Build.props` for build conventions (net10.0, nullable, warnings-as-errors,
single `/artifacts` output sink).

## Build & test

```
dotnet build Web.slnx
dotnet test  Web.slnx                     # ArchTests + Morph.Tests (xUnit)
dotnet watch --project src/Morph.Demo     # showcase on http://localhost:5210, hot reload
```

`src/Web` is parked and excluded from `Web.slnx` (see README) — don't try to build it.

## Verifying behavior in a real browser (Playwright)

Morph is an animation/FLIP engine, so the things that matter most — concurrent
transitions, FLIP scale, no stuck leavers/transforms — can only be checked by
running the demo and inspecting the live DOM. We use **Playwright (Node)** for this.

- The tests live at `tests/Morph.Browser/` (Playwright `^1.60.0`, **Chromium only** —
  Firefox/WebKit are not installed). `node_modules` is gitignored; `npm install` per checkout.
- The probe is `tests/Morph.Browser/probe-morph-layout.mjs` — it drives the `/layout`
  page, samples `document.getAnimations()` + computed transforms across each
  transition, and asserts the engine settles cleanly (no orphan leavers, stuck
  FLIP transforms, dupes, or console errors).

To run it:

```
dotnet watch --project src/Morph.Demo                  # terminal 1 — serve demo on :5210
cd tests/Morph.Browser && npm install                  # once
node tests/Morph.Browser/probe-morph-layout.mjs        # terminal 2 — exits 0 if all checks pass
```

The probe assertions mirror `Layout.razor`'s `Layouts[]` / `Next()` — keep them in
sync when those change. It's a raw library script (no test runner), so it only runs
when invoked manually; it is **not** wired into `dotnet test` / CI.

Note: this is the Node binding, by design — the assertions are browser-native JS
(`getAnimations`, `getComputedStyle`), so a .NET Playwright port would buy toolchain
unification but not capability. Don't reach for the .NET integration without a
specific reason to.
