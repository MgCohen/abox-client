# spike/splash — splash dev tooling

The animated A.Box splash intro now **ships from the app** — it is no longer parked here. The
animation lives in the RCL and is wired into both heads:

- `src/ABox.Client.Ui/wwwroot/css/splash.css` — the intro animation (served as
  `_content/ABox.Client.Ui/css/splash.css`).
- `src/ABox.Client.Ui/wwwroot/js/splash.js` — the boot-splash controller: holds the intro until the
  shell has real content AND the intro has settled (the "brand moment" handoff), then runs the
  staged exit and a post-melt empty-screen hold, with reduced-motion, error-UI, and hard-timeout
  escape hatches.
- The `#splash` markup + inline engrave `<filter>` live in each head's `index.html`
  (`src/ABox.Client.Web` and `src/ABox.Client.Maui`) — boot HTML must paint before Blazor, so it
  can't be a shared component; keep the two copies in sync.

See **`docs/splash-and-loading.md` → "The A.Box splash (as built)"** for the full sequence, the
handoff/exit logic, tuning, and removal — plus the startup-gap model and seam rules.

## What's left here (dev-only, not shipped)

- `splash-tuner.html` — standalone knob panel for tuning the animation. Its `<link>` points at the
  shipped `src/ABox.Client.Ui/wwwroot/css/splash.css`, so it previews the **real** source. Open it
  directly in a browser to preview/iterate — no app or server needed. Note: it covers the **intro**
  knobs only (the exit choreography — `--close-dur` / `--text-out-*` / `--melt-*` — and `--lead-in`,
  plus the JS timing, are tuned directly in `splash.css` / `splash.js`). `splash.css` is the source
  of truth; the tuner's baked slider defaults are a convenience snapshot and may lag it.
- `probes/` — throwaway Playwright probe/render scripts from the original tuning pass. They import
  `playwright` from `tests/ABox.Morph.Browser/node_modules` and drove a now-removed in-app
  `#splash-restart` button, so they're stale reference, not a live harness.

To remove the splash feature entirely: delete the two RCL assets, the `#splash` block + engrave
`<filter>` + the splash `<link>`/`<script>` from both `index.html` files, and this folder.

## Not part of this spike

The MAUI **native** splash (`MauiSplashScreen` in `ABox.Client.Maui.csproj`, the Windows
`uap:SplashScreen`, the Android `Maui.SplashTheme`) is the OS-level boot splash. It's painted the
same `--bg` color as the in-app splash so the seam is invisible (`docs/splash-and-loading.md` §2).
