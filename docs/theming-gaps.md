# Theming & tokenization gaps

**Status:** implemented · **Scope:** `src/ABox.Morph/Theme` + the Morph components/styles · **Owner:** —

> **Resolved.** The token contract below is now in the base — see [Resolution](#resolution) at the
> end. This document is kept as the rationale. All changes were behavior-preserving (token defaults
> equal the previous literals; the demo `/components` visual baseline still passes).

This document records gaps found while exploring colour palettes in a throwaway spike (since
discarded). The goal of that exercise: confirm that re-skinning the whole app — background,
surface, text, accent — is a one-file edit. It *mostly* is. This doc captures the specific places
where it **isn't**, so we can close them and make a full reskin genuinely "edit `theme.css`."

Scope note: this is only about **hard-coded colours / missing tokens**. It is not about build,
run, or git friction.

---

## The system is already ~90% tokenized

There is a real token layer in [`Theme/theme.css`](../src/ABox.Morph/Theme/theme.css):

```
--bg --surface --text --text-muted --accent --green --orange --blue
--shadow-dark --shadow-light
--morph-shadow-raised / -raised-sm / -inset      (composed from --shadow-*)
--morph-disabled-opacity
```

Almost every component (`chip`, `stat`, `card`, `panel`, `dial`, `avatar`, `button`) already
reads these via `var()`. That is why each palette in the spike was **one line of variable
overrides** — the happy path works. A grep for hard-coded colours across all component/style CSS
returns hits in **only two files**: `button.css` and `cutout.css`.

---

## The one principle behind the gaps

Almost every gap below is the same missing idea, stated once:

> **Every _fill_ token ships with its paired _on-_ token (the colour that sits on top of it),
> and every _surface_ ships with its _shadow pair_ (the light/dark used to bevel it).**

The system already has two correct pairs — `--bg` ↔ `--text` (fill + the text on it) and
`--surface` ↔ `--shadow-dark/light` (surface + its bevel). The gaps are the places where a fill
or surface is **missing its partner**, **hard-codes the partner inline**, or has **only one set
where it needs one per mode**. Close them by completing the pairs, not by patching each component.

---

## Gaps, as instances of that principle

### A. Fill tokens with no `on-` partner
- **`--accent` has no `--on-accent`.** [`Components/Button/button.css`](../src/ABox.Morph/Components/Button/button.css)
  fills the primary button with `var(--accent)` but hard-codes the text colour:
  ```css
  .morph-button-primary { background: var(--accent); color: #fff; }
  ```
  A light/pale accent makes the label vanish (the "white as primary" scheme needed a manual
  override). The throwaway spikes are the evidence: every `color:#fff` placed on an accent fill
  (`.sp-vstep-dot.on`, `.sp-urgent`, `.sp-chip-accent`, …) is a future `--on-accent` site.
- **There is no secondary brand fill.** There is `--accent` plus the status-ish
  `--green/--orange/--blue`, but no `--accent-2`. Exploring "primary + secondary" schemes required
  inventing one.

**Fix (one rule, applied twice):** add `--on-accent`, and add `--accent-2` + `--on-accent-2`. Use
the `on-` token wherever the accent is a *fill*. (Keep `--accent` as a legitimate *text* colour for
`MorphChip`/`MorphStat`, which is a separate, valid use.)

### B. A surface with only one shadow pair (not mode-aware)
`--shadow-light` is white and `--shadow-dark` is a warm brown — correct on the light surface, wrong
on a dark one (a dark theme needs a faint light highlight + near-black dark). The neumorphic
shadows are *derived* from these two tokens (good), but there is only **one** pair, so dark mode
can't flip cleanly.

**Fix:** define a second, dark-tuned shadow pair (e.g. a `[data-theme="dark"]` token block) so the
same components read a mode-appropriate pair — the surface contract, per mode.

### C. The cut-out is a surface that hard-codes instead of declaring its contract
[`Material/Neu/Styles/Cutout/cutout.css`](../src/ABox.Morph/Material/Neu/Styles/Cutout/cutout.css) — the floor gradient and
every bevel layer are literal colours:

```css
.aperture-floor { background:
    radial-gradient(... rgba(20,10,45,.29) ...),
    linear-gradient(150deg, rgb(102,102,225), rgb(166,121,251)); }   /* purple, fixed */
.aperture-ring  { box-shadow: inset ... rgba(18,8,38,.89) ...; }       /* bevel, fixed */
```

The **shadow** half of the contract already landed: the floor re-maps `--shadow-dark/light` for the
surfaces nested on it (so they don't glow). What's missing is the **fill** half — the floor/bevel
*colours* are still literal, so the cut-out can't follow the theme.

**Fix:** treat the cut-out as a surface and give it the standard contract — `--cutout-bg` (floor)
plus a small bevel set (or derive the bevel from a single `--cutout-shade`). No bespoke handling;
it's just another surface declaring its pair.

---

## The one gap that isn't about pairs: a scope invariant

[`Components/Card/card.css`](../src/ABox.Morph/Components/Card/card.css) — the card title is
`color: inherit`, so it rides the document's cascaded `color` rather than `var(--text)`. Overriding
the `--text` **variable** on a scope did **not** re-colour titles until `color: var(--text)` was
also set on that scope.

**Fix (pick one invariant, enforce it — don't chase stragglers):** either every component reads
`var(--text)` explicitly, **or** every theme scope (`:root`, `[data-theme]`, `.aperture-floor`, …)
always sets `color` alongside `--text`. State it as policy so the class of bug can't recur.

---

## Net

Completing the pairs — `--on-accent`, `--accent-2` + `--on-accent-2`, a dark-mode shadow pair, and
the cut-out's `--cutout-bg`/bevel tokens — plus the single `color`↔`--text` scope invariant, makes
a full reskin a single edit to `theme.css`. It is one idea (every fill/surface ships its partner)
applied in a few places, not five independent fixes. When done, a whole-app re-theme needs no
per-component or per-screen CSS.

---

## Resolution

Landed in `theme.css` and the consuming slices/components:

- **`--on-accent`** added (default `#fff`); `button.css` primary now reads `var(--on-accent)`
  instead of hard-coding white. (`MorphChip`/`MorphStat` keep `--accent` as *text*, by design.)
- **`--accent-2` / `--on-accent-2`** — *not* shipped. The secondary-accent slot is a real future
  gap, but it has no consumer yet and its colour is a design call, so adding it now would be an
  unused, unconfirmed token. Deferred: introduce it (with a design-confirmed value) in the PR that
  lands the first secondary-accent consumer — same reasoning as dark mode.
- **Cut-out tokenized** — `--cutout-bg` (floor fill) and `--cutout-shade` (RGB triplet for the
  bevel insets) added to `theme.css`; `cutout.css` consumes them for the floor, the ring bevel, and
  the nested-surface shadow re-map. A theme recolours the cut-out by overriding `--cutout-bg` **and**
  `--cutout-shade` — they're a pair (the floor fill and its bevel shade); setting only `--cutout-bg`
  leaves a mismatched bevel.
- **Scope invariant** — `.morph-card-title` and `.morph-header-title` now read `color: var(--text)`
  explicitly, so a theme scope that overrides `--text` recolours titles without also having to set
  `color`.
- **Dark-mode shadow pair** — *not* shipped: dark mode is a feature (needs a full `[data-theme]`
  token set + a toggle + design), and the contract above already makes it a clean drop-in. Deferred
  intentionally rather than ship a dormant, untuned theme block.

Remaining literals in `cutout.css` are theme-neutral highlights/edges (white text on the dark
floor, the ring's white bevel edge) and the nested re-map's beige pair, which mirrors the root
`--shadow-*` defaults (CSS has no clean "revert to the root value" for a custom property).
