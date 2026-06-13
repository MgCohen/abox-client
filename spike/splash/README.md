# spike/splash — parked prototype

The animated A.Box splash intro, pulled out of the apps. **This is a throwaway spike — to
remove the feature entirely, delete this whole folder.** Nothing in `src/` references it
anymore; the apps boot straight to their `Loading…` state.

## What's here

- `splash.css`, `splash.js` — the intro animation (was served from the `ABox.Client.Ui` RCL
  as `_content/ABox.Client.Ui/css/splash.css` + `js/splash.js`).
- `splash-tuner.html` — standalone knob panel for tuning the animation. Its stylesheet ref
  was repointed to the co-located `./splash.css`.
- `probes/` — throwaway Playwright scripts (probe-*, render-*) that drove the **live** app at
  `http://localhost:5210` to inspect/capture the splash. They are now dead: they import
  `playwright` from `tests/ABox.Morph.Browser/node_modules` (gone after the move) and there's
  no splash in the app to observe.

## To restore (re-wire into the apps)

1. Move `splash.css` → `src/ABox.Client.Ui/wwwroot/css/`, `splash.js` → `src/ABox.Client.Ui/wwwroot/js/`.
2. In `src/ABox.Client.Web/wwwroot/index.html` and `src/ABox.Client.Maui/wwwroot/index.html`,
   re-add the `splash.css` link, the `splash.js` `<script defer>`, and the `#splash` DOM block
   + `#splash-restart` button (see git history of commit `47d0cce` for the exact markup).

## Not part of this spike

The MAUI **native** splash (`MauiSplashScreen` in `ABox.Client.Maui.csproj`, the Windows
`uap:SplashScreen`, the Android `Maui.SplashTheme`) is stock OS-level boot splash, left in place.
