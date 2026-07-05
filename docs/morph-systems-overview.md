# Morph — Systems Overview

A capstone inventory of every system built into the **ABox.Morph** library, swept from the
source. Morph is a theme-agnostic Blazor animation/transition library (an RCL): one phase
engine, a set of visual styles, a token-driven look, and the infrastructure that ties them to
the consuming heads. The matrix at the end (§7) summarizes all of it at a glance.

Scope note: this lists what is **built today** — which now includes the *material axis* (material as
a first-class, multi-valued dimension: Neumorphic + Glass; proposal phases 1–3 + step 4). The only
material-axis item still unbuilt is the optional per-material timing override, called out in §8.

## 0. A note on *kinds*

An honest inventory has to admit that not everything below is the same *kind* of thing, even
though all of it is real, shipping code. Flattening a one-line decoupling element and the whole
phase machine into a single "system" label is what made earlier drafts of this doc feel lumpy.
So each entry is tagged with one of:

- **System** — a self-contained unit with its own responsibility, types, and boundary.
- **Seam** — a decoupling *contract*: small in code, load-bearing in architecture.
- **Primitive** — a shared, lower-level building block owned by no single system.
- **Policy** — a cross-cutting concern threaded *through* other systems.
- **Material** — the *look*: a cross-cutting bundle of tokens + styles + animation vocabulary.
- **Catalog** — a collection of like things (the component set).
- **Context** — topology/deployment shape, not a thing *inside* Morph.

The §7 matrix carries this in a **Kind** column next to **Layer** (where-in-the-stack), so the
two axes stay separate.

## 1. The layer stack

Each layer depends only on the ones below it; the engine never reads the layers above it, which
is why styles/materials/themes are swappable without touching motion.

```
 context   │ Heads (Web / MAUI) — thin hosts, own DI + host page
           ├──────────────────────────────────────────────────────────
 catalog   │ Component primitives — MorphButton / Card / Chip / …
           ├──────────────────────────────────────────────────────────
 system    │ Surface styles — MorphSurface → Neu.Raised/Inset/Cutout · Glass.Floaty/Tint/Well
 seam      │ MorphShape + morph-key identity — the universal .morph-item host
           ├──────────────────────────────────────────────────────────
 system    │ Animation engine — phase machine (exit → load → enter)
 primitive │   └ completion / generation kernel  (the engine's heartbeat)
 system    │   └ motion modes: FLIP layout · sequence / storyboard
 system    │ Transition definitions — per-style timing → CSS vars
           ├──────────────────────────────────────────────────────────
 system    │ Theme / dark mode — data-theme token swap
 system    │ Design tokens — semantic CSS custom properties
           └──────────────────────────────────────────────────────────

 cross-cutting over the stack:
   material │ Neumorphic — the one (implicit) look today: shadow tokens + styles + --neu-lift animation
   policy   │ reduced motion — startup detection + per-style CSS guards
   infra    │ JS interop · CSS bundle · DI / options
```

## 2. Styling & theming layer

**1. Design-token system** — *(System)* — `Theme/theme.css`.
Semantic CSS custom properties as the single styling vocabulary: palette (`--bg`, `--surface`,
`--text`, `--text-muted`, `--accent`, `--on-accent`, status colors), the neumorphic shadow pair
with lazy indirection (`--surface-shadow-dark/light` → `--shadow-dark/light`), composite control
bevels (`--morph-shadow-raised/-raised-sm/-inset/-inset-accent`), cut-out tokens
(`--cutout-bg`, `--cutout-shade`), `--morph-disabled-opacity`, and the `@property --neu-lift`
registration. *Extension point:* every style/component consumes these; new styles add their own.
*Status:* the material tier now exists — `.mat-neu` / `.mat-glass` bind the role token
`--surface-fill` (`Material/Neu/mat-neu.css` + `Material/Glass/mat-glass.css`). Relocating the rest of the neumorphic-specific depth
tokens out of `:root` into `.mat-neu` is the remaining migration step (proposal §11 step 4).

**2. Theming / dark-mode system** — *(System)* — `Theme/theme.dark.css` + `ABox.Client.Ui/Core/Theme/ThemeService.cs`.
Dark mode by **token-value swap only** under `:root[data-theme="dark"]` (no per-component dark
CSS), a `color-scheme` opt-out to stop mobile UA auto-darkening, and — in the consuming client —
`ThemeMode {Light, Dark, System}`, `prefers-color-scheme` follow, `localStorage` persistence,
and a pre-paint anti-flash script. The library ships the tokens; the app owns the toggle.

**3. Material axis** — *(Material — first-class, two materials)* — `Material/MorphMaterial.cs`
(enum) + one folder per material, each a self-contained package: `Material/Neu/` (`Neu.cs` token
namespace + `mat-neu.css` role seam + `raised/inset/cutout.css` cells) and `Material/Glass/`
(`Glass.cs` + `mat-glass.css` + `floaty/tint/well.css`); the material-neutral cut-out structure the
cutout cells skin lives in `Surface/aperture.css`. Materials are organised as a **tree, not a matrix**
(`docs/morph-per-material-styles-plan.md`): each material owns a free-form namespace of its own
styles (`Neu.Raised/Inset/Cutout`, `Glass.Floaty/Tint/Well`), so a style *implies* its material —
there is no shared style enum and no `(material × style)` catalog to validate (illegal pairs are
unrepresentable, not runtime-checked). A `MorphSurface` renders a style token; a `MorphStyleScope`
cascades a default token to re-theme a subtree. Each cell is a **decoupled peer** — `.neu-raised`
and `.glass-floaty` are disjoint classes, no compound overrides. The one shared layer is the
material-neutral **Aperture** structure primitive (`Surface/aperture.css`) — its iris motion lives on
a neutral `.morph-aperture` class, opted into by `Neu.Cutout` and `Glass.Well`, each re-skinning only the floor/ring.

**18. Responsive system** — *(System)* — `Theme/theme.css` (layout tokens) + `Theme/controls.css`
(touch floor) + `Theme/containers.css` (container vocabulary) + per-component `@container` rules.
Three layers, cheapest first (`docs/mobile-responsiveness-strategy.md`): **layout tokens**
(the `--morph-space-*` geometry scale, the fluid `--page-*` frame, `--tap-min`, fluid
header/stat type); the **two-tier
container model** — containers (Panel, Card, item hosts, the grid host, Aperture floor, the named
`stage`; opt-in `.morph-container`) are `inline-size` query containers owning spacing / context /
queryability for their children, atoms never are; and **narrow forms as `@container` rules in
each component's own CSS** (Grid step-down + `morph-grid-fixed` opt-out, Header stack ≤480,
Stat tighten ≤220, Dial intrinsic `min(size, 100%)` cap, SegmentedRow's scroll-state edge fades) — never viewport
`@media`, which stays legal only in the app shells. The consuming client adds one structural
escape hatch (`ABox.Client.Ui/Core/Viewport/ViewportProvider` cascading `ViewportBand` at the
same 600/960 edges) for markup swaps CSS can't express. *Guardrail:* the phone-viewport probe
(`tests/ABox.Morph.Browser/specs/mobile-viewport.spec.mjs`).

## 3. Surface & component layer

**4. Surface-style system** — *(System)* — `Surface/MorphStyle.cs` + `Surface/MorphSurface.razor` + per-material cells (`Material/Neu/*`, `Material/Glass/*`, `Surface/aperture.css`).
`MorphStyle` is now a per-material **record token**, not a shared enum — each material owns a
namespace of its own tokens (`Neu.Raised/Inset/Cutout`, `Glass.Floaty/Tint/Well`), and a token
carries its material, cell class, and motion. There is **no per-style component** — the style-named
wrappers folded into the single `MorphSurface`, which stamps the token's classes/vars onto the host.
Styles are peers — raised/inset/cutout are *not* an elevation sub-axis; each brings its own motion.
*Status:* the material axis pairs each token with a **material** (#3), stamping the per-(material,
style) **cell** class. There is **no catalog and no validation** — a style *implies* its material, so
illegal `(material, style)` pairs are unrepresentable (you can only name a token that exists) rather
than runtime-checked.

**5. MorphShape — the universal host** — *(Seam)* — `Engine/MorphShape.razor`.
The one element every style renders: `<div class="morph-item …">`. Carries transition `Vars`
(inline CSS vars), the storyboard `Step`, `--depth`/`--rand`, and cascades the child stage
context. This is **seam #1 of the plan**: because the FLIP engine and phase machine only ever see
`.morph-item`, any new style or material drops in here untouched. Small in code, central in
architecture.

**6. Morph-key identity contract** — *(Seam)* — `[data-morph-key]` across `MorphShape`,
`MorphLayout`, and the phase engine.
The cross-system glue that lets three systems agree on *which element is which* across a
transition: FLIP survivors are matched FIRST↔LAST by key, the phase engine tracks entering/leaving
by key, and sequence steps attach to keyed hosts. It isn't a "system" with a file of its own — it's
a *contract* every motion system honors. Calling it out makes explicit why FLIP, phase, and
sequence compose cleanly instead of each inventing its own identity scheme.

**7. Component primitives** — *(Catalog — 14 controls)* — `Components/*` + `Theme/controls.css`.
The actual UI controls built on the surface system: `MorphButton` (+`MorphButtonVariant`),
`MorphCard`, `MorphChip`, `MorphAvatar`, `MorphCircle`, `MorphDial`, `MorphGrid` (the lone
responsive primitive), `MorphHeader`, `MorphImage`, `MorphPanel`, `MorphSlider`, `MorphStat`,
`MorphToggle`. Templated slots (`RenderFragment`), `EventCallback`/`@bind`, shared `.morph-control`
bevel vocabulary. (A catalog of 13 like things, not one monolithic system.)

## 4. Animation & transition layer

This is the layer most prone to altitude confusion, so it's split by kind: a **core engine** with
its **heartbeat primitive**, two opt-in **motion modes** built on top, the **timing data** they
consume, and a cross-cutting **policy**.

### Core engine

**8. Phase engine (stage transitions)** — *(System)* — `Engine/MorphStageBase.cs`, `MorphStage.razor`, `MorphRouteStage.razor`, `MorphPhase.cs`.
The core `exit → await load → enter` state machine (`MorphPhase {Idle, Exiting, Closing,
Pre, Entering, Opening}`), with two triggers on it: `MorphStage<TKey>` (param-watch, in-page
swaps) and `MorphRouteStage` (router navigation). Includes async load gating, timeout +
`ErrorContent`, and a depth-staggered ripple. *Hardened this PR:* `IDisposable` + cancellation
of in-flight awaits.

**9. Completion / generation kernel** — *(Primitive — shared)* — `Engine/PhaseCompletion.cs` + the `waitForAnimations` seam.
The interrupt-safety heartbeat under the engine: a `TaskCompletionSource` + generation counter so
a superseding transition discards stale continuations. It waits on the *actual scheduled animation
set* (`getAnimations({subtree:true})`), not a count/timer — correct for any delay/nesting/count.
Owned by neither the phase engine nor FLIP — **shared by both**, which is why it's named as its own
primitive rather than folded into either. *Plan-enabler:* because it's animation-agnostic, a Glass
material that animates opacity/blur instead of `--neu-lift` settles correctly for free.

### Motion modes (opt-in, built on the core)

**10. FLIP layout / rearrange system** — *(System)* — `Layout/MorphLayout.razor(.cs)` + `Layout/LayoutPlan.cs`.
Animates a *collection* whose membership/order changes: survivors FLIP (translate + scale),
leavers exit, newcomers enter (each material renders its own way — neu melts/extrudes, glass
fades) — one coordinated transition. C# orchestrates, JS measures
FIRST/LAST + plays geometry, appearance is CSS. Pure `LayoutPlan` planner (unit-tested). z-index
owned in C#. *Hardened this PR:* `IDisposable` + cancellation.

**11. Sequence / storyboard system** — *(System)* — `Sequence/MorphSequence.razor` + `MorphTimeline.cs` + `MorphStep.cs` + `MorphSequenceDirection.cs`.
The opt-in **per-screen override** of enter/exit *order/cadence*: tag surfaces with `Step="…"`,
cascade a `MorphTimeline` that emits `--seq-enter/--seq-exit` (replacing the default depth-delay).
Auto-chain / `Wait` / absolute `at`; `Direction {Enter, Exit, Both, Reverse}`. Overrides
*choreography* only — material/style/timing-def stay independent. (Distinct from the proposed
per-screen *`TransitionDefinition`* override in §8, which would retempo, not reorder.)

### Timing data

**12. Transition-definition system** — *(System)* — `Engine/TransitionDefinition.cs`.
Per-style timing/choreography as a record (`ExitMs`, `EnterMs`, `DepthStep`, `ScatterMax`,
`ContentLead/Trail`, eases), carried directly on each `MorphStyle` token and projected onto the host
as CSS vars (`--enter-dur`, `--exit-ease`, …). So a mixed stage runs each style at its own tempo.
There is no transition registry or name-based lookup — a token owns its motion, so per-material tempo
is just a per-token value (e.g. `Glass.Floaty` enters slower than `Neu.Raised`).

### Cross-cutting policy

**13. Reduced-motion policy** — *(Policy)* — `ServiceProviderExtensions.DetectReducedMotionAsync` + `MorphOptions.ReducedMotion` + per-style `@media` guards.
Not a standalone system — a *policy* implemented in two places that agree: one `matchMedia` read at
startup sets `ReducedMotion`, which makes the engine skip its await entirely; each style's CSS also
zeroes its animation under `prefers-reduced-motion: reduce`. Belt-and-suspenders. A genuine
differentiator vs. off-the-shelf Blazor anim libs — surfaced here despite its small footprint
because accessibility deserves the visibility.

## 5. Platform & infrastructure

**14. JS interop layer** — *(System)* — `Engine/MorphInterop.cs` + `wwwroot/morph.js`.
The only JS, admitted only for browser primitives C#/CSS can't express: `prefersReducedMotion`,
`waitForAnimations`, `measureRects`, `playFlip`. Async `IJSObjectReference` module; C# owns the
dance, JS measures + plays geometry only (never reparents Blazor-owned DOM). *Hardened this PR:*
`JSDisconnectedException`-guarded disposal.

**15. CSS build/bundle system** — *(System)* — `ABox.Morph.csproj` (`ConcatMorphCss`/`BundleMorphCss` target).
A deliberate **global concat bundle**: an MSBuild task globs `**/*.css` → one
`wwwroot/morph.bundle.css` static web asset (`_content/ABox.Morph/…`). Chosen over Blazor CSS
isolation because the neumorphic token cascade must cross component boundaries. New `.css` ships
automatically.

**16. DI / registration + options** — *(System)* — `ServiceCollectionExtensions.cs` + `Engine/MorphOptions.cs`.
`AddMorph(configure)` registers the engine + options; there are no per-style registrations (styles
are tokens, not services). It registers `MorphInterop` (scoped) and the `MorphOptions` singleton (built from the registered
`TransitionDefinition`s). Options: `LoadTimeout`, `SwapDelay`, `ReducedMotion`, `LayoutMs`,
`LayoutEase`, `SequenceStepMs`.

## 6. Context (topology, not a system)

**17. Multi-head RCL architecture** — *(Context)* — `ABox.Morph` → `ABox.Client.Ui` → heads (`ABox.Client.Web`, `ABox.Client.Maui`).
How the libraries relate, not a thing inside Morph: host-agnostic RCLs (no MAUI dependency in the
UI libs), one-directional acyclic dependency flow, `_content/{assembly}` asset convention, heads
own their DI. Listed for completeness and because it constrains everything above; flagged as
*context* so it isn't read as a peer of "design tokens." Verified in the implementation audit.

## 7. Systems matrix

Sorted by kind, then layer. **Kind** = what sort of thing it is (§0); **Layer** = where in the
stack (§1).

| # | System | Kind | Layer | What it does | Key types / files | Status |
|---|--------|------|-------|--------------|-------------------|--------|
| 1 | Design tokens | System | Token | Semantic CSS custom properties — the styling vocabulary | `Theme/theme.css` | Built |
| 2 | Theming / dark mode | System | Theme | Token-value-swap dark mode + OS-follow/persist (client) | `theme.dark.css`, `Core/Theme/ThemeService.cs` | Built |
| 4 | Surface styles | System | Style | Per-material record tokens (Neu.*, Glass.*) → one MorphSurface | `MorphStyle.cs`, `MorphSurface.razor`, `Material/Neu/*`, `Material/Glass/*` | Built · plan-target |
| 8 | Phase engine | System | Engine (core) | `exit → load → enter` machine + 2 triggers | `MorphStageBase.cs`, `MorphStage`, `MorphRouteStage`, `MorphPhase.cs` | Built · hardened |
| 10 | FLIP layout | System | Engine (motion mode) | Rearrange a collection (survivors FLIP, leavers/enterers) | `Layout/MorphLayout`, `LayoutPlan.cs` | Built · hardened |
| 11 | Sequence / storyboard | System | Engine (motion mode) | Per-screen opt-in enter/exit **order/cadence** override | `Sequence/MorphSequence`, `MorphTimeline`, `MorphStep` | Built |
| 12 | Transition definitions | System | Engine (timing data) | Per-style timing + choreography (depth-step, scatter, lead/trail) → CSS vars | `TransitionDefinition.cs`, `MorphOptions.cs` | Built |
| 14 | JS interop | System | Infra | `measure`/`play`/`waitForAnimations`/`prefersReducedMotion` | `MorphInterop.cs`, `wwwroot/morph.js` | Built · hardened |
| 15 | CSS bundle | System | Infra | Global concat → one static-web-asset stylesheet | `ABox.Morph.csproj` (`BundleMorphCss`) | Built |
| 16 | DI / options | System | Infra | `AddMorph` composition + `MorphOptions` config | `ServiceCollectionExtensions.cs`, `MorphOptions.cs` | Built |
| 18 | Responsive system | System | Token→Components (cross-layer) | Layout tokens + container vocabulary + per-component `@container` narrow forms; ViewportBand escape hatch in the client | `theme.css`, `containers.css`, `controls.css`, per-component CSS, `Core/Viewport/*` | Built |
| 3 | Neumorphic material | Material | (cross-cutting) | The one implicit look today: shadow tokens + styles + `--neu-lift` animation | `theme.css`, `Material/Neu/*`, `raised.css` | Built · implicit |
| 5 | MorphShape host | Seam | Style↔Engine | The universal `.morph-item` host; identity + `Vars` + context | `Engine/MorphShape.razor` | Built |
| 6 | Morph-key identity | Seam | Style↔Engine | Cross-system "which element is which" contract across transitions | `[data-morph-key]` (MorphShape/MorphLayout/engine) | Built |
| 9 | Completion / generation kernel | Primitive | Engine | Interrupt-safe wait on the real animation set (shared by engine + FLIP) | `Engine/PhaseCompletion.cs`, `morph.js` | Built |
| 13 | Reduced motion | Policy | (cross-cutting) | Startup `matchMedia` + per-style `@media` zeroing | `ServiceProviderExtensions.cs`, per-style CSS | Built |
| 7 | Component primitives | Catalog | Components | 14 UI controls (Button/Card/Chip/Grid/SegmentedRow/…) | `Components/*`, `controls.css` | Built |
| 17 | Multi-head RCL | Context | Infra | Host-agnostic RCLs, one-directional deps, `_content` assets | `ABox.Morph` → `ABox.Client.Ui` → heads | Built |

*Status legend:* **Built** = shipped; **hardened** = received a correctness fix in the current PR
(interop dispose guard, disposal cancellation); **plan-target** = the designated refactor point for
§8; **implicit** = real and shipping, but not yet named/factored as its own unit.

## 8. The per-material style token tree — shipped, plus remaining edges

The per-material style token model is **fully implemented** (`docs/morph-per-material-styles-plan.md`): the
material axis, the per-material token tree (each material owning its own style tokens), and per-material
timing all shipped. What remains
below is one *by-design limitation* and a couple of *unbuilt future extensions* — nothing required.
In short:

- **Material axis** *(SHIPPED — proposal phases 1–3 + step 4; see §2.3 system #3)* — the implicit
  Neumorphic material (#3) is now a first-class dimension separate from style: the visual language
  (Neumorphic, Glass) is chosen independently of the concrete style (neu's Raised/Inset/Cutout,
  glass's Floaty/Tint/Well — which stay peers, *not* an elevation sub-axis). Each material owns its
  **style vocabulary** (its own free-form token set — no shared style enum), **token vocabulary** (a
  material token tier between Theme and Style), and **appearance animation** (its own
  enter/exit keyframes — neu animates `--neu-lift`; glass animates opacity + `backdrop-filter` blur). The
  unit of implementation is the **per-material style cell** (`.neu-raised`, `.glass-floaty` — disjoint
  peers); cutout's aperture motion is shared material-neutral structure on `.morph-aperture`.
- **Per-material timing** *(per-material styles model)* — a style carries its own
  `TransitionDefinition`, so a material's tempo is simply what its tokens declare (e.g. `Glass.Floaty`
  enters slower with a calmer ease than `Neu.Raised`). The earlier `AddMaterialTransition` /
  `Resolve(material, style)` override mechanism was removed when styles became self-contained tokens
  (`docs/morph-per-material-styles-plan.md`). (Relates to system #12.)
- **Cross-material morph limitation** *(known, by design)* — a single transition can't cross-fade
  one material's appearance into another's; switching material is a hard swap, not a morph.
- **Per-screen `TransitionDefinition` override** *(design only)* — swap a style's *tempo* for one
  screen (vs. `MorphSequence` #11, which only reorders). Slots in as one more resolution source
  for the transition def.
- **Shared responsive system** *(open — `docs/morph-implementation-audit.md` §8)* — layout/breakpoint
  tokens + a `MorphSegmented` primitive; today only `MorphGrid` (#7) is responsive.
