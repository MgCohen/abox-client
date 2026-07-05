# Mobile responsiveness — strategy

**Status: implemented** (system + guardrail + first sweep; see the execution plan's
implementation notes for what shipped and where it deviated — including the post-merge
reconciliation with PR #60, which absorbed the `--space-1…6` scale shown below into the library's
`--morph-space-*` geometry ladder: same values, one vocabulary). Supersedes the deferred brief in
[`doc-render-responsiveness.md`](doc-render-responsiveness.md), which spotted the gap while spiking
doc-render block styles. This is the plan of record for how the client and Morph stay responsive.
The file-by-file execution plan is
[`mobile-responsiveness-plan.md`](mobile-responsiveness-plan.md).

## Where we are

An audit of the tree today:

- **Morph has no responsive primitives.** The only responsive rule in the whole library is
  `MorphGrid`'s two viewport breakpoints (`grid.css`: 960px caps at 2 columns, 600px collapses
  to 1). Every other `@media` in `src/` is `prefers-reduced-motion`. Button, Header, Panel,
  Chip, Stat, Dial — none have a story for narrow slots.
- **The client shell is desktop-fixed.** `.shell` is `max-width: 1080px` with `24px` padding and
  `32px` margins; the topbar is a single `space-between` row (brand · nav · theme toggle) that has
  nowhere to go on a phone. No narrow-viewport rules exist in `ABox.Client.Ui` at all.
- **Spacing is hand-tuned everywhere.** The Morph theme tokenises colour, shadows, and materials
  beautifully — but there is no spacing/layout scale. Every `padding: 18px 24px` was set by eye,
  which is why narrow layouts break one screen at a time.
- **Fixes so far are ad-hoc patches.** The doc-render spike accumulated one-off
  `@media (max-width: 640px)` band-aids where something visibly broke; nothing stops the next
  screen from re-discovering the same problem.

## The three questions, answered

### 1. Mobile-first? — Yes as a convention, no as a rewrite

Mobile-first (author base styles for the narrow case, layer wider layouts on with `min-width` /
`min-width`-style container queries) is the right **authoring convention for new CSS**, because it
fails safe: forgetting the wide-screen rule leaves a usable narrow layout, whereas desktop-first
forgetting the narrow rule leaves a broken phone. But retrofitting the existing CSS wholesale is
churn with no user-visible payoff. So:

- **New styles**: mobile-first, using the tokens and primitives below.
- **Existing styles**: leave the (working) desktop CSS alone; fix screens as they're touched, plus
  one deliberate pass on the shared shell (Phase 1) since every screen inherits it.

### 2. Separate mobile components? — No

Correct instinct. We ship **one shared UI (`ABox.Client.Ui`) into three heads**, and "mobile" is
not a head: the web head gets narrow when a phone browser *or a snapped desktop window* opens it,
and the MAUI head is the same RCL on Windows *and* Android. Viewport is a runtime condition, not a
build target — forking components per device would double the surface, drift immediately, and
still not handle a resized desktop window. Components must **adapt**, not fork.

The narrow exception (see §4): when a pattern is *interactionally* wrong on touch/narrow (a
wrapping pill row vs. a scrolling segmented control), the adaptation can swap markup — but that
swap lives *inside* the one Morph component, chosen at render time, never as a parallel
`FooMobile.razor` maintained by hand.

### 3. A detection utility? — CSS-first; one small escape hatch

Most breakage is layout, and layout should adapt in CSS without any C# knowing about it. A
Blazor-side "IsMobile" flag as the default tool would be the wrong lesson — it re-renders on
resize, splits layout logic across two languages, and reintroduces the fork problem per-`if`. The
system is three layers, cheapest first:

1. **Tokens** (fix values) → 2. **Container queries** (fix layout) → 3. **Viewport service**
(fix structure — rare).

## The system

### Layer 1 — a layout scale in the Morph theme

Add spacing/layout tokens to `Theme/theme.css` alongside the colour/material tokens, so paddings
stop being per-surface guesses and the shell breathes with the viewport by itself:

```css
:root {
    /* spacing scale — the only gaps/paddings components may use */
    --space-1: 4px;  --space-2: 8px;  --space-3: 12px;
    --space-4: 16px; --space-5: 24px; --space-6: 32px;

    /* fluid page frame — clamp() means no breakpoint needed for the common case */
    --page-pad:      clamp(12px, 3vw, 24px);
    --page-max:      1080px;
    --page-gutter-y: clamp(16px, 4vw, 32px);

    /* touch floor — min tap-target on interactive controls (44px is the platform norm) */
    --tap-min: 44px;
}
```

`clamp()` does the heavy lifting: the shell, `.page-head`, panels etc. consume `--page-pad` and
scale continuously — most surfaces never need a breakpoint at all. Morph's interactive controls
(button/chip/toggle/slider) get `min-height: var(--tap-min)` (or a documented opt-out for dense
desktop contexts) so tap targets stop being accidental.

### Layer 2 — container queries as the Morph convention

For layout that must *restructure* (columns collapsing, labels dropping, rows stacking), the
convention is **container queries, not viewport media queries**, because Morph is a component
library: a `Stat` in a full-width row and the same `Stat` in a third-of-a-grid cell need different
layouts *at the same viewport width*. Components adapt to their slot.

Support is a non-issue for us: container queries are baseline in every engine since 2023, and both
non-web heads are Chromium (WebView2 on Windows, Android WebView).

Mechanics:

- Morph **layout containers** (`Panel` — and so `Card` on top of it — `MorphLayout`'s item
  hosts, the Aperture floor, the route stage, and any box marked `.morph-container`) declare
  `container-type: inline-size` so anything inside them can query its slot. `MorphGrid` itself
  deliberately does *not*: a grid **track is not a slot** — the grid doesn't wrap its cells, so
  children of a bare grid query the container *outside* it. Put a Panel/Card/`.morph-container`
  in the track when children must query cell width (`Theme/containers.css` is the roster).
- Morph **components** ship `@container (max-width: …)` rules in their own CSS for their narrow
  form (e.g. `Header`: actions wrap under the title; `Stat`: label/value stack).
- `MorphGrid`'s viewport breakpoints migrate to container queries — same behaviour, but a grid
  inside a split pane now also collapses correctly.
- **Viewport `@media` stays legal in exactly one place**: the app shell (`app.css` /
  `MainLayout`), where "the viewport" genuinely is the container — the topbar collapse, page
  frame, and (later) any nav pattern change.

Convention for consumers: a feature widget styles its narrow form against *its own container*,
never against the viewport. That's the rule that stops the ad-hoc `@media (max-width: 640px)`
patches.

### Layer 3 — one structural escape hatch (`ViewportInfo`)

A small number of adaptations are structural, not stylistic — different markup, not different CSS
(the doc-render brief's pill-row → segmented-control case; a table → card-list swap). For those,
one primitive in `ABox.Client.Ui/Core` (or Morph if Morph components need it):

- A scoped `ViewportService`: JS interop registering `matchMedia` listeners for the (few, named)
  breakpoints, exposed as a cascading value (`ViewportInfo.Band` = `Compact | Medium | Wide`),
  re-rendering subscribers only when the band actually changes.
- Named bands, not raw pixels, and defined once — mirroring the CSS breakpoints so C# and CSS
  never disagree about where "compact" starts.

House rule: reach for it only when CSS can't express the change (different DOM, different
interaction). If a code review sees `ViewportInfo` used to toggle a padding, that's a smell —
that's Layer 1/2's job.

### Canonical narrow patterns (decide once, in Morph)

The doc-render brief's fork #3, generalised — patterns every screen needs, so they're decided
once as Morph behaviour instead of re-invented per feature:

| Pattern | Canonical narrow form |
| --- | --- |
| Pick-one-of-many (pill/chip row) | Horizontally scrolling segmented row (edge-faded, scroll-snap) — not a wrapping soup, not a `<select>` |
| Header with actions | Plain actions wrap below the title; a hosted `MorphActionRow` instead collapses surplus actions into a "…" menu and holds the band to one line (implemented: `docs/action-overflow-research.md`) |
| Topbar (shell) | Brand + toggle stay; nav collapses per shell `@media` (initially: tighter nav; a drawer only if/when nav outgrows two items) |
| Multi-column stat/kpi rows | `MorphGrid` container-query collapse (free once Layer 2 lands) |
| Wide tables (runs, PRs) | Card-list swap via `ViewportInfo` (Layer 3 — the legit use) |

## The guardrail — how we "stop breaking things"

Conventions decay without a tripwire. We already have the right harness — the Playwright suite in
`tests/ABox.Morph.Browser/`. Add a **phone-viewport probe** (`390×844`, the iPhone-ish default)
that walks the key screens (projects list, inbox, command center, demo pages) and asserts:

1. **No horizontal overflow** — `document.documentElement.scrollWidth <= clientWidth` (the #1
   phone-breakage symptom, trivially assertable).
2. **Tap-target floor** — every visible interactive element ≥ `--tap-min` in both dimensions.
3. **A `toHaveScreenshot` baseline per screen** at the narrow viewport, same as the existing
   `visual:` test — narrow regressions become a reviewable image diff.

Cheap to run, brutal at catching the "someone added a fixed-width row" class of regression. Wire
it as its own spec so it can graduate to CI independently of the animation probes.

## Rollout

Each phase is a small, independently shippable PR; nothing blocks feature work.

1. **Tokens + shell** — add the Layer-1 tokens; convert `.shell`/topbar/`.page-head` to consume
   them + the one shell `@media`. Every screen instantly stops overflowing at the frame level.
2. **Guardrail** — the phone-viewport Playwright probe, so phases 3–4 (and all future work) land
   against a net. Early on purpose: it will fail on known-broken screens first — baseline those
   as the to-fix list.
3. **Morph container-query primitives** — `container-type` on layout containers; narrow forms for
   Header/Stat/Grid; migrate `grid.css` breakpoints; document the convention in the Morph README.
4. **Canonical patterns + `ViewportInfo`** — the scrolling segmented row, header overflow, and the
   viewport service; retrofit the known offenders from the doc-render brief.
5. **Screen sweep** — walk the real screens (projects, inbox, command center) at 390px against
   the probe, fixing with Layers 1–2 only; anything needing Layer 3 gets flagged, not hacked.

## Non-goals

- **No per-device component forks** (`*.Mobile.razor`) — ever, per §2.
- **No CSS framework adoption** (Tailwind/Bootstrap) — the Morph theme is the design system;
  adding a parallel utility layer would split the token source of truth.
- **No mass rewrite of working desktop CSS** — mobile-first applies to new/touched code.
- **Not (yet) native-mobile UX** (bottom nav, gestures, safe-area insets beyond basics) — this
  strategy makes the UI *correct* on narrow viewports; a dedicated mobile-UX pass over the MAUI
  Android head is its own future effort and will sit on these primitives.
