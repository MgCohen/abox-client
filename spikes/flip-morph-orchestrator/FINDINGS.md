# FLIP + Morph orchestrator — findings

**Question.** Can FLIP (geometry-continuity: things *move*) and Morph (appearance:
things *melt/extrude in & out*) compose into one coherent layout transition — where
on a single change some surfaces stay, some slide, some leave and some enter, all at
once — without overlap, z-order glitches, or corruption when interrupted?

**Answer: yes — but only with a single orchestrator that owns the whole transition.**
Proven in system Chrome via `tools/frontend-verify/probe-orchestrator.mjs` — **8/8**,
including a 7-interrupt stress test. Visually it uses the **real Morph package CSS**
(`.neu-raised` / `.neu-inset` + `raise-in/out` / `inset-in/out`), so it matches the
demo, not a look-alike.

```
singlePeak=6 · 7-interrupt final settles to exact layout · 0 orphans · 6 cells · 0 stuck anims
[PASS] single transition · stay+move+enter+leave animate concurrently (6 anims)
[PASS] single transition · settles to exactly the target layout, 0 overlays
[PASS] after 7 interrupts (85ms apart) · settles to exactly the final layout
[PASS] after 7 interrupts · zero orphan overlays · exactly 6 cells (no leaks/dupes)
[PASS] settled · no animation left running · no console errors
```

---

## The headline: it was never a FLIP-vs-Morph conflict

A first spike (`spikes/flip-layout-hero/`) validated the two *effects* individually —
hero flight, reflow slides, melt/extrude — but composed them with **independent
per-action handlers**. On the 2×2 grid that broke three ways:

1. **Movers slid *behind*** other tiles — no z-order management.
2. **A survivor arrived in a cell while the old occupant was still melting there** —
   no sequencing; melt + move + extrude fired independently.
3. **Rapid clicks corrupted state** — the killer: hand-rolled FLIP measures
   `getBoundingClientRect`, and a second click measured it *mid-transform*, computing
   garbage deltas off an animated position.

None of these is "Morph and FLIP are incompatible." All three are the absence of a
single thing that **owns the transition**. That thing is the `Stage` below.

## The two engines stay distinct; the Stage coordinates them

- **Morph = appearance.** A surface's raised/inset shadow extrudes in (`raise-in`,
  `--lift` 0→1) or melts out (`raise-out`, 1→0). Pure CSS keyframes, the package's own.
- **FLIP = geometry.** A surviving surface translates from its old box to its new box
  (measure → invert → play). JS + a transform.

They are complementary, exactly like Framer Motion's `AnimatePresence` (enter/exit) vs
`layout`/`layoutId` (reflow + shared element). A surface that *survives* a layout
change **moves** (FLIP); a surface that *appears/disappears* **morphs** (Morph CSS). No
element does both — which is why they never fight, *once a coordinator routes each
element to the right engine.*

## The Stage — the actual model (~90 lines)

One `createStage(container, makeEl)` owns a single `go(layout)` transition:

1. **Generation token** `++gen` — every transition gets an id; stale ones self-discard.
2. **Drop in-flight overlays** — leavers from a superseded transition are gone.
3. **Measure FIRST** = `getBoundingClientRect()` of current children — *transform-inclusive*,
   so an interrupt re-measures from where things **visually are** → smooth redirect, no jump.
4. **Mutate** to the new layout. `paint()` cancels each reused node's in-flight animation
   (`getAnimations().cancel()`) and clears transient styles → clean layout rects.
5. **Measure LAST**, then classify every element:
   - **stay** (in both, same box) → nothing
   - **move** (in both, box changed) → FLIP translate, `z-index:3` (**above all — never slides behind**)
   - **enter** (only after) → real `raise-in`/`inset-in`, `z-index:2`
   - **leave** (only before) → real `raise-out`/`inset-out` as a **pinned overlay** at its old
     box (`position:absolute`, `z-index:1`) so survivors can FLIP into the freed cell while it melts
6. **Completion gate** — `await Promise.allSettled(allAnims)`; if `myGen !== gen`, a newer
   transition superseded this one, so bail. This mirrors Morph's existing `getAnimations`
   completion seam.

Z-order falls out as `move(3) > enter(2) > leave(1) > stay(0)`: movers glide over
everything, incomers cover the melting outgoers. That one rule fixes "slides behind."

## Using the *real* Morph appearance (not a reimplementation)

The first cut hand-rolled a `--lift` fade in WAAPI on HSL-colored squares — which looked
nothing like Morph and didn't use the package. Corrected: the spike `<link>`s the
package's [`theme.css`](../../src/Morph/wwwroot/theme.css),
[`raised.css`](../../src/Morph/wwwroot/raised.css),
[`inset.css`](../../src/Morph/wwwroot/inset.css) verbatim, the blocks are real
`.neu-raised` / `.neu-inset` surfaces, and the Stage triggers the package's **real
keyframes** by name:

```js
el.style.animation = `${name} var(--enter-dur) var(--enter-ease) both`; // name = raise-in | inset-in | raise-out | inset-out
```

So the appearance is 100% Morph CSS; the only JS-driven motion is the FLIP transform on
moves. After an enter finishes, its `both`-fill animation is cleared so the surface rests
at its natural `--lift` instead of lingering in `getAnimations()`.

## Costs / caveats (the honest part)

- **This is standalone HTML linking the package CSS** — it proves the *model* and the
  *look*, not the Blazor integration. The real port is a JS module (like `morph.js`) for
  the FLIP measure/move + a Blazor component that drives `go()` over interop. The ~90-line
  Stage is the thing to port; nothing here suggests it won't.
- **FLIP needs JS** (`getBoundingClientRect`) — more interop than Morph's phase engine
  carries today, but consistent with its "JS only for a browser primitive" rule (same
  justification as the `getAnimations` completion seam).
- **Triggering Morph keyframes imperatively** (`style.animation = …`) reuses the package's
  *keyframes + surfaces* but bypasses its `.morph-stage[data-phase]` driver and the
  **depth-stagger cascade**. For a per-element layout transition that's correct (there is no
  screen-wide phase), but it means the Stage is a *second* trigger alongside `MorphStage` /
  `MorphRouteStage`, not a reuse of them. Open question whether layout transitions want any
  stagger at all.
- **Content lead/trail** (Morph's two-tier content fade) is not exercised here — the blocks
  are single surfaces. Worth checking when surfaces carry real content.
- **One transition at a time per Stage** by construction (the generation token). Concurrent
  *independent* Stages are fine; concurrent transitions on the *same* container queue via
  interrupt-and-redirect, which is the intended behavior.

## What this means for Morph

The Stage is a **layout-transition capability that sits *beside* the phase engine**, not
inside it:

- `MorphStage` / `MorphRouteStage` — **phase/swap**: old screen out, empty, new screen in.
  For *replacing* content.
- `Stage` (this) — **layout transition**: same surfaces rearrange; stay/move/enter/leave
  coordinated. For *rearranging* content.

Both speak the same appearance vocabulary (`raise-in/out`, `inset-in/out`, `--lift`) and the
same completion seam (`Promise.all(...finished)`). A real product screen would use both: a
route swap Morphs the page, and within a page a list reflow / shared-element move runs the
Stage. Recommended next step: port `createStage` into the package as `morph-layout.js` +
a `MorphLayout` Blazor wrapper, and re-prove the 8 checks against real components.

## Provenance / supersession

- Supersedes the *composition* approach in `spikes/flip-layout-hero/FINDINGS.md` (which
  validated the individual effects + the VT-vs-FLIP route choice, but not coordination).
  The route conclusions there still stand: View Transitions for cross-view heroes, FLIP for
  in-place geometry.

## Run it

```
cd tools/frontend-verify && npm install          # once
node probe-orchestrator.mjs                       # headless: asserts 8 checks + screenshots
node verify.mjs "file:///<abs>/spikes/flip-morph-orchestrator/index.html" --headed   # watch live
```

Throwaway: `spikes/flip-morph-orchestrator/` + `tools/frontend-verify/probe-orchestrator.mjs`.
Delete once the layout-transition capability is designed into the package.
