# Architecture overview — how the client scales

**Status:** reference · **Scope:** `src/ABox.Morph` + `src/ABox.Client.Ui` + the heads

This document is standalone. It explains the design that lets the client grow without
the codebase degrading, and points at the key classes. The two companion docs go
deeper: [`client-architecture.md`](client-architecture.md) (the slice model + data
layer) and [`command-center-plan.md`](command-center-plan.md) (a worked feature).

The whole architecture is built around one principle:

> **Adding the N+1th thing touches only that thing — never the core, never the other N.**

This holds on two axes — *styles & components* (the Morph library) and *features &
screens* (the client UI) — and in both cases it is **enforced by a mechanism** (a
build/CI check), not left to discipline.

---

## Axis 1 — Styles & components (the Morph library)

### `TransitionDefinition` — appearance is *data*, not code
[`Engine/TransitionDefinition.cs`](../src/ABox.Morph/Engine/TransitionDefinition.cs)

```csharp
public sealed record TransitionDefinition(
    string Name, int ExitMs, int EnterMs, int DepthStep, int ScatterMax,
    double ContentLead = 0.45, double ContentTrail = 0.5,
    string ExitEase = "linear", string EnterEase = "linear")
{
    public string Vars => $"--exit-dur:{ExitMs}ms;--enter-dur:{EnterMs}ms;…"; // projected onto CSS vars
}
```

A style's *motion* is a data record that becomes CSS custom properties. No engine
code knows about any specific style.

### `MorphShape` — the **one** container every style and component is built from
[`Engine/MorphShape.razor`](../src/ABox.Morph/Engine/MorphShape.razor)

```razor
<div class="morph-item @Class" style="@StyleString">
    <CascadingValue Value="_childContext" IsFixed="true">@ChildContent</CascadingValue>
</div>
@code {
    [CascadingParameter] private MorphStageContext? Stage { get; set; }
    private string StyleString => $"{Vars};--depth:{Depth};--rand:{_rand}";
    protected override void OnInitialized() { Stage?.Report(); _childContext = Stage?.Child() ?? …; }
}
```

There is exactly **one** box primitive. A "style" is a CSS class + a `Vars` string
handed to it; a "component" is markup composed *inside* it. Depth is discovered by
nesting (the cascading `MorphStageContext`), so a style never hard-codes how deep it
sits.

### `MorphSurface` — renders a style token (the one surface entry point)
[`Surface/MorphSurface.razor`](../src/ABox.Morph/Surface/MorphSurface.razor)

```razor
<MorphShape Class="@HostClass" Material="Resolved.Material" Vars="@Resolved.Transition.Vars">
    @* a cut-out style renders the aperture frame; a flat style renders children directly *@
</MorphShape>
```

### A style is a self-contained token, grouped by material
A style is a `MorphStyle` record carrying its material, cell class, motion, and structure — grouped
into per-material namespaces ([`Material/Neu/Neu.cs`](../src/ABox.Morph/Material/Neu/Neu.cs),
[`Material/Glass/Glass.cs`](../src/ABox.Morph/Material/Glass/Glass.cs)) co-located with their CSS
cells in the same `Material/<Name>/` folder. There is no shared style enum and no `(material × style)`
catalog — a style *implies* its
material, so illegal pairs are unrepresentable. Adding a style is a token plus its CSS cell (no DI
registration). See [`docs/morph-per-material-styles-plan.md`](morph-per-material-styles-plan.md) and
the [Morph README](../src/ABox.Morph/README.md).

### The guarantee that makes styles scale: the engine is *correct by construction*
The engine never counts elements or knows a style's keyframes — it awaits the
**actual** running animations:
[`wwwroot/morph.js`](../src/ABox.Morph/wwwroot/morph.js)

```js
export function waitForAnimations(el) {
  return new Promise(r => requestAnimationFrame(() =>
    r(Promise.all(el.getAnimations({subtree:true})
      .filter(a => a.effect?.getComputedTiming().iterations !== Infinity)
      .map(a => a.finished)))));
}
```

Because completion waits on *whatever animations exist*, a new style can have any
number of layers, delays, or nested keyframes and the engine still settles correctly
with **zero engine changes**. (This is what let the 2-layer cut-out drop in without
touching the phase machine.)

**To add a style** (`Glow`): add a `MorphStyle` token to the material's namespace
(`Material/Neu/Neu.cs`) + a CSS cell file in that material's folder (`Material/Neu/glow.css`)
— no per-style `.razor` component and no DI registration. The engine, every existing style,
and every consumer are untouched.

**To add a component:** compose `MorphShape`/existing primitives + co-located CSS. The
3-tier rule decides *where* it lives:

1. **Domain-blind primitive** → `src/ABox.Morph` (the design-system library).
2. **Feature-bound** (renders one feature's DTO) → that feature's folder.
3. **App-wide, feature-neutral** → `Core/Components` (only once a 2nd feature needs it).

---

## Axis 2 — Features & screens (the client UI)

### `AboxClientUi` — the composition root (and the only thing the heads reference)
[`AboxClientUi.cs`](../src/ABox.Client.Ui/AboxClientUi.cs)

```csharp
public static IServiceCollection AddAboxClientUi(this IServiceCollection services, Uri hostBaseAddress)
{
    services.AddScoped(_ => new HttpClient { BaseAddress = hostBaseAddress });
    services.AddSingleton<ApiQuery>();
    services.AddProjects();   // ← each feature self-registers
    services.AddKpis();
    services.AddTasks();
    services.AddAgents();
    services.AddMorph(o => { o.LoadTimeout = 1500; o.SwapDelay = 0; });
    return services;
}
```

It is also the **stable assembly marker** the heads point
`Router.AdditionalAssemblies` at — so every new `@page` (list, command center, any
future screen) is auto-discovered by web + PC + mobile with **zero head edits**.

### A feature self-registers, just like a Morph style
[`Features/Kpis/KpisServiceCollectionExtensions.cs`](../src/ABox.Client.Ui/Features/Kpis/KpisServiceCollectionExtensions.cs)

```csharp
public static IServiceCollection AddKpis(this IServiceCollection s) => s.AddScoped<KpisApiClient>();
```

### `ApiQuery` — why widgets don't re-fetch (scales reads, not requests)
[`Core/Data/ApiQuery.cs`](../src/ABox.Client.Ui/Core/Data/ApiQuery.cs) — keyed cache +
in-flight de-duplication + stale-while-revalidate:

```csharp
public Task<T> GetAsync<T>(string key, Func<CancellationToken,Task<T>> fetch, TimeSpan staleTime, …)
{
    if (entry.HasData) {                       // fresh OR stale → hand back now…
        if (stale && entry.InFlight is null) _ = RevalidateAsync(entry, fetch, ct);  // …revalidate in bg
        return Task.FromResult((T)entry.Data!);
    }
    if (entry.InFlight is Task<T> inFlight) return inFlight;   // N callers, 1 request
    return FirstLoadAsync(entry, fetch, ct);
}
```

Ten widgets asking for `tasks:{id}` cause **one** request; navigating away and back
is a cache hit. Every new feature inherits this for free.

### The guarantee that makes features scale: machine-enforced isolation
Folders map to namespaces, so a folder boundary *is* a dependency-graph boundary, and
[`RuleTests.cs`](../tests/ArchTests/Tests/RuleTests.cs) **fails the build** if a
feature reaches into another:

```csharp
[Rule("Feature slices do not depend on each other")]
public void FeatureSlicesAreIndependent() =>
    Slices().Matching("ABox.Client.Ui.Features.(*)").Should().NotDependOnEachOther().Check(Architecture);

[Rule("Core depends on neither features nor screens")]
public void CoreDependsOnNeitherFeaturesNorScreens() =>
    Types().That().ResideInNamespaceMatching(@"^ABox\.Client\.Ui\.Core")
        .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(@"^ABox\.Client\.Ui\.(Features|Screens)"))
        .Check(Architecture);
```

This is what *guarantees* scalability instead of hoping for it: the 50th feature
**cannot** tangle with the 3rd, because CI goes red. The only allowed direction is
`Screens → Features → Core`.

**To add a feature** (`Runs`): create `Features/Runs/` (DTO + API client + smart
widget + dumb children + `AddRuns`), add `services.AddRuns()`, drop `<RunsWidget>`
into a screen. The ArchTest confirms it didn't tangle; `ApiQuery` gives it caching;
the heads need no change.

---

## The layering, and what enforces each boundary

```
        Heads (Web / MAUI)         ──reference only──▶  AboxClientUi  (one call, one marker)
                                                              │
   Screens ─▶ Features ─▶ Core ─▶ ABox.Morph (lib) ─▶ engine + CSS
      │           │         │            │
      │           │         │            └─ getAnimations completion → styles can't break the engine
      │           │         └─ ApiQuery: shared cache so widgets don't re-fetch
      │           └─ ArchUnitNET slice rule → features can't depend on each other  (CI-enforced)
      └─ composition only (no data logic)
```

The mechanisms that keep it scalable instead of letting it drift:

| Mechanism | Guarantees |
|---|---|
| **ArchUnitNET slice + Core rules** ([RuleTests](../tests/ArchTests/Tests/RuleTests.cs)) | features never tangle; the kernel never depends upward — red build if violated |
| **RuleBook parity test** ([RuleBookTests](../tests/ArchTests/Tests/RuleBookTests.cs)) | every rule has a doc block and vice-versa — rules can't silently drift |
| **Glob auto-governance** ([ArchitectureModel](../tests/ArchTests/Support/ArchitectureModel.cs); contracts glob in [ABox.Client.Ui.csproj](../src/ABox.Client.Ui/ABox.Client.Ui.csproj)) | a new project/contract is governed/referenced the moment it exists — zero central edits |
| **`getAnimations` completion** ([morph.js](../src/ABox.Morph/wwwroot/morph.js)) | a new style of any complexity settles correctly — engine untouched |
| **Self-registration** (`AddRaised` / `AddKpis` …) | wiring lives with the thing it wires; the composition root grows by one line |
| **`AdditionalAssemblies` marker** ([AboxClientUi](../src/ABox.Client.Ui/AboxClientUi.cs)) | new pages appear on all three heads with no head edits |

**Net:** a new style, a new component, and a new feature each cost ~one folder +
~one line — and the build *proves* the addition didn't degrade the rest.
