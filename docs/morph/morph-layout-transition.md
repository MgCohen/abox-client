# Morph layout-transition capability (`MorphLayout`)

**Status:** ✅ built (2026-06-12) — phases 1–4 **and** the buildable half of phase 5 landed
in `src/Morph` (`Layout/MorphLayout` + `measureRects`/`playFlip` in `morph.js` + `Rect` +
per-item CSS in raised/inset/cutout) and `src/Morph.Demo` (`Pages/Layout.razor`, with a
dedicated shared-element **hero** section). Verified **12/12** by a throwaway headless
Playwright probe: concurrent move/enter/leave, FLIP scale path, pure reorder, exact settle,
7-interrupt stress, a hero element that moves 548px + scales 0.46 in one transition, no
leaks/console errors. The repo has no `tools/frontend-verify`, so the probe lived in
gitignored `artifacts/` rather than as a committed tool. **Only remainder:** retiring the
`flip-morph-orchestrator` + `flip-layout-hero` spikes (and their probes) — these live in the
`remote-unity-agents` repo, which is out of scope for this workspace, so that cleanup is
left to that repo's owner. ·
**Scope:** `src/Morph` (new `Layout/` component + 2 JS primitives + per-item CSS +
2 interop methods) · `src/Morph.Demo` (demo page) · **Owner:** —

> **Two refinements made during the port** (the doc's shape held; these are corrections):
> (1) the per-item CSS is a **descendant** selector (`.morph-item-enter .neu-raised`), not
> the same-element form sketched below — the phase class lives on the MorphLayout host and
> the surface is its child. (2) **z-index is owned entirely in C#** (survivors over-tiered
> as movers for the transition, cleared at settle), not stamped by JS in `playFlip` — so
> Blazor owns z-index end to end and a settled host can't keep a stale JS-set value. The
> FLIP transform is also caught by the existing `waitForAnimations` via a one-clause filter
> widening (`.morph-item, [data-morph-key]`).

This document is standalone. Read it cold and you should understand what the new
capability does, why it sits *beside* the phase engine rather than inside it, the
exact architecture (who owns the DOM, where coordination lives), and step-by-step
what to build with a done-when gate per phase.

> **Provenance.** A throwaway spike (`flip-morph-orchestrator`, in the
> `remote-unity-agents` repo) proved the *interaction model* in standalone HTML
> (FLIP geometry + Morph appearance compose into one coordinated transition; 8/8
> incl. a 7-interrupt stress test). A thermo-nuclear review of that spike
> (2026-06-11) concluded the **model is the asset, the 90-line JS `createStage` is
> not** — porting it verbatim would invert the package's architecture (JS owning
> the DOM) and fight Blazor's renderer. This plan ports the *model* under the
> package's existing architecture: **C# orchestrates, the completion/generation
> kernel is reused, JS is a dumb measure + play primitive, appearance stays 100%
> CSS.** See "Architecture" for the why.

---

## What this is

`MorphStage` *replaces* content — one screen melts out, hold-at-empty, the next
extrudes in. `MorphLayout` *rearranges* content — a collection whose membership
and order change, animated as one coordinated transition:

- **survivors** (in both before & after) **move** — FLIP geometry (translate, and
  scale when they resize), riding above so they never slide behind;
- **leavers** (gone) **melt out** — the package's real `raise-out`/`inset-out`
  appearance, in place, until the animation finishes;
- **enterers** (new) **extrude in** — the real `raise-in`/`inset-in` appearance.

All at once, interrupt-safe. This is the Framer-Motion split made concrete:
`MorphStage` ≈ `AnimatePresence` (enter/exit), `MorphLayout` ≈ `layout`/`layoutId`
(reflow + shared-element). Both speak the same appearance vocabulary
(`--lift`, `raise/inset-in/out`) and the same completion seam.

## What this is NOT (non-goals)

- **Not folded into `MorphStage`.** They are sibling capabilities (replace vs
  rearrange). Folding would tangle two distinct state models.
- **Not a JS orchestrator.** No JS-owned DOM mutation, no JS identity pool, no
  second generation token. Those were spike scaffolding; they are deleted here.
- **Not a second appearance pipeline.** Enter/leave fire the *existing* keyframes
  via CSS, not via imperative `el.style.animation = "..."`. The depth-stagger and
  content lead/trail vocabulary stays available, not silently bypassed.
- **Not depth-stagger by default.** A layout reflow is per-element, not a screen
  cascade; `--morph-delay` defaults to 0. Add a stagger model only on a second
  real need (YAGNI).
- **Cross-view heroes stay on View Transitions** (the route conclusion from the
  `flip-layout-hero` spike still stands). `MorphLayout` is for same-container
  reflow + shared-element move *within* a rendered screen.

---

## Architecture — the four review fixes, baked in

The spike's `createStage` carried four structural problems as a Blazor port. Each
is designed out here:

| Spike (JS, problem) | This plan (fix) |
|---|---|
| `paint()` does `el.remove()` / `appendChild` — **JS owns the DOM**, fights Blazor's differ | **Blazor owns the DOM.** `@key` per item; JS never adds/removes/reparents a node. |
| `pool` Map — **second identity source of truth** | **`@key` is identity.** No pool. |
| `let gen` + `Promise.allSettled` — **duplicate generation/completion kernel in JS** | **Reuse `PhaseCompletion` (C#) + `MorphInterop.WaitForAnimationsAsync`** — the kernel that already ships. |
| `el.style.animation = "raise-in …"` — **imperative trigger bypasses `--morph-delay`, content lead/trail, `TransitionDefinition.Vars`** | **Per-item CSS phase** drives the same keyframes; the whole tuning vocabulary comes along. |

**Ownership boundary (the one rule):** Blazor owns structure and appearance; JS
owns *only* transient geometry. JS does exactly two things — read live rects, and
play a transform — and touches nothing else.

### The orchestration (C#, in the component)

A single `Items` change runs this dance; it is the FLIP "First/Last/Invert/Play"
fused with AnimatePresence-style "keep leavers mounted until exit finishes":

1. **`OnParametersSetAsync`, on a real `Items` change** (guard the first render —
   initial mount just renders, no transition):
   - **Measure FIRST** — `await Interop.MeasureRectsAsync(stageEl)` reads the live,
     **transform-inclusive** rects of everything currently in the DOM (so an
     interrupt re-measures from where things *visually are* → smooth redirect, the
     spike's key nuance). The DOM still shows the *old* layout because we have not
     mutated `_rendered` yet.
   - **Diff by key** → `entering`, `surviving`, `leaving`.
   - **Mutate the render set** `_rendered` = survivors + enterers (phase `Enter`) +
     leavers kept mounted (phase `Exit`). `_first = capturedRects`. Bump generation
     via `_completion.Begin()` (this supersedes any in-flight transition).
   - Return → Blazor renders the new layout. Survivors are now at their LAST
     positions; enter/exit CSS animations begin from `data-item-phase`.
2. **`OnAfterRenderAsync`** (gated once-per-generation via `_completion.TryBeginWait`):
   - **Play** — `await Interop.PlayFlipAsync(stageEl, _first)`: for each survivor,
     measure LAST, cancel any prior *transform* animation, compute invert
     (`dx,dy` + `sx,sy` from size delta), `el.animate(translate+scale → none)`.
     Enterers/leavers are skipped (no FIRST rect / not surviving) — their
     appearance is already running via CSS.
   - **Await completion** — `await Interop.WaitForAnimationsAsync(stageEl)`. The
     existing `getAnimations({subtree:true})` seam catches the FLIP transforms
     *and* the CSS enter/exit keyframes in one await. No new completion logic.
   - `_completion.CompleteIfCurrent(generation)`.
3. **Settle** (back in the awaiter, if `IsCurrent`): drop the `leaving` entries from
   `_rendered`, clear `_first`, set survivors' phase to `Idle`, `StateHasChanged()`.
   If superseded (`!IsCurrent`), bail — a newer transition owns the DOM now.

Interrupt-safety falls out of the reused kernel: `Begin()` supersedes, the FIRST
re-measure is transform-inclusive, and `PlayFlipAsync` cancels the prior transform
before measuring LAST — the same three guarantees the spike proved, now in C#.

### Z-order

Move > enter > leave > idle, so movers glide over melting leavers and never slide
behind. Set as a per-item inline `z-index` from the item's phase (idle 0, leave 1,
enter 2, move 3), cleared on settle. (The "move" tier is applied in
`PlayFlipAsync` since "is it moving" is only known after LAST is measured;
enter/leave/idle tiers come from `data-item-phase` in the render.)

### The JS primitives (new, ~25 lines total, beside the existing 11-line `morph.js`)

```js
export function measureRects(container) {            // FIRST/LAST, transform-inclusive
  const rects = {};
  for (const el of container.querySelectorAll("[data-morph-key]"))
    rects[el.dataset.morphKey] = el.getBoundingClientRect();
  return rects;
}

export function playFlip(container, first, durMs, ease) {
  for (const el of container.querySelectorAll("[data-morph-key]")) {
    const f = first[el.dataset.morphKey];
    if (!f) continue;                                // enterer — CSS owns its appearance
    el.getAnimations().filter(a => a.animationName === "").forEach(a => a.cancel()); // prior FLIP only
    const l = el.getBoundingClientRect();
    const dx = f.left - l.left, dy = f.top - l.top;
    const sx = f.width / l.width, sy = f.height / l.height;
    const moved = Math.abs(dx) > 0.5 || Math.abs(dy) > 0.5;
    const resized = Math.abs(sx - 1) > 0.01 || Math.abs(sy - 1) > 0.01;
    if (!moved && !resized) continue;
    el.style.zIndex = "3";
    el.animate(
      [{ transform: `translate(${dx}px,${dy}px) scale(${sx},${sy})`, transformOrigin: "top left" },
       { transform: "none", transformOrigin: "top left" }],
      { duration: durMs, easing: ease });
  }
}
```

Note: only programmatic animations (`animationName === ""`) are cancelled — the
CSS enter/exit keyframes are left untouched. Completion is awaited separately via
the *existing* `waitForAnimations`, which already `requestAnimationFrame`s so it
collects after both the CSS and the FLIP animations have registered.

### The per-item CSS (new selectors, reused keyframes)

The screen engine triggers appearance with a stage-wide attribute
(`.morph-stage[data-phase="enter"] .neu-raised { animation: raise-in … }`). A
layout transition has enter and exit happening *concurrently on different items*,
so the trigger must be **per item**. Add, beside each existing per-style rule:

```css
.morph-item-enter.neu-raised { animation: raise-in  var(--enter-dur) var(--enter-ease) both; animation-delay: var(--morph-delay, 0ms); }
.morph-item-exit.neu-raised  { animation: raise-out var(--exit-dur)  var(--exit-ease)  both; animation-delay: var(--morph-delay, 0ms); }
/* + content lead/trail rules mirrored from the stage-wide ones; + inset/cutout equivalents */
```

The **keyframes are 100% reused** (`raise-in/out`, `inset-in/out`, `morph-content-*`);
only the selector that triggers them is new. `TransitionDefinition.Vars` (durations,
eases, lead/trail) projects onto the stage the same way, so the look stays unified
with the screen engine. `--morph-delay` defaults to 0 (no cascade) — a layout
stagger is a future, separate decision.

---

## Component surface (the public API)

```razor
<MorphLayout Items="VisibleCards" ItemKey="@(c => c.Id)" Context="card">
    <MorphSurface Style="card.Style">@card.Title</MorphSurface>
</MorphLayout>
```

- `[Parameter, EditorRequired] IReadOnlyList<TItem> Items` — the desired visible set;
  the caller mutates this, the component animates the delta.
- `[Parameter, EditorRequired] Func<TItem, TKey> ItemKey` — identity.
- `[Parameter, EditorRequired] RenderFragment<TItem> ChildContent`.
- Each rendered item host carries `data-morph-key="@key"`, `class` includes the
  phase class, and `@key="key"`. The surface inside is an ordinary `MorphSurface` /
  `.neu-*` — `MorphLayout` does not dictate appearance, only coordinates it.

The component is a `ComponentBase` that *composes* `PhaseCompletion` + `MorphInterop`
+ `MorphOptions`. It does **not** inherit `MorphStageBase` (that base carries
screen-specific depth/load/error semantics that do not apply). Reuse is at the
*kernel* granularity, not the *screen-orchestrator* granularity.

---

## Build phases (each: warning-free build + green tests + browser-verified + one commit)

### Phase 0 — capture the revised port shape

Update the `flip-morph-orchestrator` spike's FINDINGS §"What this means for Morph"
(in the `remote-unity-agents` repo) to point at this plan and record the
"C#-orchestrated, JS-measures-only" decision, so the conclusion survives the
spike's eventual deletion.
**Done when:** FINDINGS links this plan; no code change.

### Phase 1 — JS primitives + interop

Add `measureRects` + `playFlip` to `src/Morph/wwwroot/morph.js`; add
`MeasureRectsAsync(ElementReference) → Dictionary<string,Rect>` and
`PlayFlipAsync(ElementReference, IReadOnlyDictionary<string,Rect>, int durMs,
string ease)` to `MorphInterop.cs`. Introduce a small `Rect` record in
`Contracts`/`Engine` (serializes left/top/width/height).
**Done when:** slnx builds warning-free; a throwaway interop smoke test
(measure → mutate → play in a minimal page) shows a survivor translating.

### Phase 2 — per-item CSS

Add `.morph-item-enter/.morph-item-exit` rules (+ content lead/trail mirrors) to
`raised.css`, `inset.css`, `cutout.css`, reusing existing keyframes; respect
`prefers-reduced-motion`. No new keyframes.
**Done when:** a static page toggling the phase class on a `.neu-raised` shows the
real melt/extrude (identical to the screen engine's), reduced-motion disables it.

### Phase 3 — `MorphLayout` component (the orchestration)

Build `src/Morph/Layout/MorphLayout.razor` (+ codebehind) implementing the dance
above: FIRST in `OnParametersSetAsync`, render with per-item phase + `@key`, PLAY +
await in `OnAfterRenderAsync`, settle/drop-leavers, generation supersession via
`PhaseCompletion`, z-order tiers. First-render guard. Reduced-motion: skip
measure/play, just render.
**Done when:** slnx builds warning-free; existing `Morph.Tests` stay green; a demo
page reflows a small collection (add/remove/reorder) with survivors moving, leavers
melting, enterers extruding — coordinated, no node leaks.

### Phase 4 — re-prove the 8 checks against the real component

Add a `MorphLayout` demo page to `src/Morph.Demo` (a ring of layouts like the
spike's A–H grid, a "Next layout" + "Rapid ×7" control). Add
`tools/frontend-verify/probe-morph-layout.mjs` mirroring the spike's
`probe-orchestrator.mjs` but driving the Blazor component over the dev server:
single transition animates (stay+move+enter+leave concurrent), settles to exact
layout, 0 orphan overlays / no leaked-or-duplicated nodes, 7 interrupts settle to
the exact final layout, no stuck animations, no console errors.
**Done when:** probe is **8/8** against the Blazor component (parity with the
spike), screenshots show real `.neu-raised`/`.neu-inset` surfaces.

### Phase 5 — shared-element move (hero within a screen) + retire the spike

Exercise the resize/scale path: a surface that both moves and changes size between
two `Items` states (the §"boundary that won't hold" case from the review — make
sure one element *can* move + resize together; surface style change mid-flight is
out of scope, noted). Then retire the `flip-morph-orchestrator` + `flip-layout-hero`
spikes + their probes in the source repo (the capability now lives in the package).
**Done when:** a move+resize hero animates smoothly; spikes retired; memory updated.

---

## Risks / caveats (the honest part)

- **FIRST/LAST ordering across Blazor's async render.** The plan relies on
  `OnParametersSetAsync` running *before* the render that reflects the new `Items`,
  and `OnAfterRenderAsync` running *after*. This holds because `_rendered` (our
  field) is only mutated inside `OnParametersSetAsync` after the FIRST measure;
  validate it explicitly in Phase 3 (a survivor must not jump).
- **Leaver layout during exit.** A melting leaver kept in normal flow would hold its
  grid cell and block survivors from FLIPing into it. Resolution: render leavers
  `position:absolute` pinned at their FIRST box (out of flow) for the exit, the way
  the spike's overlay did — but **Blazor renders that node**, JS only reads it.
  Confirm survivors reclaim the freed cell in Phase 3.
- **Two animation start points** (CSS enter/exit at render vs FLIP transform in
  `OnAfterRender`) skew by ≤1 frame. Acceptable; `waitForAnimations` already
  rAF-defers its collection so neither is missed.
- **`getAnimations` cancel filter.** `playFlip` cancels only `animationName === ""`
  (programmatic) so it never kills a CSS keyframe. If a future move uses a *named*
  WAAPI keyframe, revisit the filter (tag programmatic anims instead).
- **Spike → Blazor is a real reimplementation**, not a lift. The model is proven;
  the interop ordering (above) is the one genuinely new thing this plan introduces.

## Decisions taken (defaults; flag to change)

- **CSS lives per-style** (`raised/inset/cutout.css`), mirroring the existing
  pattern, not a separate `layout.css`. Keeps each style self-contained.
- **Scale included in v1** (`playFlip` computes `sx,sy`), so move+resize works from
  the start and the review's "no element does both" boundary has a home. Surface
  *style* change mid-flight (raised→inset) stays out of scope.
- **No layout stagger** (`--morph-delay` = 0). Add only on a second real need.
- **Reuse `PhaseCompletion`, do not inherit `MorphStageBase`.** Share the kernel,
  not the screen orchestrator.
- **Siblings, not a shared base component (decided).** The two are mostly *different*
  (`MorphStage` = sequential phase machine + hold-at-empty + Load/error/depth;
  `MorphLayout` = concurrent FLIP dance, none of that). The only real overlap is the
  kernel (already a composed class) plus a ~15-line `OnAfterRenderAsync`
  wait-scheduling loop. A shared *base* would hoist only that thin loop at the cost
  of an inheritance hop and a coupling magnet. If that loop genuinely repeats
  verbatim across both components (a real second use), dedup it by pushing it
  **into `PhaseCompletion`** (a small `RunGuarded`/`AwaitAnimations` method) —
  composition, the tool already in use — not by introducing a base class.
