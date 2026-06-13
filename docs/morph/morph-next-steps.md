# Morph next steps — interactive controls & boundary cleanup

**Status:** 📋 planned (not started) · **Scope:** `src/ABox.Morph` (+ demo) · **Owner:** —

This document is standalone. The presentational base-component set shipped in
PR #2 (`MorphPanel · Card · Header · Chip · Avatar · Stat · Button · Grid · Dial ·
Image · Circle` — all project-neutral, on the Morph surfaces, co-located
auto-bundled CSS, showcased on `/components`). Two pieces were intentionally left
out of that slice; this captures the plan for each so they can be picked up cold.

---

## 1. Interactive controls (Toggle / Slider / Dial-input)

### The open decision: where do controls live?

These are the first base components that carry **behaviour and state** (value,
drag, two-way binding), not just presentation — so the question parked during the
presentational slice is: do they belong in the library or the app?

- **A — in `ABox.Morph`** alongside the presentational set
  (`Components/Slider/…`), as `Morph*` components with `@bind-Value`. Keeps the
  library self-contained; consumers expect `MorphSlider` to sit next to
  `MorphButton`. Cost: introduces interaction / pointer JS-interop into a library
  that is, so far, CSS + layout only.
- **B — in the consuming app.** `ABox.Morph` ships only the surfaces/visuals; the
  app wires behaviour. Keeps the library presentation-only, but every consumer
  re-implements the same interaction.

**Recommendation: A**, gating any JS-interop behind the component. The visuals
come from the same design language and the library is meant to graduate to its own
package; splitting visuals from behaviour would fracture that. **This is the one
call to confirm before starting.**

### Components (in suggested build order, lowest risk first)

1. **`MorphToggle`** — neumorphic switch. `@bind-Value` (`bool`); track presses
   inset, knob slides as a raised circle. Buildable as **CSS + a native
   `<input type="checkbox">`** (native semantics/focus/keyboard free, unmatched
   attributes splat — same trick as `MorphButton`). No JS. *Validates the
   `@bind` pattern.*
2. **`MorphSlider`** — inset-groove track + raised thumb. `@bind-Value` (`double`,
   with `Min`/`Max`/`Step`). v1 = a **restyled native `<input type="range">`**
   (no JS; keyboard + a11y for free); only drop to a custom pointer-drag
   implementation if the restyle hits a ceiling. *Validates value/min/max/step.*
3. **`MorphDial` (interactive knob)** — drag-to-rotate sets the value. Needs real
   **pointer math (angle → value) = JS interop** → highest effort, do last.

### Naming collision to resolve (blocks #3)

The **read-only gauge** currently owns the name `MorphDial`. Before the
interactive dial lands, pick one:

- **(a, recommended)** rename the gauge → **`MorphGauge`** ("gauge" = read-only
  display, "dial" = input control), freeing `MorphDial` for the knob; or
- **(b)** name the input **`MorphKnob`** and leave `MorphDial` as the gauge.

Either is a small rename (one component + its `/components` usage) but should be
decided *before* writing the input so the public name doesn't churn.

### Verification bar (same as the rest of the set)

Build 0 warnings; Playwright drives bind/drag (value actually updates), confirms
keyboard a11y, and asserts no console errors; each control shown on `/components`
next to its presentational siblings.

---

## 2. Library-boundary cleanup (demo spacing keyed off an engine-internal class)

### The problem

Page vertical rhythm lives in the demo's `app.css`, keyed off **`.morph-stage`** —
a class **owned by the `ABox.Morph` engine** (emitted by `MorphRouteStage`). So
the demo reaches into a library-internal class name: if the engine renames it,
demo spacing silently breaks. Layout/spacing is the *app's* concern; the library
should stay spacing-agnostic.

### Current state (in `src/ABox.Morph.Demo/wwwroot/css/app.css`)

```css
.morph-stage { --flow-gap: 28px; --flow-label-gap: 14px; }
.morph-stage > * + *             { margin-top: var(--flow-gap); }
.morph-stage > .section-head + * { margin-top: var(--flow-label-gap); }
```

### The fix

Give `MorphRouteStage` a `Class` passthrough so the demo brands the stage element
with **its own** class and keys spacing off that:

1. `MorphRouteStage.razor` — add `[Parameter] public string? Class { get; set; }`
   and render `<div class="morph-stage @Class" …>`.
2. `MainLayout.razor` — `<MorphRouteStage Class="page" Body="@Body" />`.
3. `app.css` — rename the three rules `.morph-stage > …` → `.page > …`.

Result: the library stays purely about animation/staging (knows nothing about
spacing), the app owns layout on a class it controls, and the demo no longer
depends on an engine-internal name.

### Effort / risk / sequencing

Small — one parameter + a class rename. No behaviour change; verify the three
pages (`Components` / `Dashboard` / `Home`) keep identical rhythm (gaps measured at
`{14, 28}` today). Independent of the controls work and lower-risk — a good warm-up
before it.
