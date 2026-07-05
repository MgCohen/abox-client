# Theming modes (dark mode & beyond) — build plan

**Status:** 📋 proposed · **Scope:** `src/ABox.Morph/Theme` + the two heads + `ABox.Client.Ui/Core` · **Owner:** —

This document is standalone. It describes how to add **dark mode** — and a small, general
**modes** system it generalises to — on top of the theming token contract that already landed
(see [`theming-gaps.md`](theming-gaps.md)). It assumes that contract: components read theme tokens
(`--bg`/`--surface`/`--text`/`--text-muted`/`--accent`/`--on-accent`/`--shadow-dark/light`/
`--cutout-bg`/`--cutout-shade`), so re-skinning is a matter of overriding tokens, not editing
components.

---

## 1. The model

A **mode** is a named set of token overrides applied by a scope selector on the root element:

```css
:root                  { /* light — the default token set (theme.css today) */ }
:root[data-theme="dark"] { /* dark — overrides the same tokens */ }
```

Set `data-theme` on `<html>` and the whole app re-skins, because every surface, text and bevel
already resolves from those tokens (`app.css` even drives `body { background: var(--bg); color:
var(--text) }`). Light stays the default (no attribute = light), so nothing regresses.

**Three user-facing states**, not two: `light`, `dark`, and `auto` (follow the OS via
`prefers-color-scheme`). `auto` is the default on first run.

This cleanly covers colour/brightness modes. It does **not** cover a different *surface paradigm*
— e.g. the glassmorphism spike (translucency + `backdrop-filter`) is a new Morph **style slice**,
not a token swap. See §9.

---

## 2. Why this is now cheap

- **The bundle auto-includes new theme files.** `ABox.Morph.csproj` globs `**/*.css` into
  `morph.bundle.css` (the `ConcatMorphCss` task), so a new `Theme/theme.dark.css` ships with zero
  csproj edits — same "add a thing = add one file" guarantee as styles/components.
- **The token contract is complete** for the shipping surfaces (verified in the thermo-nuclear
  reviews): the only literals left in components/styles are theme-neutral (press shadow, white
  bevel edges) — except one (see §3).

---

## 3. Prerequisite: the one token gap dark mode exposes

The cut-out's nested-surface reset hard-codes the **light** neumorphic pair
([`cutout.css`](../src/ABox.Morph/Material/Neu/Styles/Cutout/cutout.css):15-16):

```css
.aperture-floor .neu-raised > *, .aperture-floor .neu-inset > * {
    --shadow-dark: rgba(166,143,108,.72);   /* light surface pair, literal */
    --shadow-light: rgba(255,255,255,.95);
}
```

This re-asserts "a surface nested on the cut-out reverts to the *surface* shadow pair." In light
mode the literals happen to be right; **in dark mode they're wrong** — a nested surface should
revert to the *dark* surface pair. The prior review called de-duping this "optional"; dark mode
makes it **required**.

**Fix (do this first, it's behaviour-preserving in light mode):** introduce the canonical surface
pair as its own tokens, default `--shadow-*` to them, and have the reset reference them:

```css
:root {
    --surface-shadow-dark:  rgba(166,143,108,.72);
    --surface-shadow-light: rgba(255,255,255,.95);
    --shadow-dark:  var(--surface-shadow-dark);    /* the "current surface" pair (floors override it) */
    --shadow-light: var(--surface-shadow-light);
}
/* cutout reset now follows the mode: */
.aperture-floor .neu-raised > *, .aperture-floor .neu-inset > * {
    --shadow-dark:  var(--surface-shadow-dark);
    --shadow-light: var(--surface-shadow-light);
}
```

The cut-out floor still overrides `--shadow-*` (to its indigo pair) for surfaces resting on it; the
reset restores the *un-overridden* `--surface-shadow-*` alias, which each mode defines once. This
also retires the duplication the review flagged.

---

## 4. The dark token set (`Theme/theme.dark.css`)

A new file consumed automatically by the bundle:

```css
:root[data-theme="dark"] {
    --bg:           #1c1f24;
    --surface:      #23272e;
    --text:         #e7eaef;
    --text-muted:   #9aa1ac;
    --accent:       #8b93ff;   /* slightly lifted so it reads on dark */
    --on-accent:    #11131a;   /* dark text on the lighter accent — confirm with design */
    --surface-shadow-dark:  rgba(0,0,0,0.55);
    --surface-shadow-light: rgba(255,255,255,0.045);
    --cutout-bg:    linear-gradient(150deg, #3b3f8f 0%, #5b4bd6 100%);
    --cutout-shade: 0, 0, 6;
}
```

> **The hard part is neumorphism on dark, not the colours.** Soft-UI relies on a light highlight +
> dark shadow against a mid surface; on a dark surface the highlight must be a *faint* light
> (~4–7% white) and the shadow near-black, or the bevels go flat (the throwaway "Graphite" palette
> spike showed exactly this). Budget design iteration here; the values above are a starting point,
> not final. Tune against the demo (§7) and the `MorphStat`/`MorphDial`/`MorphCard` surfaces.

Open question for design: does dark mode keep the same accent, or lift/desaturate it? (Token makes
either trivial.)

---

## 5. The switch mechanism

Three pieces:

### 5a. Pre-paint init (no flash-of-wrong-theme)
Blazor WASM boots *after* the HTML loads, so the theme must be set before first paint or the app
flashes light then snaps to dark. Add a tiny inline script to **both** heads' `index.html`
(`src/ABox.Client.Web/wwwroot/index.html`, `src/ABox.Client.Maui/wwwroot/index.html`), in `<head>`
before the app scripts:

```html
<script>
  (function () {
    var saved = localStorage.getItem('abox-theme');           // 'light' | 'dark' | 'auto' | null
    var mode = saved || 'auto';
    var dark = mode === 'dark' ||
      (mode === 'auto' && matchMedia('(prefers-color-scheme: dark)').matches);
    if (dark) document.documentElement.setAttribute('data-theme', 'dark');
  })();
</script>
```

(Identical snippet both heads — consider a shared partial / a `wwwroot` include so it doesn't drift.)

### 5b. A `ThemeService` (Core)
`ABox.Client.Ui/Core/Theme/ThemeService.cs` — the canonical owner of the current mode, registered
in `AddAboxClientUi`. Responsibilities:
- holds `Mode` (`Light` / `Dark` / `Auto`), exposes `OnChange` (components subscribe like they do
  for `ApiQuery`);
- on set: persists to `localStorage` and applies the `data-theme` attribute via a one-line JS
  interop (`document.documentElement.setAttribute / removeAttribute`);
- for `Auto`: subscribes to `matchMedia('(prefers-color-scheme: dark)')` change so OS flips track
  live.

Keep the JS to a tiny `theme.js` (set attribute, read/write storage, register the media-query
listener) — mirrors how Morph ships `morph.js`.

### 5c. A toggle in the UI
The control already exists: `MorphToggle` (light/dark), or a 3-way segmented control for
light/dark/auto. Place it in the app shell (`Core/Layout`) — *not* in Morph (the switch is app
policy; the *tokens* are the design system's contribution). A `MorphToggle` bound to the service is
enough for v1.

---

## 6. Heads

- **Web** — the init script + the `_content/ABox.Client.Ui/css/app.css` and bundle already cascade
  from `:root`, so nothing else.
- **MAUI** — same WebView, same `index.html` snippet works. Optionally bridge the **OS** theme:
  MAUI exposes `Application.RequestedTheme`; for `Auto`, the WebView's `prefers-color-scheme`
  generally already reflects the OS, so the same `auto` path likely needs no native code — verify on
  Windows/Android and only add a native bridge if the WebView doesn't report it.

---

## 7. Testing

- **Per-mode visual baselines.** The Playwright probe (`tests/ABox.Morph.Browser/specs/
  morph-components.spec.mjs`) holds one settled-catalog screenshot. Add a dark variant: set
  `data-theme="dark"` before the `toHaveScreenshot`, save a second baseline
  (`components-settled-dark`). This guards the dark palette from silent regressions and is the
  forcing function for tuning §4.
- **Toggle round-trip** test: flip the service, assert `data-theme` + persisted value.
- Manually verify the cut-out (§3) in dark — nested surfaces should bevel with the dark pair, the
  floor still reads as a recessed coloured well.

---

## 8. Incremental steps (one commit each; verify by running)

1. **Surface-pair tokens (§3).** Add `--surface-shadow-*`, point `--shadow-*` and the cut-out reset
   at them. Behaviour-identical in light; demo baseline stays green. *(Pure prerequisite refactor.)*
2. **Dark token file (§4).** Add `Theme/theme.dark.css`. Temporarily hard-set `data-theme="dark"`
   on the demo to eyeball + tune neumorphism; capture the dark baseline (§7).
3. **Init script (§5a)** in both heads — no-FOUC, defaults to `auto`.
4. **`ThemeService` + `theme.js` (§5b)** wired in `AddAboxClientUi`; remove the temporary hard-set.
5. **Toggle UI (§5c)** in the shell, bound to the service.
6. **Tests (§7)** — dark baseline + toggle round-trip.

Steps 1 is the only base-library change and is independently safe; 2 is the design-iteration heavy
one; 3–5 are the mechanism; 6 locks it.

---

## 9. "Modes overall" — what generalises, what doesn't

- **Generalises (token-swap modes):** any `:root[data-theme="X"]` block — `dark`, or brand/colour
  variants (the discarded palette spikes — Soft, etc. — were each just a token set). The
  `ThemeService` can carry an open-ended mode name; the switch UI lists whatever themes exist.
- **Does NOT generalise (paradigm changes):** glassmorphism changes the *surface mechanism*
  (translucency + `backdrop-filter`), not token values. That is a new Morph **style slice**
  (`Material/Glass/*` — `Glass.cs` + `mat-glass.css` + the `floaty/tint/well.css` cells, with `Glass.*` tokens), orthogonal
  to modes. Don't try to express it as a `data-theme`.
- Keep the rule from the architecture overview: a mode is **data** (a token set), enforced by the
  bundle glob and the token contract — adding the Nth mode touches only its one file.

---

## 10. Non-goals / open questions

- **No per-component dark overrides.** If a component needs a `[data-theme="dark"]` special-case,
  that's a missing token — fix the token, not the component. (One sanctioned exception class:
  *images/illustrations* that need a dark asset.)
- **Accent in dark** — keep, lift, or desaturate? (design)
- **`on-accent` in dark** — the lighter dark-accent may want dark text; confirm contrast (WCAG AA).
- **MAUI native theme bridge** — needed, or does the WebView report `prefers-color-scheme`? (verify)
- **Persisted-choice vs auto** — confirm `auto` is the right default (vs defaulting `light`).
- **Reduced-motion / high-contrast** — out of scope here, but the same `data-*` mechanism extends to
  them later.

---

## Net

Dark mode is: **(1)** one prerequisite token refactor (the cut-out surface-pair, §3), **(2)** one new
CSS file of tuned dark values (§4), and **(3)** a small service + pre-paint script + toggle to set
`data-theme` (§5). The design system already does the rest. The same machinery yields arbitrary
colour modes; only a new *surface paradigm* (glass) falls outside it.
