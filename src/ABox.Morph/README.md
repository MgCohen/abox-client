# Morph

A theme-agnostic Blazor WASM animation/transition library. One phase engine
(`exit → await load → enter`), two triggers on it (`MorphStage<TKey>` for in-page
swaps, `MorphRouteStage` for routes), and **one surface component** (`MorphSurface`)
that renders a **style token** — so callers never write animation or type a raw
style class.

Styles are organised **per material**, not as a shared axis: each material owns a
free-form namespace of its own style tokens (`Neu.Raised/Inset/Cutout`,
`Glass.Floaty/Tint/Well`). A token carries everything it needs — its material, cell
class, motion, and structure — so a style *implies* its material; there is no
`(material × style)` matrix to validate. (See
`docs/morph-per-material-styles-plan.md`.)

Layout mirrors that split:

```
Engine/    the phase machine (MorphStageBase + the two triggers), MorphShape,
           interop, options, the TransitionDefinition + Rect records
Surface/   the material-neutral render API: MorphStyle (+ MorphStructure) + MorphSurface
           (renders it) + MorphStyleScope (cascade) + aperture.css (the shared Aperture
           structure primitive: the iris floor/ring frame + open/close motion)
Material/  one folder per material, each a self-contained package following the SAME
           template (see below): MorphMaterial (the substrate enum) + Neu/ + Glass/
Layout/    MorphLayout — the rearrange engine (FLIP + per-item appearance), beside the phase one
Sequence/  MorphSequence + MorphTimeline — opt-in per-screen storyboard over the phase engine
wwwroot/   the generated morph.bundle.css (theme + engine + every style, concatenated)
```

Each material folder follows one template — `<Name>.cs` (the token namespace, a
`static partial class`) + `mat-<name>.css` (the Tier-2 role-token seam, plus any
motion shared across the material's cells) + one folder per style under `Styles/`.
A style folder holds `<Style>.cs` (its token + own `TransitionDefinition`),
`<style>.css` (its Tier-3 look) and `<style>.motion.css` (its keyframes +
`data-phase`/layout triggers + reduced-motion guard):

```
Material/Neu/     Neu.cs · mat-neu.css
  Styles/Raised/  Raised.cs · raised.css · raised.motion.css
  Styles/Inset/   Inset.cs  · inset.css  · inset.motion.css
  Styles/Cutout/  Cutout.cs · cutout.css              (skins the shared Aperture — no motion of its own)
Material/Glass/   Glass.cs · mat-glass.css (+ shared glass-in/out keyframes)
  Styles/Floaty/  Floaty.cs · floaty.css · floaty.motion.css
  Styles/Tint/    Tint.cs   · tint.css   · tint.motion.css
  Styles/Well/    Well.cs   · well.css                (skins the shared Aperture)
```

A style whose `Structure` is `Aperture` (Cutout, Well) skins the shared iris in
`Surface/aperture.css` and carries no motion file — it *uses* the Aperture primitive,
the way a flat style uses the plain `.morph-item` host.

## Setup

```csharp
builder.Services.AddMorph(o =>
{
    o.LoadTimeout = 10_000;   // async-gate budget (ms) before a load is treated as failed
    o.SwapDelay = 0;          // optional hold (ms) at the empty midpoint, between exit and enter
});   // nothing per-style to register — a style is a token, not a DI entry

var host = builder.Build();
await host.Services.DetectReducedMotionAsync();           // one matchMedia read; see "Reduced motion"
await host.RunAsync();
```

Reference the bundled CSS from `index.html` (no JS wiring needed):

```html
<link rel="stylesheet" href="_content/ABox.Morph/morph.bundle.css" />
```

The bundle is a build-time concatenation of every co-located `.css` source: the
theme (design tokens + the `@property --neu-lift` registration), the engine (stage
layout), and every style's cell + keyframes + `data-phase` rules. Swap the theme
tokens without touching the engine.

## Using a style

`MorphSurface` renders a **style token** onto a `.morph-item`; the call site is
uniform no matter how gnarly the style's internals are. Nest freely — each joins
the depth-staggered ripple:

```razor
<MorphSurface Style="@Neu.Raised" Class="card">
    <MorphSurface Style="@Neu.Inset" Class="inner">…</MorphSurface>
</MorphSurface>

<MorphSurface Style="@Neu.Cutout" Class="panel">…</MorphSurface>   @* a hole that opens from a point *@
<MorphSurface Style="@Glass.Floaty" Class="card">…</MorphSurface>  @* a frosted floating pane *@
```

The token is a plain value, so a *changeable* look is just a variable — no
`DynamicComponent`:

```razor
<MorphSurface Style="_style" Class="card">…</MorphSurface>   @* _style is a MorphStyle *@
```

`Class` is a **size/role modifier** (`card`, `tile`, `wide`) — never a `neu-*`
identity class, which the token owns. Each style brings its own motion (raised
rises from flat, glass frosts in, cut-out opens from a point); they are
independent, not poles of one transition.

### Theming a subtree — `MorphStyleScope`

To default a whole subtree to one style, cascade a token; a surface with no `Style`
inherits it, and any surface still overrides locally. Swap the token to re-skin the
subtree (e.g. flip a panel to glass):

```razor
<MorphStyleScope Default="@Glass.Floaty">
    <MorphSurface Class="card">…</MorphSurface>              @* renders glass-floaty *@
    <MorphSurface Style="@Glass.Well" Class="card">…</MorphSurface>   @* local override *@
</MorphStyleScope>
```

With no scope and no explicit `Style`, a surface falls back to the library default
(`Neu.Raised`).

## Adding a style

A style is a token plus a CSS cell — no engine code, no DI, no matrix:

1. **Token** — add a `MorphStyle` to the material's namespace (`Neu` / `Glass` — a
   `static partial class`) in its own `Material/<Mat>/Styles/<Style>/<Style>.cs`, carrying
   its material, name, cell class, its own `TransitionDefinition` (timing/easing; `Vars`
   emit generic `--enter-dur`/`--exit-dur`/`--scatter`/eases), and `MorphStructure.Aperture`
   if it needs the shared iris frame. A new material is a value on the `MorphMaterial` enum
   plus its own `Material/<Mat>/` folder.
2. **Cell CSS** — co-located in the same style folder: `<style>.css` (the look — the cell
   class `.<mat>-<x>`) and `<style>.motion.css` (its `@keyframes` + phase rules
   (`.morph-stage[data-phase="exit"|"enter"] .<mat>-<x> { animation: … var(--enter-dur) … }`)
   + a `prefers-reduced-motion` guard). An Aperture-based style skips the motion file — it
   reuses the shared iris in `Surface/aperture.css`. Cells are disjoint peers — never a
   compound override of another material's cell. The build bundles every `.css`.

That's it — `MorphSurface` reads the token; the gallery (`/styles` in the demo)
picks it up straight off the `Neu` / `Glass` namespaces.

**Timing is per-style, per-subtree.** Each token projects its own
`TransitionDefinition.Vars` onto the `.morph-item` `MorphSurface` renders, so
`var(--enter-dur)` resolves to *that style's* value even when a single stage mixes
raised + inset + cut-out + glass. The stage emits only `--max-depth`.

## How a phase completes

A phase ends when the animations it started have finished — and the engine waits
on the **actual scheduled set**, not a count or a timer:

```js
// morph.js — the only completion primitive
export function waitForAnimations(el) {
  return new Promise((resolve) => requestAnimationFrame(() => {
    const anims = el.getAnimations({ subtree: true })
      .filter((a) => a.effect?.getComputedTiming().iterations !== Infinity); // skip infinite
    resolve(Promise.all(anims.map((a) => a.finished)));
  }));
}
```

`MorphStageBase` awaits `Interop.WaitForAnimationsAsync(StageElement)` once per
phase (after the phase's render, via `OnAfterRenderAsync`). This is **correct by
construction** for any delay, gap, nesting, or count — a style just declares its
keyframes and the engine waits for exactly what runs. Consequences:

- **Styles never touch completion.** The cut-out's motion lives on inner
  `floor`/`ring` layers, not its `.morph-item`; the engine waits for those layers
  with no sentinel, count, or special-casing.
- **Interruption** cancels the in-flight animations, so `.finished` rejects with
  `AbortError` → `JSException`; the engine catches it and the `_phaseGen`
  generation check discards the superseded phase.
- **No silent hang.** An empty set resolves instantly (static phase, reduced
  motion), so there is no count to mismatch.

This is the library's only JS beyond `prefersReducedMotion` — JS is admitted only
for a browser primitive C#/CSS can't express ("this subtree's animations are
done"). All phase logic, dispatch, timing, and config stay in C#/CSS.

## Responsive behaviour — tokens → containers → `@container`

Morph is responsive at the system level, so pages composed from it need no responsive CSS of
their own (`docs/mobile-responsiveness-strategy.md` is the plan of record). Three rules:

1. **Values come from the theme's layout tokens** (`Theme/theme.css`): the `--morph-space-*`
   geometry scale for container padding/gap (with `--morph-radius-*` for corners), the fluid page frame (`--page-pad` / `--page-max` / `--page-gutter-y`),
   `--tap-min` for touch targets. Interactive controls get the tap floor automatically on coarse
   pointers (`Theme/controls.css`; opt out per control with `morph-control-dense`).
2. **Containers are queryable, atoms are not** (`Theme/containers.css` — the two-tier model).
   Panel (and so Card on top of it), `MorphLayout`'s item hosts, the grid host, the Aperture
   floor and the stage declare `container-type: inline-size`; mark any hand-rolled
   width-constrained box with `.morph-container` to join. A grid **track is not a slot** —
   `MorphGrid` wraps the grid in a `.morph-grid-host` (so the grid queries its own width) but
   doesn't wrap its cells; put a Panel/Card/`.morph-container` in the track when children must
   query cell width. Atoms (Button, Chip,
   Toggle, Slider, Avatar, Circle, Dial, Stat, Image) never join — inline-size containment
   would break their shrink-to-fit sizing.
3. **A component's narrow form is an `@container` rule in its own CSS — never a viewport
   `@media`.** A component must adapt when its *slot* is narrow, not just the screen: the same
   grid collapses inside a 300px pane on a desktop monitor (see `/components` in the demo).
   `MorphGrid` steps its columns down by its own width — capped mode holds *exactly up to* the
   authored count (≤900 caps 3, ≤640 caps 2, ≤420 stacks); `Fill` mode packs as many `Min`-wide
   cells as fit; `morph-grid-fixed` opts a grid of small atoms out entirely; `MorphHeader` stacks under 480px; `MorphDial` caps at its slot intrinsically (`min(size, 100%)` + `aspect-ratio` — works in a bare
   grid cell, no container needed). `MorphCard` is the
   reference for narrow *hygiene* — `min-width: 0`, `overflow-wrap: anywhere`, a wrapping foot —
   which most components should reach for before a query. `MorphSegmentedRow` is the canonical
   pick-one-of-many strip: a one-row scrolling rail instead of a wrapping pill soup;
   `MorphActionRow` is the canonical *command* row: surplus actions collapse into a
   native-popover ⋯ `MorphMenu` (JS-measured Priority+, `wwwroot/actionrow.js` — the one fit
   decision CSS can't make), and a `MorphHeader` hosting one holds a single line at every width
   (actions collapse first, then the text ellipsizes) instead of wrapping or stacking.

The guardrails run on two axes: the phone-viewport probe
(`tests/ABox.Morph.Browser/specs/mobile-viewport.spec.mjs`, 390×844 + touch — no horizontal
overflow, every interactive element at the tap floor, a narrow visual baseline per demo page),
and the convention itself as ArchTest rules (`tests/ArchTests` → `ResponsiveTests`: no viewport
`@media` outside the shells, size containment only in
`Theme/containers.css`, band edges pinned to 600/960) — so `dotnet test` enforces rules 2–3
mechanically.

## Reduced motion

Each style's CSS zeroes its animation under `prefers-reduced-motion: reduce`.
`DetectReducedMotionAsync` reads the media query once at startup and sets
`MorphOptions.ReducedMotion`, which makes the engine skip its await entirely. Call
it once after `Build()`. (Even without the short-circuit, `getAnimations` would
return an empty set and resolve instantly — the two agree.)

## Composing stages

`MorphStage<TKey>` takes `ChildContent` (the screen), `LoadingContent` (overlay
held during an async gate), and `ErrorContent` (a `RenderFragment<Exception>`
shown when a load times out):

```razor
<MorphStage Screen="_id" Load="LoadAsync">
    <ChildContent Context="id"><RunDetail Id="id" /></ChildContent>
    <LoadingContent><Spinner /></LoadingContent>
    <ErrorContent Context="ex"><div class="error">@ex.Message</div></ErrorContent>
</MorphStage>
```

For a genuinely new trigger (neither param-watch nor router), subclass
`MorphStageBase` and drive `RunPhaseAsync` / `TransitionAsync` yourself — the same
engine the two built-in triggers use.

## Rearranging content — `MorphLayout`

`MorphStage` *replaces* content (one screen out, hold, the next in). `MorphLayout`
*rearranges* it — a collection whose membership and order change, animated as one
coordinated transition: **survivors move** (FLIP geometry — translate, and scale when
they resize), **leavers melt out** and **enterers extrude in** (the same
`raise/inset/cutout-in/out` appearance, per item). This is the Framer-Motion split:
`MorphStage` ≈ `AnimatePresence`, `MorphLayout` ≈ `layout`. Both speak the same
appearance vocabulary and the same completion seam.

```razor
<MorphLayout Items="VisibleCards" ItemKey="@(c => c.Id)" Class="grid" Context="card">
    <MorphSurface Style="card.Style" Class="card">@card.Title</MorphSurface>
</MorphLayout>
```

You mutate `Items`; the component animates the delta. `Class` goes on the container so
**you own the track** (grid/flex) — `MorphLayout` wraps each item in a host that carries
its identity (`@key` + `data-morph-key`) and phase. The surface inside is an ordinary
`MorphSurface` / `.neu-*`; `MorphLayout` coordinates, it doesn't dictate appearance.

How it splits work: **C# orchestrates, JS only measures + plays geometry, appearance is
100% CSS.** On an `Items` change it measures FIRST (transform-inclusive, so an interrupt
redirects smoothly), renders the new layout with leavers pinned out of flow, then in
`OnAfterRender` plays the FLIP and awaits the *existing* `WaitForAnimationsAsync` seam —
which catches both the FLIP transforms and the CSS enter/exit keyframes in one await.
Generation supersession (the shared `PhaseCompletion` kernel) makes rapid changes
interrupt-safe. It **composes** that kernel rather than inheriting `MorphStageBase`
(whose depth/load/error semantics don't apply).

Tuning lives on `MorphOptions`: `LayoutMs` / `LayoutEase` set the survivor glide;
enter/leave appearance keeps each style's own `--enter-dur` / `--exit-dur`. There is no
depth stagger (a reflow is per-element, not a screen cascade). Reduced motion skips the
measure/play and just renders the new set.

> **Implementation note (vs. the design doc).** Two intentional refinements over
> `docs/morph/morph-layout-transition.md`: the per-item CSS is a *descendant* selector
> (`.morph-item-enter .neu-raised`) because the phase class sits on the host while the
> surface is its child; and z-index is owned entirely in C# (survivors are over-tiered as
> movers for the transition, cleared at settle) rather than stamped by JS — so Blazor owns
> z-index end to end and nothing leaks. Verified 10/10 by a headless probe (concurrent
> move/enter/leave, scale path, exact settle, 7-interrupt stress, no leaks/console errors).

## Sequencing a screen — `MorphSequence`

`MorphStage` and `MorphLayout` choreograph *automatically* (the depth-staggered ripple,
per-element FLIP). `MorphSequence` is the **opt-in override**: on one screen you script
the order — *background first, then the header, a beat, then the cards* — while anything
you don't tag keeps the default morph. It rides the engine's existing per-item delay
(`--morph-delay`), so it adds no new appearance, JS, or phase logic.

Wrap it **inside** a `MorphStage` / `MorphRouteStage` (the host that drives the
enter/exit phases — see *Composing stages*), around the content you want to order, and
tag each surface with the step it belongs to:

```razor
<button @onclick="Replay">Replay</button>

<MorphStage Screen="_screen">
    <ChildContent Context="screen">
        <MorphSequence Steps="@Intro">
            <MorphSurface Step="bg"     Style="@Neu.Inset">@background</MorphSurface>
            <MorphSurface Step="header" Style="@Neu.Raised">@title</MorphSurface>

            @foreach (var c in cards)   @* a group: all share one step, so they enter together *@
            {
                <MorphSurface Step="cards" Style="@Neu.Raised">@c.Title</MorphSurface>
            }

            <MorphSurface>@footer</MorphSurface>   @* no Step → default depth morph *@
        </MorphSequence>
    </ChildContent>
</MorphStage>

@code {
    int _screen;
    void Replay() => _screen++;   // changing Screen re-runs the stage (exit → enter) so the storyboard plays

    static readonly MorphStep[] Intro =
    [
        new("bg"),              // starts at 0
        new("header"),          // auto-chains after bg
        MorphStep.Wait(800),    // a beat
        new("cards"),           // then the group
    ];
}
```

**Playing the storyboard.** A sequence runs *during a stage transition*, not on first
paint — it fires on the enter/exit phase, i.e. when `MorphStage.Screen` changes (bump
`_screen`) or a `MorphRouteStage` navigates. Drop it into a page with a static `Screen`
and you'll see the settled screen with nothing to play; change `Screen` to replay it.

`Step` lives on `MorphSurface`. A surface with no `Step`, or a name the timeline
doesn't carry, falls back to the default morph — so scripted and unscripted items mix
freely on one screen.

### Timing — auto-chain, waits, explicit offsets

Each step auto-chains off the previous one; `MorphStep.Wait(ms)` inserts a gap. The hold
between steps defaults to `MorphOptions.SequenceStepMs` (`500`ms — roughly one style's
enter duration, so a step reads as following the one before it). `hold` is measured from
when a step *starts*, not when its animation ends; override it per step, or pin an
absolute start:

```csharp
new("header", hold: 300)   // the NEXT step starts 300ms after this one begins
new("cards",  at: 1500)    // pin this step to 1500ms regardless of the chain
```

### Direction — which side you script

`Direction` chooses the phase(s) the storyboard controls; the rest keep the default morph:

| `Direction`         | Enter        | Exit                                              |
|---------------------|--------------|---------------------------------------------------|
| `Enter` *(default)* | storyboard   | default melt                                      |
| `Exit`              | default rise | storyboard (`Steps` describe the exit order)      |
| `Both`              | `Steps`      | a second `ExitSteps` timeline                     |
| `Reverse`           | `Steps`      | the same timeline mirrored (last in → first out)  |

```razor
<MorphSequence Direction="MorphSequenceDirection.Reverse" Steps="@Intro">…</MorphSequence>
```

Notes: a group (many surfaces sharing one `Step`) enters as a single beat — v1 has no
intra-group scatter. `MorphSequence` schedules a screen's enter/exit phases, so it belongs
to `MorphStage` / `MorphRouteStage`, **not** `MorphLayout` (a reflow has no enter/exit
phase to schedule — there it's a silent no-op). The `/sequence` page in `ABox.Morph.Demo`
is a live example; full design + rationale in
`docs/morph/morph-sequence-storyboard.md`.
