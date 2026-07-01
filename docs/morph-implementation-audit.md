# ABox.Morph — Implementation Audit vs. the Component-Library Guide

A point-by-point comparison of the current `ABox.Morph` library (and its demo / client
consumers) against [`blazor-component-library-guide.md`](blazor-component-library-guide.md).
Produced by four parallel code-audit passes (architecture, rendering/JS-interop, CSS/theming,
responsiveness/demo-usage), each citing `file:line` evidence.

**Bottom line:** Morph is in strong shape. Every load-bearing best practice in the guide is
already followed — platform-agnostic RCLs, correct SDK/`net10.0`/no-`UseMaui`, render-mode-
agnostic components, async-only interop with correct disposal, no `DotNetObjectReference`
leaks, semantic design tokens, clean token-swap dark mode, enum-driven variants, idiomatic
templated slots. **There are zero high-severity issues and no architectural violations.** The
gaps are (a) a handful of low-effort correctness hardening points and (b) one real *systemic*
gap: there is no shared **responsive system** — `MorphGrid` is the only responsive primitive.

## Scorecard

| Guide area | Verdict | Notes |
|---|---|---|
| §1 Authoring (RCL, render-mode-agnostic, templated, base/interface) | ✅ Aligned | one optional `MorphComponentBase` dedup opportunity |
| §2 Conventions (`_content/{asm}`, collocated JS, DI) | ✅ Aligned | `_content/ABox.Morph/` asset + JS-module conventions correct |
| §3 Re-render / performance | 🟡 Mostly | no `ShouldRender`/`IHandleEvent` (low); `CascadingValue IsFixed` correct |
| §3 JS interop disposal & timing | 🟡 Mostly | clean leak posture; 2 med hardening gaps |
| §3 CSS isolation | ✅ Aligned | deliberate global bundle, not failed isolation |
| §4 Abstraction depth | ✅ Aligned | host-agnostic, CSS-first, no scope creep |
| §5 Integration & architecture | ✅ Aligned | one-directional acyclic dep flow confirmed |
| §6 Reference-library patterns | ✅ Aligned | enum variants, single-bundle, token theming |
| §7 Light/dark consistency | 🟡 Mostly | exemplary token swap; one hard-coded shadow |
| §8 Responsiveness | 🔴 Systemic gap | only `MorphGrid` is responsive; no layout tokens/breakpoint scale |

Legend: ✅ aligned · 🟡 aligned with low-severity gaps · 🔴 a real gap worth a work item.

---

## §1–§2 / §4–§5 — Architecture, RCL setup, integration

**Confirmed claims from the guide, verified against the code:**

- **The RCL never references the MAUI library** — confirmed. No `Maui`/`Microsoft.Maui`/
  `WebView`/`UseMaui` anywhere in `src/ABox.Morph` or `src/ABox.Client.Ui`.
- **Dependency flow is one-directional & acyclic** — confirmed:
  `ABox.Client.Maui (app, UseMaui) → ABox.Client.Ui (RCL) → ABox.Morph (RCL)`
  (`ABox.Client.Maui.csproj:83`, `ABox.Client.Ui.csproj:21`). Nuance: there is no separate
  "MAUI class library" tier — the MAUI head *is* the app and references the RCLs directly. A
  simpler, still-compliant variant of the guide's pattern.
- SDK / target: both RCLs are `Microsoft.NET.Sdk.Razor`, `net10.0`, no `UseMaui`; browser-
  compat analyzer armed via `<SupportedPlatform Include="browser" />` (`ABox.Morph.csproj:11`).
- Render-mode agnostic: no `@rendermode`/`RenderMode.*` in any shared component (grep clean).
- Async-only shared interop via `IJSRuntime`/`IJSObjectReference` (`MorphInterop.cs`); the Web
  head's sync `IJSInProcessRuntime` use is host bootstrap in a client-only WASM app — the
  guide's stated exception.
- Heads own DI: a single `AddAboxClientUi(...)` composes `AddMorph(...)` in the RCL; lifetimes
  are sane (stateless config singleton, `MorphInterop` scoped).

**Low-severity, optional gaps:**

- **No shared `MorphComponentBase`.** Nearly every leaf re-declares `[Parameter] Class`/`Step`/
  `ChildContent` (`MorphButton.razor:13`, `MorphSurface.razor:13-17`, `MorphRaised.razor:7-11`).
  The guide's §1 →ABox note suggests a thin MudBlazor-style base for this common trio.
  Duplication, not a defect.
- **`MorphInterop` is a concrete class, no `IMorphInterop` seam** (`ServiceCollectionExtensions.cs:19`).
  Acceptable today — the one capability (reduced-motion query + animation waiting) is uniform
  JS interop across both heads. Introduce an interface only if a head ever needs a divergent
  (e.g. server-prerender no-op or native MAUI) implementation. Don't do it speculatively.

---

## §3 — Gotchas: re-rendering & JS interop

**Clean on every headline leak class the guide warns about:** no `DotNetObjectReference`
anywhere (the #1 leak source — there are no JS→.NET callbacks or JS-side
intervals/listeners); no component implements both `IDisposable` and `IAsyncDisposable`; no
`StateHasChanged` in any `Dispose`; `MorphRouteStage` correctly unsubscribes its
`NavigationManager` handlers (`MorphRouteStage.razor:50-54`); FLIP DOM mutation stays entirely
on the JS side via the Web Animations API on transforms only (`morph.js:31-51`), never
reparenting nodes Blazor owns; `CascadingValue IsFixed="true"` is used wherever the value is
stable (`MorphStage.razor:6`, `MorphRouteStage.razor:6`, `MorphShape.razor:4`); manual
`StateHasChanged()` is correctly called after the `OnAfterRenderAsync` interop settle
(`MorphLayout.razor.cs:110`).

**Medium-severity hardening gaps:**

1. **`MorphInterop.DisposeAsync` lacks a `JSDisconnectedException` guard**
   (`MorphInterop.cs:41-45`). On a dropped Blazor **Server** circuit, `_module.DisposeAsync()`
   can throw during scope teardown and surface as an unobserved error. The RCL is render-mode-
   agnostic, so the Server case is plausible. **Fix:** wrap in
   `try { await _module.DisposeAsync(); } catch (JSDisconnectedException) { }` (guide [22] — keep
   it even though current heads are WASM/Hybrid, since the RCL doesn't pin its host).
2. **No `CancellationTokenSource` tied to disposal for in-flight animation awaits**
   (`MorphStageBase.RunPhaseAsync` awaits a `TaskCompletionSource`; `HoldAtEmptyAsync` does
   `Task.Delay`; `MorphLayout` awaits `WaitForAnimationsAsync`). Cancellation is handled by the
   `PhaseCompletion` generation kernel for *superseding* transitions, but **not for disposal** —
   `MorphLayout` doesn't implement `IDisposable` at all. If a component is disposed mid-
   transition, the awaited continuation can dangle until the JS await resolves (or never, on a
   dropped circuit). Bounded (short, animation-duration waits; trailing `StateHasChanged` is a
   no-op on a dead renderer) but it's the soft-leak window guide [53] is about. **Fix:** add a
   `CancellationTokenSource` disposed in `Dispose`/`DisposeAsync`, thread its token into
   `Task.Delay` and the JS waits, and have `MorphLayout` cancel its pending generation on dispose.

**Low-severity, optional (only matter under hot parents):**

- No `ShouldRender` overrides; `MorphLayout`/`MorphStage` take mutable `RenderFragment`/
  `IReadOnlyList` params and re-render whenever the parent does. Transition *work* is already
  gated by `SequenceEqual`/`_initialized`, so only Blazor's cheap diff runs. Add `ShouldRender`
  only if these land under a frequently-re-rendering parent.
- No `IHandleEvent`; `MorphSlider`'s `oninput` triggers an auto-render per drag tick
  (`MorphSlider.razor:40-47`). One small native element; below the "grid cells / big lists"
  threshold. Add `IHandleEvent` only if drag churn is observed.

---

## §3 (CSS) / §6 / §7 — CSS strategy & dark-mode theming

**Headline (definitive): Morph does NOT use Blazor CSS isolation — it uses a deliberate,
build-time global concat bundle.** No `.razor.css` files exist; no `::deep`, no `b-` scope
attributes anywhere. An MSBuild `ConcatMorphCss` task globs every co-located `*.css` into one
`wwwroot/morph.bundle.css` static asset (`ABox.Morph.csproj:23-71`), linked manually by each
head as `_content/ABox.Morph/morph.bundle.css`. **This is the correct call, not a miss:** the
neumorphic engine's `--shadow-*` tokens must cascade *across* component boundaries (a Cutout
floor re-maps shadow tokens for any Raised/Inset nested inside it — `cutout.css:40-44`), which
scoped CSS cannot do (guide §3 [33]). The trade-off — a flat bundle has no scope fallback — is
documented in-csproj; keep selectors disjoint as components grow.

**Dark mode is an exemplary match to §7's universal pattern:**

- Semantic tokens as CSS custom properties at `:root` (`theme.css:7-53`), layered
  brand/functional/surface/text with a sophisticated `--shadow-*` → `--surface-shadow-*`
  indirection for point-of-use depth overrides.
- Dark mode = **token-value swap only** under `:root[data-theme="dark"]`
  (`theme.dark.css:8-23`) — zero component selectors duplicated ("every component re-skins for
  free"). Attribute-based (the Fluent-UI approach the guide praises) + a `color-scheme` opt-out
  protecting bevels from mobile UA auto-darkening.
- OS-follow + `localStorage` persistence + pre-paint anti-flash exist in the **consuming app**
  (`ABox.Client.Ui/Core/Theme/ThemeService.cs`, each head's `index.html`) — architecturally
  correct that the library ships only the token definitions and the app owns theme state.
- PR-42 Cutout tokens (`--cutout-bg`/`--cutout-shade`) are consumed exactly as the guide
  endorses — variants restyle by consuming tokens; dark mode recolors by overriding the two
  tokens (`theme.dark.css:21-22`).

**Medium-severity defect:**

- **`button.css:30` hard-codes `inset 3px 3px 8px rgba(0,0,0,0.28)`** for the *primary* button
  `:active` press, while the default button press uses the tokenized `--morph-shadow-inset`
  (`button.css:20`). On a dark accent in dark mode the fixed black inset can read wrong. **Fix:**
  derive the primary press from a token for light/dark consistency. (The other hard-coded
  literals in `cutout.css` are a documented "always-dark floor" material invariant — not bugs.)

---

## §8 — Responsiveness (the systemic gap)

**The fundamentals are right:** no C# screen detection (only `prefers-reduced-motion` /
`prefers-color-scheme` media use); no duplicated per-device components (variations are enum
parameters — `MorphStyle {Raised,Inset,Cutout}`, `MorphButtonVariant`); look variations
restyle via tokens (PR-42-aligned); templated slots (`MorphCard` Header/Body/Footer,
`MorphHeader` Actions) and `EventCallback`/`@bind` are idiomatic.

**But there is no shared responsive *system* — this is the one area worth a real work item:**

- **Only `MorphGrid` is responsive** (`grid.css:11-21`: 3→2→1 cols at 960/600px,
  well-built). **Every other Morph component CSS has zero layout breakpoints** —
  notably `MorphHeader` (`flex-direction:row; justify-content:space-between`, no narrow-width
  stack) overflows on phones (the same symptom the deferred brief logged for the spike's
  `.renderer-bar`).
- **No layout-scale tokens.** `theme.css:7-53` has color/shadow tokens but **no `--space-*`,
  `--bp-*`, or breakpoint scale.** Breakpoints are inconsistent magic numbers: Morph uses
  960/600px, the spike uses 640px in two places.
- **Desktop-first** (`max-width` overrides) rather than the recommended mobile-first; acceptable
  for a step-down grid but undocumented, so new CSS mixes directions.
- **No container queries** — `MorphGrid` collapses on *viewport* width, so a 3-col grid in a
  narrow sidebar won't collapse until the whole window is narrow. Wrong for a reusable
  primitive; container queries would make it slot-aware. (The deferred brief's open question.)

**Demo / consumer usage:**

- **`ABox.Client.Ui` consumes the primitive correctly** — `MorphGrid Columns=...` everywhere
  (`ProjectCommandCenter.razor:17`, `ProjectsListPage.razor:22`, `KpiStripWidget.razor:18`,
  `InboxPage.razor:56`) — so the real client gets free responsive collapse.
- **The demo lags / contradicts itself:** `Dashboard.razor:9` still hand-rolls
  `<div class="grid">` backed by non-responsive `.grid`/`.grid-3` CSS (`demo app.css:113-121`) —
  the very duplication `MorphGrid` was built to replace (`MorphGrid.razor:3-4`) — while
  `Components.razor` uses `MorphGrid` correctly. The reference app should model best practice.
- **Missing "pick-one-of-many" primitive.** Both spike and demo hand-build "selected pill"
  groups (`foreach` emitting `<MorphButton Variant=@(sel?Primary:Secondary)>`) — 3× in one
  spike file (`Renderer.razor:23-55`), each a `flex-wrap` row that "wraps into soup" on phones
  and needs a band-aid `@media` (`app.css:698`). A `MorphSegmented`/`MorphChoice` single-select
  primitive would kill the copy-paste *and* own the mobile pattern once.

---

## Prioritized recommendations

**Quick correctness wins (low effort, do soon):**

1. Add the `JSDisconnectedException` catch in `MorphInterop.DisposeAsync` (§3, med).
2. Tokenize the primary-button press shadow at `button.css:30` (§7, med).

**Hardening (medium effort):**

3. Wire a `CancellationTokenSource` into the stage/layout animation awaits and make
   `MorphLayout` cancel its pending generation on dispose (§3, med).

**The systemic responsiveness work item (highest value, addresses the deferred
`doc-render-responsiveness.md` brief):**

4. Add layout-scale tokens to `theme.css` (`--morph-space-*`, a single canonical breakpoint
   set, e.g. 600/960) and reference them everywhere; align the spike's 640px to it.
5. Give `MorphHeader` a narrow-width stack (title over actions); it's the most-used band and
   currently overflows on phones.
6. Add a `MorphSegmented`/`MorphChoice` single-select group primitive (closes the copy-paste
   and the brief's open question #3); consider container queries so it and `MorphGrid` are
   slot-aware.
7. Migrate the demo `Dashboard.razor` raw grids to `MorphGrid` and delete the dead CSS so the
   reference app models best practice.

**Optional / speculative (skip unless a need appears):** `MorphComponentBase` param dedup;
`IMorphInterop` seam; `ShouldRender`/`IHandleEvent` micro-optimizations.

---

*Method: four parallel general-purpose code-audit agents, each scoped to one slice of the
guide and required to cite `file:line` evidence and classify findings as
Aligned / Gap / Violation with severity. No high-severity findings or architectural violations
were reported.*
