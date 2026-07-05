# Morph spacing system

Status: **Phase A1 landed** (the Tier-1 geometry scale + library rebase). A2/B/C planned below.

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

### A2 — demo rebase + rhythm relocation (opt-in reflow)
- Move the flow rhythm off the library-owned `.morph-stage` onto an app-owned `.page` class
  (`MorphRouteStage` gains a `Class` passthrough) — the relocation `morph-next-steps.md` §6 already plans.
- Rebase the demo's ~40 intra-block literals + the `--flow-*` tokens onto the scale.
- Collapse the 14/16/18 cluster. This *does* re-rhythm visible gaps (e.g. `--flow-gap` 28→32); gate it on
  the Playwright visual baseline + explicit sign-off, not "negligible".

### B — composition primitives (the "compose screens" payoff)
- A **cascading gap token** (a `MorphStyleScope`-style component that renders no DOM and cascades a gap
  step to a subtree) — *not* wrapper components. `MorphStack`/`MorphRow` as gap-shim components were
  rejected: they reinvent CSS `gap`, and an owl-margin (`> * + *`) used on a MorphLayout track regresses
  FLIP settle (an un-animated snap when a leaver's node is removed).
- Give **MorphGrid** a `Gap` prop; adopt it on the four pages still using raw `.grid`.
- Migrate the demo's bespoke wrappers (`.cutout-*`, `.glass-floor-body`, `.seq-stage`) to the token.
- **Guardrails:** never put a cascading-gap/owl rule on a `morph-item`/MorphLayout track (grids stay
  `gap`-based); sweep every descendant selector keyed on a migrated class before renaming.

### C — responsive (the real fix, not polish)
- Move the layout primitives to **container queries** — the audit calls MorphGrid's current viewport
  collapse "wrong for a reusable primitive" (a 3-col grid in a narrow sidebar won't collapse until the
  *window* is narrow). This is the responsive answer, phased in.
- Canonicalize the 600/960 breakpoint pair meanwhile; consider `@layer` for app-over-library override
  determinism.

## Safety

All CSS — no engine, motion, or C# logic. The FLIP engine reads only choreography vars + `.morph-item`
geometry, never a spacing value, so a spacing change cannot break a transition (the same property that held
for the glass work). The one motion-adjacent value (aperture radius) is explicitly fenced off from A1.
