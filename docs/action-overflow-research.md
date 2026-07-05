# Action overflow ("⋯ More") — research & next steps

**Status: research — the next responsive work package, not yet scheduled.**

The question: some components — canonically a row of action buttons in a header — shouldn't just
wrap/stack/scroll when narrow. Past a certain point the surplus should *collapse into a dropdown
menu*. Is that a common pattern with a standard solution, and how should Morph do it?

## Short answer

Yes — it's a named, converged pattern: **Priority+** (Brad Frost) for navigation, **toolbar
overflow / action bar** in design systems (Fluent UI `Overflow`, React Spectrum
`ActionGroup overflowMode="collapse"`, GitHub Primer `ActionBar`, Fluent UI Blazor
`FluentOverflow`). Every serious implementation lands on the same mechanism:

> **JS measurement decides *which* items fit** (ResizeObserver on the row + cached per-item
> widths, priorities, a reserved width for the More button); **CSS/markup renders the two
> states**; a **menu hosts the surplus**.

Pure CSS cannot do it, even in 2026: container queries answer "how wide is my slot", never "do my
children fit" — the same anti-circularity rule `Theme/containers.css` documents for why atoms are
never containers. What *has* moved to CSS is everything around the fit decision: the menu itself
(`popover` attribute + CSS anchor positioning — light-dismiss, Escape, top-layer, flip, all free,
comfortably inside our Chromium-133+ floor) and count-based styling (`sibling-count()`, 138+).

The strategy's canonical-patterns table already reserved the slot ("overflow beyond N into a '…'
menu"), and `header.css` defers it "until Morph has a menu/popover primitive" — this doc is that
work package's brief.

## What the reference systems teach

- **Fluent UI React v9 `Overflow`** (the deepest reference): ResizeObserver + two priority queues
  (visible/invisible); ordering = pinned > explicit priority > DOM order; the fit test sums
  *cached* item widths and **always reserves the More button's width** — the two ingredients that
  prevent the classic measure→hide→room-again→show oscillation. Updates are debounced; visibility
  lands as data attributes → CSS `display: none`.
- **React Spectrum `ActionGroup`**: renders each item **exactly once** from one item model —
  `slice(0, visible)` as buttons, the rest as menu items. No duplicated DOM (double tab stops,
  duplicate IDs), no moved DOM (which Blazor's render tree can't tolerate anyway). Also has a
  graceful pre-collapse stage: drop labels to icons before dropping items.
- **Fluent UI Blazor `FluentOverflow`** proves the shape works in Blazor — and its issue tracker
  warns about the two races to design against: fast resizes outrunning the observer, and item
  add/remove needing an explicit re-measure hook.
- **A11y (APG menu-button pattern)**: the trigger is `aria-haspopup="menu"` + `aria-expanded`
  with a real accessible name; Enter/Space/ArrowDown open onto the first item; Escape closes and
  **returns focus to the trigger**; a collapsed-away focused button must hand focus to the
  trigger, not evaporate. An action must keep the same accessible name and effect in both
  renderings — the strongest argument for the declarative item model.

## Proposed shape for Morph (two primitives, dependency order)

1. **`MorphMenu`** — independently valuable prerequisite. Native `popover` for the surface, CSS
   anchor positioning (`@supports`-guarded, like segmentedrow's fades) for placement; Blazor owns
   items + the APG keyboard contract. Open/close animations **finite** (never scroll/infinite —
   the `waitForAnimations`/`settle()` constraint segmentedrow.css documents).
2. **`MorphActionRow` + `overflow.js`** — a declarative item model
   (`<MorphAction Label Icon OnClick Pinned Priority>`, items register with the row; visible ones
   render as `MorphButton`s, surplus as `MorphMenu` items). `overflow.js` follows `viewport.js`'s
   edge-only discipline: it measures (cache + reserved More width + pinned>priority>order),
   flips `data-overflow-hidden` on losers **synchronously in JS** (no .NET round-trip, no
   flicker), and invokes .NET **only when the overflowed set changes** so Blazor re-renders the
   menu contents. First paint: all visible + `overflow: hidden` on the row (clip, don't wrap),
   corrected on the observer's first tick — `ViewportProvider`'s documented boot stance.
   The row itself is **not** `container-type: inline-size` (it's content-sized in a header —
   the atom anti-circularity argument); it measures against its slot.
3. **Adoption**: opt-in on `MorphHeader` first, soak, then consider default; retire the
   `header.css` TODO; document the boundary — *pick-one-of-many scrolls on the SegmentedRow
   rail; commands collapse into the menu*. No `ViewportBand` involvement — this is slot-driven
   measurement, not viewport structure.
4. **Polish (optional, later)**: FLIP the set change (survivors slide, leaver melts — finite,
   discrete-change-only, never during live drag-resize); Spectrum-style label-collapse stage.

**Probe additions** when it lands: a ~5-action demo header at 390×844 — More trigger present and
at the tap floor (free once it's a `.morph-control`); **conservation of actions** (visible
buttons + menu items = N, matching labels); an **oscillation test** (step the slot width across
the threshold both ways, `settle()`, assert the visible set is stable across a few frames).

## Open design questions (decide at implementation time)

- Priority API: `Pinned` + DOM order only (Primer), or numeric `Priority` too (Fluent)? Start
  minimal; numeric is additive.
- `MinVisible` default — may the last action collapse (with Spectrum's "menu of one → show the
  item" guard), or is the primary always visible? Product call (Frost: prioritization is a
  product decision, and items in a menu lose discoverability).
- Row semantics: `role="toolbar"` + roving tabindex now, or plain tab order until rows exceed
  ~4 visible controls?
- Menu rendering fidelity: label+icon only (safe) vs arbitrary fragments (semantics drift risk).
- Does `MorphHeader` ever auto-wrap its `Actions` (DOM change for existing consumers → soak
  first)?

Key sources: Brad Frost "Revisiting the Priority+ Pattern"; CSS-Tricks "Priority+ Navigation";
Fluent UI `priority-overflow/overflowManager.ts`; React Spectrum `ActionGroup` source; Primer
Action bar; APG menu-button pattern; MDN anchor positioning + Popover API; fluentui-blazor
issues #873 / PR #1172 (the Blazor race lessons).
