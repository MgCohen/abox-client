# Client UI architecture — features, screens, and component-owned data

**Status:** ✅ built (PR #10) — steps 1–4 shipped & verified (see status note at the end) · **Scope:** `src/ABox.Client.Ui` + the two heads · **Owner:** —

This document is standalone. Read it cold and you should understand how the client
UI is organized today, why we're changing it, the target shape, and exactly how to
add the next feature — including a multi-widget page like the **project command
center** — without re-fetching data on every render or navigation.

It is grounded in current (2025 / .NET 10) industry practice; sources are listed at
the end.

---

## 1. Where we are today

The macro architecture is right and stays: **one shared UI RCL
(`ABox.Client.Ui`), three thin heads** (`ABox.Client.Web` = Blazor WASM,
`ABox.Client.Maui` = Blazor Hybrid). Each head is a thin router that pulls the RCL's
routable components in via `AdditionalAssemblies`, so one `@page` renders on web,
PC, and mobile with no head edits. Keep this.

The **one weakness** is the *internal* taxonomy of the shared UI. It is organized
by technical type:

```
ABox.Client.Ui/
  Pages/    Projects.razor, NotFound.razor
  Api/      AboxApiClient.cs        ← one god-client for every endpoint
  Layout/   MainLayout.razor
```

With one feature this is invisible. It breaks down on the second feature, and it is
inconsistent with the rest of the repo, which is deliberately **vertical-sliced**:
the server is `ABox.Features.Projects.*`; the Morph library co-locates each slice
(`Styles/Cutout/{MorphCutout.razor, cutout.css, CutoutStyle.cs}`) and its own design
doc (D3) states *"everything a style is lives in one folder."* The client UI is the
only place that still files by-type.

Two further gaps for the next feature:

- **Data has no cache.** `Projects.razor` fetches in `OnInitializedAsync` every time
  it mounts. Navigate away and back → it refetches. Two widgets that need the same
  data → two requests. There is no dedup, no reuse, no stale-while-revalidate.
- **DI is hand-duplicated per head.** Both `Program.cs` and `MauiProgram.cs`
  separately register `HttpClient` + `AboxApiClient` + `AddMorph(...)`. Every new
  feature service would have to be added in both.

---

## 2. The two forces the next feature introduces

1. **Pages are not single-feature.** The project command center shows project
   info **+** active tasks **+** agents **+** KPIs. Each of those is its own feature
   with its own data. A page is a *composition* of feature widgets, not a feature.

2. **Widgets must own their data, and that data must be cached.** We don't want a
   page to fetch one big blob and prop-drill it into every widget (that couples the
   page to every feature's shape and refetches the whole thing on any change). We
   want each widget to ask for exactly its data and get a cached/deduped answer —
   so navigating in and out, or showing the same data in two places, costs **one**
   request, not N.

These map onto two well-established patterns; we adopt both.

---

## 3. The two patterns we standardize on

### A. Vertical slices + a composition layer (the folder model)

Vertical Slice Architecture is the dominant 2025 .NET/Blazor organization: code is
grouped **by feature**, each slice self-contained (UI + data access for that
feature), instead of scattered across `Pages/`/`Api/`/`Components/`. The reported
wins are faster onboarding, fewer merge conflicts, and easier refactoring — and
critically, it matches what our server and Morph library already do.

The wrinkle VSA always hits: **pages that span features.** The standard resolution
is a thin **composition layer** — call them *Screens* — that arrange widgets owned
by features but contain no feature data logic themselves. Dependencies flow **one
direction**: `Screens → Features → Core`. Features never reference each other (that
tangle is the VSA anti-pattern); anything two features share moves down into `Core`.

### B. Container / Presentational widgets (the component model)

The canonical way to build dashboard widgets is the **container/presentational**
(a.k.a. *smart/dumb*) split — and "individual widgets on a dashboard" is the
textbook example of it:

- **Smart widget (container):** owns data — calls the feature's data service,
  handles loading/error, subscribes to cache changes. Renders little itself.
- **Dumb component (presentational):** pure props in, UI out. No fetching, no
  state. Reusable, trivially testable. (Our Morph components — `MorphCard`,
  `MorphStat`, `MorphDial` — are already perfect presentational primitives.)

The modern refinement (hooks/composables) is: don't make the "container" a wrapper
component — push the data logic into a **service** the smart widget injects. In
Blazor that service is our cache layer (§4). So a feature ships *smart widgets* +
*its data service* + *dumb sub-components*.

---

## 4. The data layer — a TanStack-Query-style cache service

"So we don't keep fetching things" is exactly the problem **TanStack Query**
solved and made the frontend standard. We port its model, not its library. The four
behaviors that matter:

| Behavior | What it buys us |
|---|---|
| **Keyed in-memory cache** | data lives under a stable key (`"tasks:{projectId}"`); any widget asking for that key gets the same cached value. |
| **Request deduplication** | if a fetch for a key is already in flight, concurrent callers `await` the *same* `Task` — N widgets, 1 request. |
| **staleTime (stale-while-revalidate)** | fresh cache returns instantly; stale cache returns instantly **and** revalidates in the background. Navigating back to the command center is instant. |
| **Invalidation on mutation** | after a command (e.g. start an agent), invalidate the affected keys; subscribed widgets refetch and re-render. |

**Why not HybridCache / `IMemoryCache`-as-the-answer:** HybridCache is a
server-side abstraction (L1/L2, distributed back-ends); it is not the Blazor-WASM
story. The canonical WASM pattern (Microsoft's own state-management guidance) is an
**in-memory state container service** registered **singleton on WASM** (one per
user/app) / **scoped on Server**, exposing an `OnChange` event that components
subscribe to in `OnInitialized` and unsubscribe in `Dispose`. Our cache service
*is* that state container, specialized for server data. (No Fluxor/Redux — see
Non-goals.)

Shape (in `Core/`, generic, ~60 lines):

```csharp
// Core/Data/ApiQuery.cs  — registered AddSingleton on both heads (one user per app).
public sealed class ApiQuery
{
    private sealed record Entry(object? Data, DateTimeOffset At, Task? InFlight);
    private readonly Dictionary<string, Entry> _cache = new();

    public event Action? OnChange;

    // Fresh  -> return cached now.
    // In-flight -> await the same Task (dedup).
    // Stale/missing -> fetch, store, notify; if stale, return old first (SWR).
    public Task<T> GetAsync<T>(string key, Func<CancellationToken, Task<T>> fetch,
                               TimeSpan staleTime, CancellationToken ct = default);

    public void Invalidate(string key);          // exact
    public void InvalidatePrefix(string prefix); // e.g. all of "tasks:"
}
```

Each feature wraps it behind a **typed** client so call sites never touch raw keys:

```csharp
// Features/Tasks/TasksApiClient.cs
public sealed class TasksApiClient(HttpClient http, ApiQuery query)
{
    public Task<TaskDto[]> ActiveAsync(Guid projectId) => query.GetAsync(
        $"tasks:{projectId}",
        ct => http.GetFromJsonAsync<TaskDto[]>($"projects/{projectId}/tasks", ct)!,
        staleTime: TimeSpan.FromSeconds(30));
}
```

> **Start small (both Microsoft and TanStack say this).** Ship `ApiQuery` *with*
> the command center — the first page that actually has shared/repeat reads — not
> before. Until then a typed client over `HttpClient` is enough. Don't pre-build a
> store you don't need yet.

---

## 5. Target structure

```
ABox.Client.Ui/
  Core/                              shared kernel — no feature knowledge
    Data/ApiQuery.cs                 the keyed cache/dedup/SWR service (§4)
    Components/                      app-wide, feature-neutral (ErrorInline, LoadingRows, EmptyState)
    Layout/MainLayout.razor
    Routing/NotFound.razor
    ServiceCollectionExtensions.cs   AddAboxClientUi() — ONE DI entry point for heads
  Features/
    Projects/
      ProjectsApiClient.cs
      ProjectsListPage.razor   @page "/"      (smart; list)
      ProjectCard.razor                       (dumb)
      ProjectSummaryWidget.razor              (smart; reused on the command center)
    Tasks/
      TasksApiClient.cs
      ActiveTasksWidget.razor                 (smart)
      TaskRow.razor                           (dumb)
    Agents/   AgentsApiClient.cs, AgentsWidget.razor, AgentChip.razor
    Kpis/     KpisApiClient.cs,  KpiStripWidget.razor
  Screens/                            composition layer — pages that span features
    ProjectCommandCenter.razor  @page "/projects/{Id:guid}"
```

**Dependency rule (enforced — see §7):** `Screens → Features → Core`. No
`Features/X` → `Features/Y` reference. DTOs stay vendored server contracts
(`lib/contracts`), referenced, never redefined here.

**Where a component lives — decided by how much domain it knows:**

1. **Generic visual primitive, zero domain knowledge** (a card shell, stat, dial,
   button) → `src/ABox.Morph` (the design-system library). These already exist;
   nothing moves. Every higher tier is built *out of* these.
2. **Dumb but feature-bound** — it renders one feature's DTO (`TaskRow` →
   `TaskDto`, `ProjectCard` → `ProjectDto`) → **co-located in that feature's
   folder**, beside the smart widget that feeds it. This is where most app
   components live. Do *not* hoist them to a shared `Components/` folder — that's
   the by-type taxonomy we're leaving.
3. **App-wide and feature-neutral, but too app-specific for the library**
   (`ErrorInline`, `LoadingRows`, `EmptyState`, a navigable card wrapper) →
   `Core/Components/`. Promote here only when a *second* feature actually needs it;
   until then it stays in the one feature that uses it (no pre-promotion).

Litmus for Tier 1 vs Tier 3: *could another app reuse it unchanged?* Yes → library
primitive (`ABox.Morph`). Only meaningful inside A.Box → `Core/Components`.

**DI collapses to one line per head.** Move all registration into
`Core/ServiceCollectionExtensions.AddAboxClientUi(this IServiceCollection, Uri hostBase)`:
registers `HttpClient`, `ApiQuery`, every feature client, and `AddMorph(...)`. Both
heads then call `builder.Services.AddAboxClientUi(hostBase);` — and a new feature
client is registered in exactly one place, inside the RCL that owns it.

---

## 6. Worked example — the project command center

```razor
@* Screens/ProjectCommandCenter.razor — pure composition. Owns NO data logic;
   passes the route id down. Each widget fetches its own (cached) slice. *@
@page "/projects/{Id:guid}"

<MorphHeader Title="Command center" />
<MorphGrid Columns="3">
    <ProjectSummaryWidget ProjectId="Id" />   @* Features/Projects *@
    <KpiStripWidget       ProjectId="Id" />   @* Features/Kpis     *@
    <ActiveTasksWidget    ProjectId="Id" />   @* Features/Tasks    *@
    <AgentsWidget         ProjectId="Id" />   @* Features/Agents   *@
</MorphGrid>

@code { [Parameter] public Guid Id { get; set; } }
```

```razor
@* Features/Tasks/ActiveTasksWidget.razor — smart widget: data in, dumb rows out. *@
@inject TasksApiClient Tasks
@inject ApiQuery Query
@implements IDisposable

<MorphCard Title="Active tasks">
    @if (_error is not null) { <ErrorInline Message="@_error" OnRetry="Load" /> }
    else if (_tasks is null) { <LoadingRows Count="3" /> }
    else { @foreach (var t in _tasks) { <TaskRow Task="t" /> } }
</MorphCard>

@code {
    [Parameter] public Guid ProjectId { get; set; }
    private TaskDto[]? _tasks; private string? _error;

    protected override void OnInitialized() => Query.OnChange += OnChanged;
    protected override Task OnParametersSetAsync() => Load();

    private async Task Load() {
        try { _error = null; _tasks = await Tasks.ActiveAsync(ProjectId); }
        catch (Exception ex) { _error = ex.Message; }
    }
    private void OnChanged() => InvokeAsync(StateHasChanged); // external-context safe
    public void Dispose() => Query.OnChange -= OnChanged;
}
```

What this gives you, for free:
- **Route transition** is already animated — `MorphRouteStage` wraps `@Body` in
  `MainLayout`, so list → command center exits/enters with no extra work.
- **No redundant fetching.** Each widget asks `ApiQuery` for its key. If the
  summary appears on both the list and the command center, the second mount is a
  cache hit. Leave and return within `staleTime` → instant, no request.
- **Widgets are independent.** One slow feature doesn't block the others; each owns
  its own loading/error.

---

## 7. Migration plan (incremental — each step: warning-free build + green tests)

Mirrors the repo's "one commit per step, verify by running" convention.

> **Status (2026-06-14): steps 1–4 shipped and verified** (both heads build clean;
> ArchTests 5/5; ApiQuery tests 4/4). As-built refinements to the plan below:
> namespaces match folders (so the slice rule is machine-enforced — see §5/§9);
> the composition root is `ABox.Client.Ui.AboxClientUi` (also the Router assembly
> marker) and each feature self-registers (`AddProjects`), rather than one flat
> registration; `ApiQuery` ships with full stale-while-revalidate now. Step 5 (the
> command center) remains gated on the server endpoints/DTOs (§9).

1. **Reorg, no behavior change.** Create `Core/`, `Features/Projects/`, `Screens/`.
   Move `MainLayout`/`NotFound` → `Core`; `Projects.razor` → `Features/Projects/`
   (split into smart `ProjectsListPage` + dumb `ProjectCard`); rename `AboxApiClient`
   → `ProjectsApiClient`. Update head `AdditionalAssemblies` references if the type
   moved. Web + MAUI render identically. One commit.
2. **One DI entry point.** Add `Core/ServiceCollectionExtensions.AddAboxClientUi`;
   both heads call it. Removes the per-head duplication. One commit.
3. **Add an ArchTest for the dependency rule.** Assert `Features/*` has no reference
   to another `Features/*`, and `Core/*` references no `Features`/`Screens`. We
   already have an `ArchTests` project — this is its job. One commit.
4. **Introduce `ApiQuery`** (Core/Data) + tests for cache hit, in-flight dedup,
   staleTime expiry, invalidation. Route `ProjectsApiClient` through it. One commit.
5. **Build the command center.** Add `Screens/ProjectCommandCenter.razor` + the
   `Tasks`/`Agents`/`Kpis` feature slices and their smart widgets. **Gated on the
   server** exposing the endpoints/DTOs (§9). Until then, widgets bind to stub
   clients so the composition + caching is verifiable with fake data. One commit
   per feature slice.

Steps 1–4 are pure client refactor/infra, low-risk, do them now. Step 5 lands
feature-by-feature.

---

## 8. Non-goals

- **No Fluxor/Redux/MobX.** Blazor ships no opinionated store on purpose; a scoped
  state-container service covers our needs. Reach for a Redux-style store only if
  global, time-travel-debuggable, cross-feature transitions ever become real.
  `ApiQuery` is server-data cache, not app state — keep that distinction.
- **No prop-drilling a page-level mega-DTO.** Widgets own their reads. (A genuinely
  page-atomic payload can still get its own key and be shared via `ApiQuery`.)
- **No persistence layer yet.** `ApiQuery` is in-memory. Add `localStorage`/
  `PersistentComponentState` only if/when we need survival across reloads.
- **No data shapes invented client-side.** This is a visuals-only client; DTOs come
  from the server via `sync-contracts.ps1`.

## 9. Open questions / dependencies

- **Server endpoints + DTOs (blocking step 5).** Command-center widgets need
  `GET /projects/{id}`, `.../tasks`, `.../agents`, `.../kpis` and their DTOs from
  **ABox.Server**, vendored via `sync-contracts.ps1`. Client infra is ready; the
  shapes are gated on server work.
- **List → detail affordance.** `MorphCard` has no `href`/`@onclick` today; the
  command center needs a navigable card (add an optional `Href`/`OnClick` to the
  card, or wrap it in a `NavLink`).
- **Background revalidation cadence.** Is SWR-on-access enough, or do KPIs need
  polling/live updates? If live, that's a separate transport decision (SSE/SignalR)
  layered onto the same cache keys.
- **Name of the composition layer. RESOLVED → `Screens/`.** Cross-feature pages
  live in `Screens/`. (`Composition/` was the alternative; plain `Pages/` rejected —
  it's the by-type name we're leaving and invites scattering single-feature pages
  back into it.)

---

## Sources

- [Vertical Slice Architecture in Blazor + .NET 10 (dotnet new(), Medium)](https://medium.com/dotnet-new/vertical-slice-architecture-in-blazor-net-10-a-complete-end-to-end-guide-4106f3834005)
- [Blazor Auto Mode + Vertical Slices: the new full-stack standard in .NET 10 (Medium)](https://medium.com/dotnet-new/blazor-auto-mode-vertical-slices-the-new-full-stack-standard-in-net-10-ff0f0a53ca1f)
- [ASP.NET Core Blazor state management overview (Microsoft Learn)](https://learn.microsoft.com/en-us/aspnet/core/blazor/state-management/?view=aspnetcore-10.0)
- [Container/Presentational pattern (patterns.dev)](https://www.patterns.dev/vue/container-presentational/)
- [Container & Presentational components — dashboard-widget example (Telerik / DEV)](https://www.telerik.com/blogs/clean-code-using-container-presentational-components-angular)
- [TanStack Query — caching, staleTime/gcTime, request dedup, stale-while-revalidate](https://tanstack.com/query/v5/docs/framework/react/guides/query-invalidation)
