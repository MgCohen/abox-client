# Responsiveness — deferred follow-up (doc-render + Morph)

**Status: superseded.** The strategy this brief asked for now exists —
[`mobile-responsiveness-strategy.md`](mobile-responsiveness-strategy.md) is the plan of record
(container queries as the Morph convention, a layout token scale, a viewport-service escape hatch,
and a phone-viewport Playwright guardrail). This file is kept for the original symptom notes below.

## The insight

The doc-render spike (and the styling around it) has **no shared responsiveness strategy** — just
ad-hoc `@media (max-width: 640px)` patches applied where something visibly broke on a phone. Each
new piece of UI re-discovers the same problem and gets its own one-off patch. That doesn't scale and
it's why a quick phone test keeps turning up layout breakage.

The same gap likely exists in the real client (`ABox.Client.Ui`) and in **Morph** itself — Morph
ships components (buttons, headers, panels, surfaces) with no responsive primitives, so every
consumer hand-rolls breakpoints. So this is probably a **Morph-level** question, not a spike-local one.

## Where it currently bites (symptoms seen)

- **The "Block style" picker** (`Renderer.razor` → `.renderer-themes`) — a flat `flex-wrap` row of
  pills. On a phone it wraps into an awkward multi-row soup that's hard to scan and tap. Interim
  band-aid in place (`app.css`, `@media (max-width: 640px)`: label on its own line + smaller/denser
  pills) — **a patch, not a solution.**
- **The header actions** (`.renderer-bar` / `.renderer-picker` — the sample-doc buttons) overflow /
  crowd the title on narrow widths.
- **Margin theme** (`.theme-margin`) — its two-column gutter layout already needs a `max-width: 640px`
  collapse to single-column; representative of per-style responsive needs.
- General: fixed `max-width`/`padding` clamps on `.renderer-paper` / `.renderer-well` were tuned by
  eye, not from a system.

## What to decide first (the actual fork)

1. **Where does this live?** A Morph-level responsive primitive (so every head/consumer inherits it)
   vs. spike-local fixes only. Recommend Morph-level if the graduated client will reuse these
   components.
2. **Breakpoints vs. container queries.** Container queries fit a component library better (a
   component adapts to *its* slot, not the viewport) but cost some browser-support / testing setup.
   Pick one and make it the convention.
3. **The picker pattern specifically.** A wrapping pill row is the wrong control on mobile. Options:
   a horizontally-scrolling segmented control, a dropdown/`<select>`, or a "more" overflow. Decide
   the canonical Morph pattern for "pick-one-of-many" so it's not re-invented per screen.
4. **A shared layout scale.** Spacing/`max-width`/clamp tokens in the Morph theme so paddings aren't
   hand-tuned per surface.

## Pointers

- Spike picker + interim patch: `spike/doc-render/wwwroot/css/app.css` (search `Block-style picker`
  and the `@media (max-width: 640px)` near the cut-out themes).
- Morph components with no responsive story: `src/ABox.Morph/Components/*` (Button, Header, Panel),
  `src/ABox.Morph/Surface/*`.
- Verifying on a phone-sized viewport: the Playwright probes under `tests/ABox.Morph.Browser/`
  (drive a narrow viewport and assert no overflow / tap-target sizes).
