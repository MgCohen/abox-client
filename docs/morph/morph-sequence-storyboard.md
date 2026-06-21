# Morph sequence storyboard (`MorphSequence`)

**Status:** 📋 proposed (2026-06-21) — design only, no code yet. Owner: —
**Scope (planned):** `src/ABox.Morph` (new `Sequence/MorphSequence` component +
`MorphTimeline` coordinator + a `Step` pass-through on `MorphShape` and the four
style wrappers + ~2 selectors in `engine.css`) · `src/ABox.Morph.Demo` (a storyboard
demo page). No JS, no phase-machine, no keyframe changes.

This document is standalone. Read it cold and you should understand what the
capability does, **why it needs almost no engine change** (it rides the existing
`--morph-delay` lever), the exact authoring surface, and what to build with a
done-when gate per phase.

> **Review corrections (2026-06-21, before any code).** A design review against the
> live engine confirmed the core approach but caught three things the first draft
> got wrong or glossed: (1) **Cutout is not wired to `--morph-delay` at all** —
> `cutout.css:103-117` animates the floor/ring with no `animation-delay`, so a
> storyboard can't sequence a Cutout until those rules are wired (Phase 2 below).
> (2) The draft was **internally inconsistent about offset emission** (plain `{ms}`
> in one place, a `calc(… + var(--rand)*var(--scatter))` in another) — resolved by
> making v1 emit **absolute offsets only** and deferring group scatter to v2.
> (3) A `MorphSequence` wrapped around a `MorphLayout` is a **silent no-op** (layout
> CSS reads `var(--morph-delay, 0ms)` with no stage `data-phase` to feed `--seq-*`) —
> now an explicit guard. These are folded into Risks, Decisions, and the build
> phases below.

---

## What this is

Today a screen's entrance/exit is one *formula*: every `.morph-item` animates with
`animation-delay: var(--morph-delay)`, and `--morph-delay` is computed in
`engine.css:9-17` from the item's nesting **depth** plus a per-item **random**
scatter — the "random depth morph." It is automatic and you author nothing.

`MorphSequence` lets you, **on one specific screen**, replace that automatic cascade
with a hand-authored **storyboard**:

> load the background, *then* the header, *wait a second*, *then* this bunch of cards.

It is purely opt-in and purely additive. A node you don't tag keeps today's
random-depth behavior — you can mix scripted and default nodes on the same screen.

## The core insight — it rides one variable

The storyboard does **not** introduce a second appearance pipeline. The random
cascade is just *one source* for `--morph-delay`; a storyboard is *another source*
for the same variable. So the keyframes (`raise-in/out`, `inset-*`, `cutout-*`,
`morph-content-*`), the JS, the `MorphStageBase` phase machine, the
completion/generation kernel — **all unchanged**. The phase machine already awaits
*every* animation in the subtree (`MorphStageBase.cs:48`), so a long scripted
timeline with a 1-second gap simply extends the enter phase until everything
settles. Nothing downstream needs to know the delays came from a script.

The whole feature is therefore **an authoring layer that computes each tagged
node's `--morph-delay`** — plus one small, elegant edit to `engine.css` (below) that
makes the default formula the *fallback* of the scripted value.

## What this is NOT (non-goals)

- **Not the default.** Untagged screens and untagged nodes keep the random-depth
  morph, byte-for-byte. The storyboard is something you reach for deliberately.
- **Not a new keyframe/appearance system.** It only reschedules the *existing*
  enter/exit keyframes. Durations, eases, content lead/trail still come from
  `TransitionDefinition.Vars`.
- **Not a JS timeline engine.** No `el.animate` orchestration, no per-frame JS. The
  delays are CSS custom properties; the browser sequences them.
- **Not per-frame keyframe authoring.** You order *when surfaces appear*, not custom
  motion curves per element. (That's what `TransitionDefinition` eases are for.)
- **Not for `MorphLayout`.** Layout reflow is concurrent per-element FLIP, a
  different model; this is for a screen's enter/exit cascade (`MorphStage` /
  `MorphRouteStage`). See `morph-layout-transition.md`.

---

## The authoring surface

A `MorphSequence` wraps the screen's content, declares the timeline, and each style
node opts in by naming the step it belongs to.

```razor
<MorphSequence Direction="MorphSequenceDirection.Enter" Steps="@_intro">
    @* background extrudes first *@
    <MorphSurface Step="bg" Style="MorphStyle.Inset">@background</MorphSurface>

    @* then the header *@
    <MorphSurface Step="header" Style="MorphStyle.Raised">@title</MorphSurface>

    @* ...1s gap (declared in the timeline)... then the whole group, lightly scattered *@
    @foreach (var c in cards)
    {
        <MorphSurface Step="cards" Style="MorphStyle.Raised">@c.Title</MorphSurface>
    }

    @* no Step → keeps the default random-depth morph *@
    <MorphSurface>@footer</MorphSurface>
</MorphSequence>

@code {
    private static readonly MorphStep[] _intro =
    [
        new("bg"),                      // auto-chains from t=0
        new("header"),                  // auto-chains after bg's enter finishes
        MorphStep.Wait(1000),           // the explicit "wait a second"
        new("cards"),                   // a group; members scatter within the step via --rand
    ];
}
```

`Steps` is a typed `MorphStep[]`, not a string DSL — cleaner to build and to refactor
(the `Step("…")` shorthand in earlier sketches is illustrative only).

### Both timing models (decided: support both)

Each `MorphStep` resolves a **start offset** in ms. A step's start is computed two
ways, and an explicit offset always wins:

- **Auto-chain (default).** `start(n) = start(n-1) + hold(n-1)`, where `hold`
  defaults to the step's enter duration (so the next step begins as the previous
  one *finishes*). `MorphStep.Wait(ms)` inserts an extra gap.
- **Explicit offset (override).** `new("cards", at: 1500)` pins the start to
  1500ms regardless of what came before — for when you want exact control or
  overlap. Mixing is fine: most steps auto-chain, one pins an offset.

> **Where `hold` comes from.** v1: an optional `hold:` on the step, else a default
> cadence from `MorphOptions` (a new `SequenceStepMs`). Deriving `hold`
> automatically from the *resolved enter-dur of the step's member surfaces* would be
> nicer but needs a member→coordinator registration round-trip (see Risks); it's a
> refinement, not v1.

### Direction — override in, out, both, or both-as-reversal (decided)

`MorphSequence.Direction` scopes which phases the script controls; everything it
does **not** control falls back to the default formula:

| `Direction` | Enter delay source | Exit delay source |
|---|---|---|
| `Enter` (default) | the storyboard | default random-depth melt |
| `Exit` | default random-depth rise | the storyboard |
| `Both` | storyboard (enter timeline) | storyboard (separate exit timeline) |
| `Reverse` | storyboard | the **same** timeline played backward — last step out first |

`Reverse` computes each step's exit offset as
`totalDuration - (enterStart + hold)`, so the screen melts away in the reverse of
how it arrived, from one declared timeline. `Both` takes a second `ExitSteps`
timeline when enter and exit should differ.

---

## Architecture

### The coordinator (C#)

`MorphSequence` precomputes a `stepKey → offsetMs` map from the declared `Steps`
(forward) and, for `Reverse`, the mirrored map. It cascades a small immutable
coordinator down to the tagged shapes. No node registration is required — the
timeline is fully known from its declaration, and a shape only *reads* its step's
offset:

```csharp
public sealed class MorphTimeline
{
    private readonly IReadOnlyDictionary<string,int> _enter;   // "bg"->0, "header"->500, "cards"->1500
    private readonly IReadOnlyDictionary<string,int>? _exit;   // null unless Both/Reverse

    public int? EnterOffset(string step) => _enter.TryGetValue(step, out var v) ? v : null;
    public int? ExitOffset (string step) => _exit?.TryGetValue(step, out var v) == true ? v : null;
}
```

### The shape opt-in (C#)

`MorphShape` gains an optional `Step` and reads the cascaded timeline. When its step
is scripted it emits **scoped** delay vars; when not, it emits nothing and the
default formula stands:

```csharp
[CascadingParameter] private MorphTimeline? Timeline { get; set; }
[Parameter] public string? Step { get; set; }

private string StyleString
{
    get
    {
        var s = $"{Vars};--depth:{Depth};--rand:{_rand}";
        if (Step is not null && Timeline is { } t)
        {
            if (t.EnterOffset(Step) is { } e) s += $";--seq-enter:{e}ms";
            if (t.ExitOffset(Step)  is { } x) s += $";--seq-exit:{x}ms";
        }
        return s;
    }
}
```

`Step` threads through `MorphRaised` / `MorphInset` / `MorphCutout` / `MorphSurface`
as a plain pass-through parameter (mirrors the existing `Class` pass-through in
`MorphRaised.razor:4`).

### The one engine.css edit (the elegant part)

Instead of a marker class or branching, make the **default formula the fallback
value** of the scripted var. `engine.css:9-17` becomes:

```css
.morph-stage[data-phase="enter"] .morph-item,
.morph-stage[data-phase="rise"]  .morph-item {
    --morph-delay: var(--seq-enter,
        calc(var(--depth, 0) * var(--depth-step, 0ms) + var(--rand, 0) * var(--scatter, 0ms)));
}

.morph-stage[data-phase="exit"]   .morph-item,
.morph-stage[data-phase="flatten"] .morph-item {
    --morph-delay: var(--seq-exit,
        calc((var(--max-depth, 0) - var(--depth, 0)) * var(--depth-step, 0ms) + var(--rand, 0) * var(--scatter, 0ms)));
}
```

Untagged item → `--seq-enter` unset → the `var(...)` falls back to **exactly today's
formula**. Tagged item → its scripted offset wins. Default-is-morph is preserved
structurally, not by a code path that could drift.

### Group scatter (v2, not v1)

"This bunch of cards" all share one step start, which means a hard simultaneous pop.
The appealing fix is to reuse the engine's existing scatter vocabulary by emitting a
*calc* rather than an absolute offset:

```
--seq-enter: calc({stepStartMs}ms + var(--rand) * var(--scatter))   /* v2 */
```

Members would then land in their step's slot but spread organically by the style's
own `--scatter` — no per-member index, no registration.

**This is explicitly v2, not v1.** It makes the emitted value a `calc()` string
instead of a plain `{ms}`, which is a different `MorphTimeline` contract
(`EnterOffset` would return a string fragment, not an `int`). To avoid that
complexity and keep v1's timeline purely numeric, **v1 emits absolute offsets only**
(`--seq-enter:{ms}`); a group pops together unless the author hand-spaces members
with a raw per-node `Delay` (the Tier-3 lever, a sibling refinement). Add the
`--rand` scatter term only when group-pop is a real complaint. Note `--rand` is
generated once per `MorphShape` in `OnInitialized` (`MorphShape.razor:28`), so it is
stable across re-renders — the scatter term, when added, won't jitter on interrupt.

---

## Build phases (each: warning-free build + green tests + browser-verified + one commit)

### Phase 1 — timeline + direction model (pure C#, unit-tested)
`MorphStep` record (`Key`, optional `At`, optional `Hold`, `Wait` factory),
`MorphSequenceDirection` enum, and the offset solver that turns `MorphStep[]` +
direction into enter/exit maps (auto-chain, `Wait`, explicit `At`, `Reverse`
mirror). Add a new `MorphOptions.SequenceStepMs` (default ~500ms) as the auto-chain
`hold` fallback.
**Done when:** `ABox.Morph.Tests` cover auto-chain, gaps, explicit-offset override,
and reverse mirroring with exact ms expectations; `MorphOptions.SequenceStepMs`
exists and is the default `hold`; slnx builds warning-free.

### Phase 2 — `engine.css` fallback edit + per-style `--morph-delay` audit ✅ (built)
Rewrote the two `--morph-delay` rules to `var(--seq-*, <formula>)`. Audited every
style's stage rules for `animation-delay`: Raised/Inset already thread
`var(--morph-delay)` through both surface and content (`raised.css:34-66`,
`inset.css:34-66`) — they sequence for free. **Cutout did not** — its floor/ring
rules (`cutout.css`) had *no* `animation-delay`, so they gained
`animation-delay: var(--morph-delay)`.
**Correction to the original plan:** the content sub-rules could *not* be left
alone. Raised/Inset content already adds `var(--morph-delay)` to its delay
(`raised.css:65`); Cutout content derived its delay purely from `--enter-dur`, so
under a storyboard the content would have ignored the step offset and flashed in
before its own surface. The two Cutout content rules now base their delay on
`calc(var(--morph-delay) + …)`. All of these are no-ops in the default morph
(Cutout's `--morph-delay` is `0` — `DepthStep`/`ScatterMax` are 0), so unscripted
screens are byte-for-byte unchanged.
**Done when:** ✅ default is provably identical (every unscripted path resolves to
the original formula / a `+0ms` term), Morph builds warning-free, 34 tests green.
The "all three styles reschedule together under a hand-set `--seq-*`" check has no
emitter yet (nothing sets `--seq-*` until Phase 3), so it's verified by the Phase 4
browser probe once `MorphSequence` exists.

### Phase 3 — `MorphSequence` component + `Step` pass-through ✅ (built)
Built `Sequence/MorphSequence.razor` (resolves a `MorphTimeline` from
`Direction`/`Steps`/`ExitSteps` + `Options.SequenceStepMs` and cascades it; rebuilds
only on a reference change so the cascade is stable). Added `Step` to `MorphShape`
— it emits `--seq-enter` / `--seq-exit` (absolute ms) inline when its step is
scripted, nothing otherwise — and passed `Step` through
`MorphRaised`/`MorphInset`/`MorphCutout`/`MorphSurface`.
Group scatter (the `--rand * --scatter` term) stays deferred to v2 per the
"Group scatter" decision — v1 emits absolute offsets only.
**Done when:** ✅ slnx builds warning-free; 34 unit tests green; the `/sequence`
demo plays "bg → header → wait → cards" in order with the footer (untagged) still
morphing by depth.

### Phase 4 — direction coverage + demo + probe ✅ (built)
Added the `/sequence` demo page (toggle across `Enter` / `Exit` / `Both` /
`Reverse`, a Replay button driving a nested `MorphStage`) and a committed Playwright
probe (`tests/ABox.Morph.Browser/specs/morph-sequence.spec.mjs`). The probe reads
the inline `--seq-enter` / `--seq-exit` each tagged `.morph-item` resolves and
asserts the exact declared offsets per direction (`bg 0 → header 500 → cards 1800`,
the `Reverse`/`Both`/`Exit` mirrors), that the untagged footer carries neither var
(default morph), and that an Enter replay settles clean with no console errors —
**green in Chromium**.
**Verified:** ✅ all four directions resolve their declared offsets; untagged nodes
fall back; clean settle. The existing `morph-layout` functional probe still passes
(its *visual* snapshot is per-OS and only had a non-linux baseline — not a
regression; the `/layout` DOM is byte-identical since it passes no `Step`).
**Still open (v-next):** an explicit reduced-motion assertion in the probe
(`Options.ReducedMotion` short-circuits `RunPhaseAsync`, so the storyboard is
skipped like the default cascade — currently reasoned, not probe-asserted), and the
dev-time warnings for a `Step` with no timeline entry / a `MorphSequence` wrapped
around a `MorphLayout` (both currently silent no-ops by design).

---

## Risks / caveats (the honest part)

- **`hold` from member duration needs registration.** Auto-chaining "after the
  previous step *finishes*" wants each step's real animation length. v1 takes an
  explicit/`MorphOptions` default; deriving it from the resolved `EnterMs` of a
  step's member surfaces would require members to register their style with the
  coordinator (a round-trip that complicates the clean read-only model). Ship the
  simple cadence first; add member-derived holds only on a real need.
- **Mixed styles in one step.** If a step holds both a 500ms `Raised` and a 1100ms
  `Cutout`, "finishes" is ambiguous. Default `hold` (max, or the configured cadence)
  is a deliberate simplification — flag it; an author can pin `hold:` explicitly.
- **Long timelines extend the enter phase.** A 1s `Wait` means the screen isn't
  "settled" for >1s; the phase machine handles this (it awaits all animations) but
  `LoadTimeout`/interrupt UX should be sanity-checked against long storyboards.
- **`Reverse` needs a stable total duration.** The mirror is
  `total - (start + hold)`; if `hold` is a loose default, the reverse spacing
  inherits that looseness. Acceptable for v1; exact reversal wants exact holds.
- **Authoring/structure drift.** A `Step="cards"` with no matching timeline entry
  silently falls back to default morph (the `var()` fallback). That's forgiving but
  can hide a typo — consider a dev-time warning when a `Step` name has no timeline
  entry.
- **Cutout is not on the delay cascade today.** `cutout.css:103-117` has no
  `animation-delay` (it never staggered — `DepthStep:0/ScatterMax:0`). The
  storyboard needs Phase 2 to wire `animation-delay: var(--morph-delay)` onto its
  floor/ring rules, or scripted Cutouts animate immediately regardless of step.
- **`MorphSequence` around a `MorphLayout` is a silent no-op.** Layout rules read
  `var(--morph-delay, 0ms)` and there is no stage `data-phase` ancestor to turn a
  `--seq-*` var into `--morph-delay`, so the script is ignored. It's a non-goal, but
  silent — add a dev-time warning (or document loudly) rather than let it look broken.
- **Nested stages don't inherit cleanly.** A nested `MorphStage` provides its own
  `RootContext` but does **not** re-provide a `MorphTimeline`, so a child stage's
  `Step`-tagged shapes would read the *outer* screen's timeline (and usually miss,
  → default morph). `MorphSequence` should scope/reset the cascaded timeline at a
  stage boundary; cover this in Phase 4.

## Decisions taken (from review)

- **Support both timing models** — auto-chain is the default, explicit `At:` offsets
  override per step. (decided)
- **Direction is selectable** — `Enter` (default) / `Exit` / `Both` (two timelines) /
  `Reverse` (one timeline mirrored). Anything not scripted falls back to the default
  formula. (decided)
- **Default formula as the CSS `var()` fallback**, not a branch — preserves
  default-is-morph structurally and keeps the engine edit to two selectors.
- **No node registration in v1** — the timeline is fully declared; shapes only read.
  Group spread reuses the existing `--scatter`. Registration (for member-derived
  holds / per-member index) is a deferred refinement.
- **Sequence is for screens, not layout** — `MorphSequence` wraps
  `MorphStage`/`MorphRouteStage` content; `MorphLayout` keeps its own concurrent
  model.
```
