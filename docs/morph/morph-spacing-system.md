# Morph spacing system

Status: **A1 + A2 + B + C + D landed** — the whole system (component spacing AND page rhythm) flows from
one Tier-1 scale; the page rhythm lives on an app-owned `.page` class; composition primitives (MorphGrid
`Gap` prop + `.stack` utility) are in and adopted across the demo; MorphGrid is
**container-responsive** (steps its columns down by its own width, not the viewport); and in Phase D the
grid became a **single engine** — one `.morph-grid` contract with CAPPED + FILL modes that *every*
multi-column grid wears, FLIP tracks included (`grep grid-template-columns` on the demo returns nothing).
Details per phase below.

The plan for turning Morph's spacing from ~40 scattered literals into a composable, single-source-of-truth
system. Grew out of a full audit (library + demo + prior art) and two adversarial reviews; the reviewers'
guardrails are folded into the phasing below.

## Diagnosis

- **Two disjoint systems.** A tokenized *vertical rhythm* (`--flow-gap` / `--flow-label-gap` on
  `.morph-stage`, demo-only) governs gaps *between* top-level blocks. Everything *inside* a block is a
  sprawl of hard-coded `gap`/`padding` literals + per-component `var(…, <literal>)` fallbacks.
- **No single source of truth.** Library sizing tokens (`--morph-panel-pad`, …) were "virtual" — declared
  nowhere, existing only as `var()` fallbacks. Nothing to retune in one place.
- **Non-harmonic, clustered values.** 14/16/18 all did the "medium gap" job; 20/22/24 "large"; radii
  12/18/20/22/24 plus `999px`/`50%` sentinels duplicated across ~13 sites.
- **Composition friction.** Wrapper divs that escape the stage's reach hand-author their own gap CSS;
  `.row`/`.grid` hard-code gaps with no per-instance knob, so authors fall to inline `style=`.

## Principle: split *scale* from *application*

Resolves the library-vs-app tension (`morph-implementation-audit.md` §8 "add `--morph-space-*`" vs
`morph-next-steps.md` §6 "library stays spacing-agnostic"):

- The **scale** (spacing + radius step values) is reusable design *vocabulary* — inert values, not layout.
  It passes the library litmus ("could another app reuse it unchanged? yes"), so it lives in Tier-1
  (`theme.css`). The library *consumes* it only for a component's **intrinsic** padding/radius.
- The **application** — which gaps, page rhythm, spacing *between* blocks — stays the app's job, but now
  expressed in the shared vocabulary instead of magic numbers. The library never ships an inter-block
  margin rule.

## The scale (Tier-1, `theme.css :root`)

t-shirt names (matching the existing `--neu-shadow-*-sm` convention):

```
--morph-space-2xs 4   --morph-space-xs 8    --morph-space-sm 12   --morph-space-md 16
--morph-space-lg  20  --morph-space-xl 24   --morph-space-2xl 32

--morph-radius-sm 12  --morph-radius-md 18  --morph-radius-lg 24
--morph-radius-pill 999px   --morph-radius-round 50%
```

Font sizes and fixed element dimensions are deliberately **not** on the scale — they are not spacing.

## Phasing

### A1 — the vocabulary + library rebase ✅ (landed)
- Declared the scale in `theme.css`.
- Rebased the box components' token *defaults* onto scale steps, **property-aware** (padding/gap/radius
  only): Panel, Header, Stat, Grid, Button. A component still overrides per-instance via its
  `--morph-{name}-*` token; these are just the defaults.
- Adopted the `pill`/`round` radius sentinels across Chip, Avatar, Circle, Dial, Toggle, Slider
  (pure de-dup, zero reflow).
- **Deltas:** all ≤2px, on simple box components (header pad-x 22→24, grid-gap 18→20, stat-gap 6→8,
  button pad-y 9→8, header actions-gap 10→12). Verified in-browser: no regression.

### A1 exclusions (reviewer guardrails — deliberately left literal)
- **Font sizes / fixed dimensions** (`--morph-header-size`, stat/dial value sizes, avatar/circle/dial
  widths) — not spacing.
- **Aperture radius `22px`** — a *motion constant* baked into four `clip-path: inset(… round 22px)`
  keyframes and cross-coupled to the cutout ring `::before` (`22 + 2px inset = 24`). Belongs in its own
  `--morph-aperture-radius`, moved atomically across all 7 sites — a separate follow-up, not the generic
  radius scale.
- **Control centering arithmetic** — slider `margin-top:-6px = (8−20)/2`, toggle `3px` inset / knob
  travel, image `calc(radius − pad)`. These are equations, not spacing; left intact.

### A2 — demo rebase ✅ (mostly) / rhythm relocation (deferred)
- **Landed:** rebased ~30 of the demo's intra-block literals onto scale steps — layout helpers
  (`.row`/`.col`/`.spread`/`.grid`/`.btn-row`/`.dial-row`), the card family (card→inner→leaf now a clean
  `xl → lg → md` padding gradient), page chrome (shell/topbar/nav/page-head), section-heads, the cutout /
  glass-floor / style-materials / sequence wrappers, and the control panel. Collapsed the 14/16/18 cluster
  to `md`; grid gaps go one step up (`lg`) to keep the grid-vs-panel gradient. Property-aware — font
  sizes, fixed dims (`.circle` 54/72, thumbs), and radii left literal. Verified across Home / Dashboard /
  Sequence / Styles / mobile Components: no regression, zero console errors.
- **Rhythm relocation + flow collapse ✅ (landed):** `MorphRouteStage` gained a `Class` passthrough; the
  layouts stamp `class="page"` on the stage (alongside `morph-stage`, so the `[data-phase]` animation
  selectors still match). The flow rhythm moved from `.morph-stage > * + *` to `.page > * + *`, and the
  tokens now read the scale — `--flow-gap: var(--morph-space-2xl)` (28→32, a touch more air), 
  `--flow-label-gap: var(--morph-space-sm)` (14→12, tighter hug); mobile `lg`/`xs`. The library no longer
  owns any inter-block margin rule, and the inner `MorphStage` instances (single `.morph-screen` child)
  are unaffected. Verified: stage renders `morph-stage page`, block gap measures 32px, no regression.
- **Still literal (intentional):** demo radii, `.chip` padding, micro `2px` label gaps.

### B — composition primitives (the "compose screens" payoff)
- **Landed:** **MorphGrid** gained a `Gap` prop (`Gap="lg"` → `--morph-grid-gap: var(--morph-space-lg)`);
  and a demo **`.stack`** utility (flex column reading `--stack-gap`, with `.stack-sm/-lg/-xl` modifiers) —
  the vertical-rhythm primitive, opt-in on any wrapper, so intra-block stacking is a class + step, not a
  hand-tuned literal. Both are `gap`-based, so neither risks the FLIP-settle snap.
- **Adopted ✅:** every raw *fluid* card grid on the demo (Home, Explore, Dashboard, GlassPage) is
  now a `<MorphGrid>`; the glass grid uses `Gap="md"` in place of its bespoke `.glass-floor-body .grid`
  override. `.grid` / `.grid-3` are retired from `app.css`.
- **Fully unified in Phase D (below): every multi-column grid on the demo now flows through the one
  `.morph-grid` engine** — `grep grid-template-columns src/ABox.Morph.Demo` returns nothing. The
  earlier "these stay hand-authored" carve-outs (fixed storyboard, auto-fill swatches, FLIP tracks)
  were each absorbed by a *seam* on the engine rather than a bespoke rule; see Phase D.
- **Rejected:** `MorphStack`/`MorphRow` as wrapper *components* — they reinvent CSS `gap`, and an owl-margin
  (`> * + *`) on a MorphLayout track regresses FLIP settle (un-animated snap when a leaver's node is
  removed). Composition stays utility-class / `Gap`-prop shaped.
- **Guardrails:** never put an owl-margin rule on a `morph-item`/MorphLayout track (grids stay `gap`-based);
  sweep every descendant selector keyed on a class before renaming it.

### C — responsive: container queries ✅ (landed)
- **MorphGrid moved to container queries.** The audit called the old viewport-media collapse "wrong for
  a reusable primitive" — a 3-col grid in a narrow sidebar wouldn't collapse until the whole *window*
  narrowed, so it crammed N tracks into a narrow box. Fixed: MorphGrid now renders an inert
  `.morph-grid-host` wrapper (`container-type: inline-size`), and the grid steps its columns by the
  host's inline size via `@container` — so it collapses with *its own box*, wherever it's placed.
- **Content-driven breakpoints, not viewport-mimics.** The ladder keys on the width below which N tracks
  stop holding a ~200px cell: `≤900 → cap 3`, `≤640 → cap 2`, `≤420 → 1`, via `min(N, cap)` so a grid
  never *gains* columns. First calibration mirrored the old 960/600 viewport widths and wrongly stacked
  the 520px-wide glass panel (2 cols → 1); the content-driven ladder holds it at 2, the correct call.
- **Verified** across Home/Dashboard/Explore (2-col: 2 desktop/tablet, 1 phone), Components (3/4 desktop,
  cap 3 tablet, 1 phone), the nested Glass grid (2 at its capped 520px width), and mobile (all → 1, no
  overflow). Motion probe after four route hops: 0 stuck transforms, 0 orphan leavers — the host's
  size-containment is inert to the FLIP engine (it reads `.morph-layout` tracks, not grid hosts).
- **Deferred (not needed yet):** `@layer` for app-over-library override determinism — no ordering
  conflict has surfaced; revisit only if one does.

### D — unify: one grid engine, seams instead of bespoke grids ✅ (landed)
> **Using the grid engine?** This section is the *why*. The cold-readable
> **how-to** — modes, parameters, recipes, how to extend it — is
> `docs/morph/morph-grid-usage.md`.

The Phase-C carve-outs (a fixed storyboard, an auto-fill swatch row, two FLIP tracks) each proved to
be a *different responsive intent*, not a reason to hand-roll a grid. So the engine grew seams to
cover them, and **every multi-column grid in the demo now wears `.morph-grid`** — a single CSS
contract driven by `--morph-grid-cols` / `--morph-grid-min` / `--morph-grid-gap`.

- **Two collapse modes over one contract.**
  - **CAPPED** (default): *exactly up to `Columns`* equal tracks, stepped down by the grid's own
    inline size via `@container` (the Phase-C ladder). For layouts where N is semantic — a 2-pane
    glass compare must be 2, never "as many as fit". Needs the `.morph-grid-host` container.
  - **FILL** (`Fill` + `Min`): `repeat(auto-fit, minmax(min(var(--morph-grid-min), 100%), 1fr))` —
    as many `Min`-wide cells as fit, reflowing continuously. Pure intrinsic sizing: **no `@container`,
    no wrapper dependency, so it is safe on *any* element including a FLIP track**. This is what the
    auto-fill `.sm-row` and the storyboard `.seq-cards` became.
- **The storyboard seam.** `.seq-cards` → `<MorphGrid Fill Min="170">`: 170px floor holds **3** cells
  in the 640px `.seq-stage` (the clean "card group" row) and collapses to **1** on a phone — what the
  fixed `repeat(3,1fr)` did on desktop, now responsive, without the capped ladder's 640→2 rupture.
- **FLIP tracks joined (capped mode) — the container host is FLIP-safe.** Experiment: a live
  `.morph-layout` track was wrapped in a runtime `container-type: inline-size` div and reflowed; FLIP
  behaviour was **byte-identical to the un-wrapped control** (4 survivors mid-transform → settle 0/0,
  grid geometry intact, no console errors). Leavers still pin to the `position: relative`
  `.morph-layout`; the container above it only scopes the size query, it doesn't sit between the
  engine and its track. So `.layout-grid` (3) / `.hero-grid` (4) now render as
  `<div class="morph-grid-host" style="--morph-grid-cols:N"><MorphLayout Class="morph-grid …">` —
  exact desktop counts preserved, responsive collapse gained. **This fixed a live bug:** `/layout`
  overflowed on mobile (528px in a 390px viewport — 3/4 tracks crammed and blew out); it now
  collapses to 1 and fits (375/390).
- **The residual classes** (`.layout-grid` / `.hero-grid`) keep *only* their non-grid item tweaks
  (`align-items`, card `margin:0`, the `.big`/`.hero` size bumps) — the grid *definition* is entirely
  the engine's. The seams: `Columns` (capped max), `Fill` + `Min` (fill floor), `Gap`.
- **Not a grid, left alone (correctly):** the `@media (max-width: 600px)` page-chrome/flow-rhythm
  retune (shell frame + flow tokens — keyed to the device, not a component box); and single-cell
  `place-content: center` uses in Circle/Dial (centering, not a column grid).
- **Verified** in-browser: storyboard 3-at-640 / 1-mobile, glass exact-2, swatches fill, Home/
  Components capped counts unchanged, `/layout` 3·4 desktop → cap 3 tablet → 1 mobile with overflow
  gone, and FLIP reflows (Shuffle / Next) on the engine-track settle 0/0. Tests 5 + 47 + 38 green.

## Safety

All CSS — no engine, motion, or C# logic. The FLIP engine reads only choreography vars + `.morph-item`
geometry, never a spacing value, so a spacing change cannot break a transition (the same property that held
for the glass work). The one motion-adjacent value (aperture radius) is explicitly fenced off from A1.
