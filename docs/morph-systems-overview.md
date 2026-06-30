# Morph — Systems Overview

A capstone inventory of every system built into the **ABox.Morph** library, swept from the
source. Morph is a theme-agnostic Blazor animation/transition library (an RCL): one phase
engine, a set of visual styles, a token-driven look, and the infrastructure that ties them to
the consuming heads. The matrix at the end (§6) summarizes all of it at a glance.

Scope note: this lists what is **built today**. The proposed (not-yet-built) *material* axis is
called out separately in §7 so the inventory stays honest.

## 1. The layer stack

Each layer depends only on the ones below it; the engine never reads the layers above it, which
is why styles/themes are swappable without touching motion.

```
┌─ Heads (Web / MAUI)  ── thin hosts, own DI + host page                     (infra)
├─ Component primitives ── MorphButton/Card/Chip/… , controls.css            (components)
├─ Surface styles      ── MorphSurface → Raised / Inset / Cutout             (style)
├─ MorphShape          ── the universal .morph-item host (identity + Vars)   (style↔engine seam)
├─ Animation engine    ── phase machine · FLIP layout · sequence · kernel    (engine)
├─ Theme / dark mode   ── data-theme token swap                             (theme)
└─ Design tokens       ── semantic CSS custom properties                    (token)
        (cross-cutting: JS interop · reduced motion · CSS bundle · DI/options)
```

## 2. Styling & theming layer

**1. Design-token system** — `Theme/theme.css`.
Semantic CSS custom properties as the single styling vocabulary: palette (`--bg`, `--surface`,
`--text`, `--text-muted`, `--accent`, `--on-accent`, status colors), the neumorphic shadow pair
with lazy indirection (`--surface-shadow-dark/light` → `--shadow-dark/light`), composite control
bevels (`--morph-shadow-raised/-raised-sm/-inset/-inset-accent`), cut-out tokens
(`--cutout-bg`, `--cutout-shade`), `--morph-disabled-opacity`, and the `@property --lift`
registration. *Extension point:* every style/component consumes these; new styles add their own.

**2. Theming / dark-mode system** — `Theme/theme.dark.css` + `ABox.Client.Ui/Core/Theme/ThemeService.cs`.
Dark mode by **token-value swap only** under `:root[data-theme="dark"]` (no per-component dark
CSS), a `color-scheme` opt-out to stop mobile UA auto-darkening, and — in the consuming client —
`ThemeMode {Light, Dark, System}`, `prefers-color-scheme` follow, `localStorage` persistence,
and a pre-paint anti-flash script. The library ships the tokens; the app owns the toggle.

## 3. Surface & component layer

**3. Surface-style system** — `Surface/MorphStyle.cs` + `Surface/MorphSurface.razor` + `Styles/*`.
A closed `MorphStyle {Raised, Inset, Cutout}` enum with compile-checked dispatch to one
component per style. Each style is a self-contained folder: `Morph<X>.razor` (+ scaffold DOM like
Cutout's floor/ring) + `<x>.css` (look + keyframes + phase rules) + `<X>Style.cs` (its
`TransitionDefinition` + `Add<X>()`). Styles are peers; each brings its own motion.

**4. MorphShape — the universal host** — `Engine/MorphShape.razor`.
The one element every style renders: `<div class="morph-item …">`. Carries transition `Vars`
(inline CSS vars), the storyboard `Step`, `--depth`/`--rand`, and cascades the child stage
context. This is the seam that lets the engine stay style-blind (it only ever sees `.morph-item`).

**5. Component primitives** — `Components/*` + `Theme/controls.css`.
The actual UI controls built on the surface system: `MorphButton` (+`MorphButtonVariant`),
`MorphCard`, `MorphChip`, `MorphAvatar`, `MorphCircle`, `MorphDial`, `MorphGrid` (the lone
responsive primitive), `MorphHeader`, `MorphImage`, `MorphPanel`, `MorphSlider`, `MorphStat`,
`MorphToggle`. Templated slots (`RenderFragment`), `EventCallback`/`@bind`, shared `.morph-control`
bevel vocabulary.

## 4. Animation & transition layer

**6. Phase engine (stage transitions)** — `Engine/MorphStageBase.cs`, `MorphStage.razor`, `MorphRouteStage.razor`, `MorphPhase.cs`.
The core `exit → await load → enter` state machine (`MorphPhase {Idle, Exiting, Flattening,
Pre, Entering, Rising}`), with two triggers on it: `MorphStage<TKey>` (param-watch, in-page
swaps) and `MorphRouteStage` (router navigation). Includes async load gating, timeout +
`ErrorContent`, and a depth-staggered ripple. *Hardened this PR:* `IDisposable` + cancellation
of in-flight awaits.

**7. Transition-definition system** — `Engine/TransitionDefinition.cs` + `Engine/MorphOptions.cs`.
Per-style timing/choreography as a record (`ExitMs`, `EnterMs`, `DepthStep`, `ScatterMax`,
`ContentLead/Trail`, eases), registered via DI (`AddTransition`) and resolved by name
(`Options.Resolve(<X>Style.Name)`), then projected onto the host as CSS vars
(`--enter-dur`, `--exit-ease`, …). So a mixed stage runs each style at its own tempo.

**8. FLIP layout / rearrange system** — `Layout/MorphLayout.razor(.cs)` + `Layout/LayoutPlan.cs`.
Animates a *collection* whose membership/order changes: survivors FLIP (translate + scale),
leavers melt, enterers extrude — one coordinated transition. C# orchestrates, JS measures
FIRST/LAST + plays geometry, appearance is CSS. Pure `LayoutPlan` planner (unit-tested). z-index
owned in C#. *Hardened this PR:* `IDisposable` + cancellation.

**9. Sequence / storyboard system** — `Sequence/MorphSequence.razor` + `MorphTimeline.cs` + `MorphStep.cs` + `MorphSequenceDirection.cs`.
The opt-in **per-screen override** of enter/exit *order*: tag surfaces with `Step="…"`, cascade
a `MorphTimeline` that emits `--seq-enter/--seq-exit` (replacing the default depth-delay).
Auto-chain / `Wait` / absolute `at`; `Direction {Enter, Exit, Both, Reverse}`. Overrides
choreography only — material/style/timing-def stay independent.

**10. Completion / generation kernel** — `Engine/PhaseCompletion.cs` + the `waitForAnimations` seam.
The interrupt-safety primitive: a `TaskCompletionSource` + generation counter so a superseding
transition discards stale continuations. The engine waits on the *actual scheduled animation
set* (`getAnimations({subtree:true})`), not a count/timer — correct for any delay/nesting/count.
Shared by both the phase engine and `MorphLayout`.

**11. Reduced-motion system** — `ServiceProviderExtensions.DetectReducedMotionAsync` + `MorphOptions.ReducedMotion` + per-style `@media` guards.
One `matchMedia` read at startup sets `ReducedMotion`, which makes the engine skip its await
entirely; each style's CSS also zeroes its animation under `prefers-reduced-motion: reduce`.
Belt-and-suspenders (the two agree). A genuine differentiator vs. off-the-shelf Blazor anim libs.

## 5. Platform & infrastructure layer

**12. JS interop layer** — `Engine/MorphInterop.cs` + `wwwroot/morph.js`.
The only JS, admitted only for browser primitives C#/CSS can't express: `prefersReducedMotion`,
`waitForAnimations`, `measureRects`, `playFlip`. Async `IJSObjectReference` module; C# owns the
dance, JS measures + plays geometry only (never reparents Blazor-owned DOM). *Hardened this PR:*
`JSDisconnectedException`-guarded disposal.

**13. CSS build/bundle system** — `ABox.Morph.csproj` (`ConcatMorphCss`/`BundleMorphCss` target).
A deliberate **global concat bundle**: an MSBuild task globs `**/*.css` → one
`wwwroot/morph.bundle.css` static web asset (`_content/ABox.Morph/…`). Chosen over Blazor CSS
isolation because the neumorphic token cascade must cross component boundaries. New `.css` ships
automatically.

**14. DI / registration + options** — `ServiceCollectionExtensions.cs` + `Engine/MorphOptions.cs`.
`AddMorph(configure)` composes `AddRaised().AddInset().AddCutout().ConfigureMorph()`; registers
`MorphInterop` (scoped) and the `MorphOptions` singleton (built from the registered
`TransitionDefinition`s). Options: `LoadTimeout`, `SwapDelay`, `ReducedMotion`, `LayoutMs`,
`LayoutEase`, `SequenceStepMs`.

**15. Multi-head RCL architecture** — `ABox.Morph` → `ABox.Client.Ui` → heads (`ABox.Client.Web`, `ABox.Client.Maui`).
Host-agnostic RCLs (no MAUI dependency in the UI libs), one-directional acyclic dependency flow,
`_content/{assembly}` asset convention, heads own their DI. Verified in the implementation audit.

## 6. Systems matrix

| # | System | Layer | What it does | Key types / files | Status |
|---|--------|-------|--------------|-------------------|--------|
| 1 | Design tokens | Token | Semantic CSS custom properties — the styling vocabulary | `Theme/theme.css` | Built |
| 2 | Theming / dark mode | Theme | Token-value-swap dark mode + OS-follow/persist (client) | `theme.dark.css`, `Core/Theme/ThemeService.cs` | Built |
| 3 | Surface styles | Style | Closed enum → one component per style (Raised/Inset/Cutout) | `MorphStyle.cs`, `MorphSurface.razor`, `Styles/*` | Built |
| 4 | MorphShape host | Style↔Engine | The universal `.morph-item` host; identity + `Vars` + context | `Engine/MorphShape.razor` | Built |
| 5 | Component primitives | Components | 13 UI controls (Button/Card/Chip/Grid/Slider/…) | `Components/*`, `controls.css` | Built |
| 6 | Phase engine | Engine | `exit → load → enter` machine + 2 triggers | `MorphStageBase.cs`, `MorphStage`, `MorphRouteStage`, `MorphPhase.cs` | Built · hardened |
| 7 | Transition definitions | Engine | Per-style timing/easing → CSS vars, resolved by name | `TransitionDefinition.cs`, `MorphOptions.cs` | Built |
| 8 | FLIP layout | Engine | Rearrange a collection (survivors FLIP, leavers/enterers) | `Layout/MorphLayout`, `LayoutPlan.cs` | Built · hardened |
| 9 | Sequence / storyboard | Engine | Per-screen opt-in enter/exit **order** override | `Sequence/MorphSequence`, `MorphTimeline`, `MorphStep` | Built |
| 10 | Completion / generation kernel | Engine | Interrupt-safe wait on the real animation set | `Engine/PhaseCompletion.cs`, `morph.js` | Built |
| 11 | Reduced motion | Engine | Startup `matchMedia` + per-style `@media` zeroing | `ServiceProviderExtensions.cs`, per-style CSS | Built |
| 12 | JS interop | Infra | `measure`/`play`/`waitForAnimations`/`prefersReducedMotion` | `MorphInterop.cs`, `wwwroot/morph.js` | Built · hardened |
| 13 | CSS bundle | Infra | Global concat → one static-web-asset stylesheet | `ABox.Morph.csproj` (`BundleMorphCss`) | Built |
| 14 | DI / options | Infra | `AddMorph` composition + `MorphOptions` config | `ServiceCollectionExtensions.cs`, `MorphOptions.cs` | Built |
| 15 | Multi-head RCL | Infra | Host-agnostic RCLs, one-directional deps, `_content` assets | `ABox.Morph` → `ABox.Client.Ui` → heads | Built |

*Status legend:* **Built** = shipped; **hardened** = received a correctness fix in the current PR
(interop dispose guard, disposal cancellation).

## 7. Proposed — not yet built

- **Material axis** (`docs/morph-material-style-proposal.md`) — separate the visual *material*
  (Neumorphic, Glass, …) from the styles, each material owning its catalog + token vocabulary +
  animation. Would add a Material layer between Theme and Style. **Design only.**
- **Per-screen `TransitionDefinition` override** — swap a style's tempo for one screen (vs.
  `MorphSequence`, which only reorders). Flagged as a future resolver source. **Design only.**
- **Shared responsive system** (`docs/morph-implementation-audit.md` §8) — layout/breakpoint
  tokens + a `MorphSegmented` primitive; today only `MorphGrid` is responsive. **Open.**
