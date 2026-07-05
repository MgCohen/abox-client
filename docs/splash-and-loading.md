# Splash & loading: the right way

How startup screens *should* be defined and controlled, by the book. The first part
is a reference for the **pattern**; the last section — [The A.Box splash (as
built)](#the-abox-splash-as-built) — documents the **actual implementation** in this
repo and how to use, tune, or remove it.

The key idea: **"splash" is not one thing.** A cold launch crosses three distinct
gaps, each owned by a different layer, each with different rules. Getting startup
right means picking the right tool per gap and making the seams between them
invisible.

```
 tap icon                WebView/runtime alive            shell mounted        data ready
    │                            │                              │                    │
    ▼                            ▼                              ▼                    ▼
    ├──── 1. native splash ──────┼──── 2. in-app boot splash ───┼─── 3. data load ──┤
    │        (OS, static)        │       (your animated UI)      │   (skeletons)     │
```

| # | Gap it covers | Owner | Animated? | You control timing? |
|---|---------------|-------|-----------|---------------------|
| 1 | process start → render layer alive | the OS | no | no |
| 2 | render layer alive → app shell mounted | your app | yes | yes |
| 3 | shell mounted → first data in | your app | yes | yes |

Rule of thumb: **gap 1 only exists to not be blank; gap 2 is your brand moment;
gap 3 is per-screen and should look like the screen, not like a splash.**

---

## 1. The first forced splash (native / OS)

The OS paints this the instant the user taps the icon — before any of your code,
runtime, or WebView exists. You cannot remove it and you cannot animate it; you
can only define what it looks like. On native mobile shells (e.g. .NET MAUI) it's
declared as **one image + one background color**:

```xml
<!-- MAUI: one SVG, one color. The toolchain generates the per-platform artifacts. -->
<MauiSplashScreen Include="Resources\Splash\splash.svg" Color="#RRGGBB" BaseSize="128,128" />
```

### What belongs in it

Industry guidance (Apple HIG launch screens, Android 12+ `SplashScreen` API) is
unanimous and counterintuitive: **the native splash should be as plain and as
close to your first real frame as possible.**

- ✅ A solid brand background color.
- ✅ At most a small, *static*, centered logo/wordmark — or nothing at all.
- ❌ No spinners, no progress bars, no version strings, no marketing, no
  "loading…" text. It is shown for an unpredictable, often sub-second window and
  must never look like a screen the user is meant to read or wait on.
- ❌ No animation. (Android 12+ can animate the launcher *icon*, but treat that
  as a platform affordance, not a place for your own motion.)

### What you actually control

- **Background color** — the single most important knob (see §2).
- **The centered image** — keep it tiny and static, or make it match the
  background color so the splash is effectively just a color field.
- That's it. **Timing is the OS's**: it dismisses the moment your first UI frame
  is ready to draw. Never try to "hold" it.

> Note on desktop/unpackaged shells: some targets (e.g. MAUI on Windows
> unpackaged) show a minimal native splash or none at all. Don't rely on it being
> prominent everywhere — design so the *next* layer can stand alone.

---

## 2. The smooth transition

This is the part teams skip, and it's what separates "feels native" from "feels
stitched together." There are two seams (1→2 and 2→3) and the same principle
governs both:

> **Make adjacent layers share a background color and visual anchor, so a handoff
> looks like a continuation, not a cut.**

### Seam 1 → 2 (native → your boot splash)

The native splash dismisses and your in-app splash appears. If their backgrounds
differ — the classic failure is a stock template color (e.g. framework purple)
giving way to your real palette — the user sees **two unrelated screens**.

The fix is mechanical: **set the native splash background to the exact same color
as your in-app boot screen's background.** Then at the handoff the color never
changes — only *content* appears (your logo/animation rising into the field that
was already there). The two splashes read as one continuous moment.

The cleanest version: make the native splash *just* that background color (a
blank or same-color image), and let the in-app layer own all branding and motion.
The native layer becomes a seamless lead-in rather than a competing screen.

### Seam 2 → 3 (boot splash → data loading)

Your boot splash should dismiss when the **shell is interactive**, then each
screen shows its *own* loading state. To avoid this reading as "two loading
screens back to back":

- Either let the boot splash **linger until the first screen has real content**
  (dismiss on content, not on shell mount), so there's no skeleton flash on fast
  loads;
- Or make the boot splash a **flash-guard only** (near-zero minimum) and let the
  per-screen skeletons be the primary load indicator.

Pick one. Don't ship a full-duration branded splash *and* an immediate skeleton —
on a fast (cached/localhost) boot the user sees a jarring double-load.

### Transition mechanics (both seams)

- **Cross-fade, don't cut.** Fade the leaving layer out (~300–500ms) over the
  arriving one.
- **Respect a minimum visible time** on the boot splash (~500–700ms) so a warm
  boot doesn't flash it for a single frame — but keep it short.
- **Honor `prefers-reduced-motion`**: drop the animation, keep the static
  settled state and a plain fade (or none).

---

## 3. Adding a custom load / splash (the in-app layer)

This is gap 2 (and, with skeletons, gap 3). It lives *inside* your render layer
(WebView / WASM / native view), so it can be fully animated and is entirely under
your control. For a web-tech shell (Blazor WebView or WASM, but the shape is the
same for any SPA), the durable pattern is:

### Prefer the framework's built-in placeholder

Most SPA frameworks already replace the contents of their mount node when the app
boots. Putting your loading markup *there* gives you a zero-JS boot splash that
the framework removes for free:

```html
<div id="app">
  <!-- Shown during runtime boot; auto-replaced the moment the app mounts. -->
  <div class="boot-splash">…your static splash markup…</div>
</div>
```

Use this whenever a clean swap (no fade, no minimum time) is acceptable. It's the
least code and nothing to keep in sync with the render pipeline.

### Step up to an overlay only for fade + minimum-time

If you want a cross-fade and a minimum-visible time, use a sibling overlay and
dismiss it yourself:

1. **Markup** — an overlay outside the mount node, plus a tiny placeholder inside
   it:
   ```html
   <div id="splash">…animated brand plate…</div>
   <div id="app"><div class="boot">…</div></div>
   ```
2. **Style** — pure CSS/HTML so it paints *before* the app/runtime is alive.
   Reuse your design tokens (colors, shadows) so it reads as part of the app, and
   gate everything behind `@media (prefers-reduced-motion: reduce)`.
3. **Dismiss** — watch the mount node and remove the overlay when real content
   appears (a `MutationObserver` on `#app` keeps it framework-agnostic — no
   interop, no coupling to the render pipeline):
   ```js
   const obs = new MutationObserver(() => {
     if (appHasRealContent()) { obs.disconnect(); fadeOutAndRemove(); }
   });
   obs.observe(document.getElementById('app'), { childList: true });
   ```
   Apply the minimum-visible-time and cross-fade here, then remove the node on
   `transitionend` (with a `setTimeout` fallback).

### Non-negotiables for the in-app layer

- **Don't block on data.** The boot splash covers *framework boot*, not your API.
  Network-bound waits belong in gap 3 (per-screen skeletons), not the splash.
- **Always have an escape hatch.** A full-screen overlay that only dismisses on
  success will trap the user forever if boot fails. Force-dismiss (or drop
  `pointer-events` / lower `z-index`) after a hard timeout, or dismiss when the
  framework's error UI appears, so a failed boot degrades to a visible error.
- **Define the splash once.** Share the CSS/JS (and ideally the markup) across
  every head/host instead of copy-pasting per platform.
- **Skeletons over spinners for gap 3.** Show layout-shaped placeholders that
  match the real content; reserve generic spinners for genuinely unknown shapes.

---

## Checklist

- [ ] Native splash = brand background + (optional) tiny static logo. No motion,
      no progress, no text.
- [ ] Native splash background **equals** in-app splash background (invisible 1→2
      seam).
- [ ] In-app boot splash covers framework boot only — never waits on data.
- [ ] Exactly one primary load between shell-mount and first content (no
      splash + skeleton double-load on fast boots).
- [ ] Cross-fade + short minimum-visible time on the boot splash.
- [ ] `prefers-reduced-motion` honored at every layer.
- [ ] Hard-timeout / error escape hatch so a failed boot can't trap the user.
- [ ] Splash assets defined once and shared, not duplicated per platform.

---

## The A.Box splash (as built)

The shipped in-app boot splash (gap 2) — a **Morph-aperture intro** that plays over the
framework boot window, then melts back to the empty screen and hands over to the app. It's pure
HTML + CSS + a tiny vanilla-JS controller, so it paints during the WASM / WebView boot window,
**before** Blazor and the Morph engine are alive. It reuses the Morph theme tokens and the
engine's own `raise-out` exit keyframe, so it reads as part of the app.

### Where it lives

| Part | File | Notes |
|---|---|---|
| Animation (keyframes + knobs) | `src/ABox.Client.Ui/wwwroot/css/splash.css` | served as `_content/ABox.Client.Ui/css/splash.css` |
| Controller (handoff + escape hatches) | `src/ABox.Client.Ui/wwwroot/js/splash.js` | `_content/ABox.Client.Ui/js/splash.js`, loaded `defer` |
| `#splash` markup + inline engrave `<filter>` | `src/ABox.Client.Maui/wwwroot/index.html` | boot HTML must paint before Blazor, so it can't be a shared Razor component. The **web head plays no splash** — the public welcome page (`src/ABox.Client.Welcome`, an adapted copy of this markup/CSS) owns the brand moment before sign-in; keep MAUI and welcome in sync |
| Native (OS) splash | `ABox.Client.Maui.csproj` `MauiSplashScreen` | painted the same `--bg` so the OS→WebView seam is invisible (§2) |
| Dev tuner | `spike/splash/splash-tuner.html` | dev-only; not shipped (see `spike/splash/README.md`) |

The CSS/JS are shared once via the RCL (consumed by MAUI); the welcome page carries its own
adapted copy (a static page can't consume RCL `_content`).

### The sequence

One continuous timeline (every duration/size is a CSS-variable "knob" on `#splash` in
`splash.css`):

```
0.25s empty   speck punch-in    glide + grow      wordmark         purple cutout dot      ~1s
(--lead-in)   (centre, high)  → into the board  → insets in     → spawn·bump·hold·       settled
   │              │               │                (engrave)       expand (overshoot)      hold
   ▼              ▼               ▼                ▼               ▼                        ▼
   └─ empty ──────┴─ INTRO (speck → board → A.Box wordmark → dot) ───────────────┴─ settled logo ─┐
                                                                                                   │
   ┌───────────────────────────────────────────────────────────────────────────────────────────-┘
   ▼
   EXIT (staged, follows the Morph exit grammar):
     1. cutout dot custom close  ┐ (run together)
        + wordmark fade+scale out┘
     2. board melts via the engine's raise-out (--neu-lift → 0 + fade) — flattens flush into the surface
   → ~0.9s empty --bg screen → node removed → app shows through (same --bg, invisible seam)
```

- **Entry** is bespoke (`splash-pop` / `splash-glide` / `splash-grow`, the engrave `<filter>`, and
  the dot's `splash-dot-open`).
- **Exit** deliberately mirrors the engine: the dot runs a custom close (the mirror of its open),
  the wordmark fades+scales out, and the board reuses the engine's **`raise-out`** keyframe verbatim
  (from `src/ABox.Morph/Material/Neu/Styles/Raised/raised.motion.css`). For that to flatten the board, `--board-shadow`
  is **`--neu-lift`-driven** exactly like `.neu-raised`, so `raise-out`'s `--neu-lift → 0` collapses its
  depth. `--melt-dur` is slower than the engine's 440ms default because this is a full-screen hero
  surface (the 440ms reads too quick at that scale).

### The handoff (`splash.js`)

A "brand moment" handoff: the splash exits only when **both** the intro has settled (`EXIT_AT`) and
the app shell has rendered real content into `#app` (a `MutationObserver` watches for Blazor
replacing the `.boot` placeholder). The whole animation always plays; on a slow boot the settled
logo simply holds until content is ready. **It never waits on data** — that's gap 3.

- The post-melt **empty-screen hold** is triggered by the board melt's `animationend` (not a fixed
  timer), so the blank beat can't start until the melt has *actually* finished. `MELT_END` is only a
  safety fallback if `animationend` never fires.
- **Escape hatches** (a full-screen overlay must never trap the user): the splash force-dismisses
  with a plain cross-fade (`.splash--done`) if Blazor's `#blazor-error-ui` becomes visible, or after
  a hard timeout (`HARD_TIMEOUT`).
- **Reduced motion**: `prefers-reduced-motion` skips the intro (CSS shows the settled board) and the
  controller uses the plain cross-fade instead of the staged melt.
- **Dark mode**: the board's bevels follow the theme tokens for free; the engrave `<filter>` bakes
  light-surface flood colours, so under `[data-theme="dark"]` the carved wordmark is swapped for
  plain `--text` letters.

### Tuning

Open `spike/splash/splash-tuner.html` directly in a browser — it links the shipped `splash.css`, so
its sliders tune the **real** source. No app or server needed. Timing that lives in JS (`EXIT_AT`,
`EMPTY_HOLD`, `HARD_TIMEOUT`) is edited in `splash.js`; keep the JS timing comments in sync with the
CSS knobs they reference.

### Removing it

Delete the two RCL assets (`css/splash.css`, `js/splash.js`), and from the MAUI `index.html`
remove the splash `<link>` + `<script>`, the `#splash` block, and the engrave `<filter>` (the web
head already has none). The app then boots straight to its `Loading…` state. (The `spike/splash/` folder is dev-only and can go
too.) The native MAUI splash is independent and can stay.
