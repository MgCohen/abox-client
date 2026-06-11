# FLIP + Hero spike — findings

**Question.** Can we get (1) Flutter-style *hero* animations — the same element
flying between two views — and (2) *layout-adapt* animation — siblings sliding to
fit when content is added/removed/resized, instead of jumping? **Both: yes.**
Proven in system Chrome via `tools/frontend-verify/probe-flip-hero.mjs` — **9/9**.

```
VT supported: true · flipAddPeak=3  vtReflowPeak=14  heroPeak=10
[PASS] FLIP reflow · siblings animate on add / remove / resize
[PASS] View-Transition reflow · browser-driven FLIP runs
[PASS] Hero · shared element animates across views, detail renders, Back flies home
[PASS] no console / page errors
```

The peaks are the real proof: a single static screenshot can't freeze the flight,
but per-frame `document.getAnimations().length` shows live Animation objects
running mid-mutation (3 surviving siblings under FLIP; 14 old/new pseudo pairs
under VT; 10 pseudo-anims for the hero) — geometry is *animating*, not snapping.

## The one idea behind both

Both reduce to **FLIP** — First / Last / Invert / Play: measure the box before,
let layout change, transform the element back to where it *was*, then play that
transform to zero so the browser interpolates old-box → new-box. A hero is just
FLIP where the delta is large and spans two views; reflow is FLIP where the delta
is small and in place.

This is **a different engine from Morph.** Morph is a *phase/swap* engine — old
subtree exits, empty hold, new subtree enters; it destroys the old DOM and
animates *appearance* (shadow/lift/opacity). FLIP is a *geometry-continuity*
engine — the same nodes persist and we animate the *change in their box*. They are
complementary, exactly like Framer Motion's `AnimatePresence` (enter/exit = Morph)
vs `layout`/`layoutId` (reflow + shared element = this). A mature UI runs both:
heroes **fly** while everything else does the phase dance — which is how Flutter
does it too.

## Two implementation routes, and when each wins

The spike implements reflow **both ways** so they can be compared directly:

| | **Hand-rolled FLIP** (Web Animations API) | **View Transitions API** |
|---|---|---|
| What animates | the **live** DOM node (content stays real, selectable, interactive) | a **snapshot image** of the element |
| Wiring cost | measure rects before/after, compute deltas, `el.animate(...)` | tag elements with `view-transition-name`, wrap the mutation in `startViewTransition(cb)` — browser does the FLIP |
| Cross-view hero | needs a persisted element or an overlay clone (fiddly with Blazor diffing) | **trivial** — same `view-transition-name` in both views and it just flies |
| Mid-flight content | live | frozen (a picture) |
| Interruptibility | full control (cancel/redirect the WAAPI animation) | coarser; a new transition supersedes |

**Recommendation — use both, split by use case:**

- **Hero / shared-element → View Transitions.** It is *built* for cross-DOM-swap
  shared elements; the manual route fights Blazor's node recycling. Snapshot
  freezing is a non-issue because the hero's content is stable across the flight.
- **In-place reflow (add/remove/resize) → hand-rolled FLIP.** Live nodes matter
  here (a list whose rows stay interactive mid-slide), and the per-item
  `view-transition-name` bookkeeping + snapshot freeze are a worse fit for
  frequent, content-live reflow. VT reflow *works* (vtReflowPeak=14) but animates
  pictures of the rows.

## Reconciling with the earlier "View Transitions dropped" decision

The transition-engine de-risking dropped VT **for screen swaps** — correctly:
pure-CSS gave more control over the melt/extrude and needed no JS. That conclusion
stands and is untouched. Heroes and reflow are a *different problem* that pure CSS
**cannot** express (there is no CSS way to animate a layout-driven position
change). So VT comes back onto the table **narrowly, for these two cases only** —
not a reversal of the swap-engine decision.

## Costs / caveats (the honest part)

- **This needs JS.** `getBoundingClientRect` (FLIP) and `startViewTransition` (VT)
  are browser primitives C#/CSS can't express. That's consistent with Morph's
  stated rule ("JS only for a browser primitive," same as the `getAnimations`
  completion seam) — but it *is* more interop than Morph carries today, and a real
  FLIP helper is more code than the ~5-line completion shim.
- **VT is one transition at a time** per document; overlapping mutations queue.
  Fine for user-driven nav, something to mind for rapid programmatic churn.
- **`view-transition-name` must be unique** per captured element. For a dynamic
  list that means stamping a stable per-row name (we used the row id).
- **Browser support:** `startViewTransition` is on our Windows-first Chrome/Edge
  target (probe confirms). Same-document VT is now in Safari/Firefox too; the
  probe degrades to an instant swap when absent. Hand-rolled FLIP works everywhere.
- **Reduced motion:** both paths are gated — FLIP skips `el.animate`, VT zeroes the
  `::view-transition-*` animations. Verified by the media-query guard in the spike.

## What this means for the layout design

The original layout fork (Morph stays surface-only / grows layout primitives /
product-UI layer owns it) gains a third axis the spike just legitimized: a
**layout-motion engine** sitting *beside* Morph, not inside it. Likely shape:

- a small `Flip`/`useLayoutAnimation` helper (measure → invert → play) for in-place
  reflow of any container, and
- a `Hero`/`SharedElement` wrapper that stamps `view-transition-name` and routes
  the navigation through `startViewTransition`.

Neither belongs in Morph's phase engine; both compose *with* it (a hero flies
while the page around it Morphs). That's the design conversation to have next —
this spike only proves the capability is real and picks the route per use case.

## Run it

```
cd tools/frontend-verify && npm install      # once
node probe-flip-hero.mjs                      # headless, asserts + screenshots
node verify.mjs "file:///<abs>/spikes/flip-layout-hero/index.html" --headed   # watch live
```

Throwaway: `spikes/flip-layout-hero/` + `tools/frontend-verify/probe-flip-hero.mjs`.
Delete once the layout-motion direction is decided.
