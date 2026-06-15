# Project command center — build plan (stub-first)

**Status:** ✅ built — stub phase (all 5 steps shipped, browser-verified) · **Scope:** `src/ABox.Client.Ui` (`Features/*` + `Screens/`) ·
**Depends on:** the slice architecture in [`client-architecture.md`](client-architecture.md) (steps 1–4, shipped)

> **Build outcome (2026-06-15).** Built as specified. `MorphCard` gained an optional
> `Href` (navigable card); `Screens/ProjectCommandCenter` (`/projects/{id}`) composes
> `ProjectSummaryWidget` (real `ProjectDto`, derived from the cached list) + the
> `Kpis`/`Tasks`/`Agents` stub slices, each a vertical slice reading through `ApiQuery`
> with a per-project key and a temporary stub DTO + stub data. Both heads build clean;
> ArchTests 5/5 (the four feature slices stay independent; `Screens` composes them).
> Verified in a real browser: clicking a project card animates into the command center,
> all four widgets load their slice, no console errors. **What remains is the
> swap-to-real (§7)** once the server exposes the endpoints/DTOs.

This document is standalone. It describes how to build the **project command center**
— the route `/projects/{id}` that composes project info, active tasks, agents, and
KPIs — **now, against stub data**, so the composition, caching, animation, and
navigation are real and verifiable today, and swapping each widget to a live server
endpoint later is a small, mechanical edit. It assumes the architecture in
`client-architecture.md` and builds directly on it.

---

## 1. Why stub-first

The client infra is ready (routing, `MorphRouteStage` transitions, `ApiQuery`
cache, per-feature DI, the slice ArchTests). The only thing missing is the
**server**: `GET /projects/{id}`, `.../tasks`, `.../agents`, `.../kpis` and their
DTOs (vendored via `sync-contracts.ps1`). Rather than block, we build the whole
client path against stubs. Benefits:

- The command center is **runnable and demoable now** — real layout, real
  loading/error states, real FLIP transitions, real cache behavior (a stub still
  flows through `ApiQuery`, so dedup + stale-while-revalidate are exercised).
- The **swap to real is isolated** to one method per feature (§4), so there's no
  rework — only a repoint.
- It **de-risks the contract**: building the widgets reveals exactly what shape each
  DTO needs, which we hand to the server team.

The one deliberate, temporary exception to the repo's "no client-invented DTOs"
rule: **stub DTOs** (§3). They live in the feature slice, are clearly marked, and
are deleted 1:1 when the vendored contract lands.

---

## 2. The shape

```
Screens/ProjectCommandCenter.razor    @page "/projects/{Id:guid}"
  └─ composes, passing Id down:
       <ProjectSummaryWidget>   Features/Projects   (real ProjectDto — no stub)
       <KpiStripWidget>         Features/Kpis        (stub)
       <ActiveTasksWidget>      Features/Tasks       (stub)
       <AgentsWidget>           Features/Agents      (stub)
```

`Screens → Features → Core` holds (the ArchTest enforces it). Screens may reference
many features; features stay independent of each other. The summary reuses the
existing `ProjectDto` (already a real vendored contract), so only Tasks/Agents/Kpis
need stubs.

---

## 3. The stub seam (how a stub becomes real with one edit)

Each new feature slice has the **same five parts** it will have in production; only
two are temporary:

```
Features/Tasks/
  TaskDto.cs                 ← TEMP stub DTO (delete when the contract is vendored)
  TasksStubData.cs           ← TEMP canned data + simulated latency (delete on swap)
  TasksApiClient.cs          ← PERMANENT: reads through ApiQuery; only its fetch body changes
  ActiveTasksWidget.razor    ← PERMANENT: smart widget (data in, dumb rows out)
  TaskRow.razor              ← PERMANENT: dumb, renders one TaskDto
```

The client routes through `ApiQuery` exactly as production will. Only the **fetch
delegate** differs:

```csharp
// Features/Tasks/TasksApiClient.cs — STUB PHASE
public sealed class TasksApiClient(ApiQuery query /*, HttpClient http (added on swap) */)
{
    public Task<TaskDto[]> ActiveAsync(Guid projectId) => query.GetAsync(
        $"tasks:{projectId}",
        _ => TasksStubData.ActiveAsync(projectId),          // ← the only stub line
        staleTime: TimeSpan.FromSeconds(30));
}
```

```csharp
// SWAP TO REAL = repoint the fetch, delete the two TEMP files, change the using.
public sealed class TasksApiClient(ApiQuery query, HttpClient http)
{
    public Task<TaskDto[]> ActiveAsync(Guid projectId) => query.GetAsync(
        $"tasks:{projectId}",
        c => http.GetFromJsonAsync<TaskDto[]>($"projects/{projectId}/tasks", c)!,
        staleTime: TimeSpan.FromSeconds(30));
}
```

`TasksStubData` returns canned data through a small delay so the loading skeleton is
real:

```csharp
internal static class TasksStubData
{
    public static async Task<TaskDto[]> ActiveAsync(Guid projectId)
    {
        await Task.Delay(400);                               // exercise the loading state
        return [ new("Build the splash", "running"), new("Wire the API", "queued") ];
    }
}
```

**Stub DTOs mirror the intended server shape** so the swap is shape-for-shape. Mark
each: `// STUB: replace with the vendored ABox.Features.Tasks.Contracts.TaskDto`. The
widget/row reference `TaskDto` unqualified, so the swap is just a `using` change.

---

## 4. The slices to add

Each is a vertical slice (own DTO + stub data + client + smart widget + dumb child),
registered by its own `AddXxx()` composed in `AboxClientUi` (the `AddProjects`
pattern). Smart widgets subscribe to `ApiQuery.OnChange` and re-render via
`InvokeAsync(StateHasChanged)`, and own their loading/error UI (reuse the Projects
page's pattern; promote shared loading/error bits to `Core/Components` only when a
second feature needs them).

| Slice | Stub DTO (intended shape) | Widget |
|---|---|---|
| `Features/Kpis` | `KpiDto(string Label, string Value)` | `KpiStripWidget` — a row of `MorphStat`/`MorphDial` |
| `Features/Tasks` | `TaskDto(string Title, string Status)` | `ActiveTasksWidget` — `MorphCard` + `TaskRow`s |
| `Features/Agents` | `AgentDto(string Name, string State)` | `AgentsWidget` — `MorphCard` + `AgentChip`s |

`Features/Projects` gains `ProjectSummaryWidget` (smart) + a `GetProjectAsync(Guid)`
on `ProjectsApiClient` (cache key `project:{id}`) — using the **real** `ProjectDto`,
no stub.

---

## 5. Navigation (list → detail)

`MorphCard` has no navigation affordance today. Add an optional `Href` to `MorphCard`
in the Morph library (when set, it renders/behaves as a link; default unchanged), then
`ProjectCard` passes `Href="@($"projects/{Project.Id}")"`. The route change animates
for free via `MorphRouteStage`. (Alternative: wrap the card in a `NavLink` in
`ProjectCard` — avoids touching the library but is less clean.) Decide at build time;
prefer the `Href` on `MorphCard` as it's reusable.

---

## 6. Build steps (incremental — each: warning-free build + green tests + run)

1. **Navigable card.** Add `Href` to `MorphCard`; `ProjectCard` links to
   `projects/{id}`. Verify the list still renders and cards navigate. One commit.
2. **Screen shell + summary.** Add `Screens/ProjectCommandCenter.razor`
   (`@page "/projects/{Id:guid}"`) and `Features/Projects/ProjectSummaryWidget` +
   `GetProjectAsync`. Navigating from a card shows the summary (real ProjectDto). One commit.
3. **KPIs slice (stub).** `Features/Kpis` full slice + `AddKpis()`; add
   `<KpiStripWidget>` to the screen. One commit.
4. **Tasks slice (stub).** `Features/Tasks` full slice + `AddTasks()`; add
   `<ActiveTasksWidget>`. One commit.
5. **Agents slice (stub).** `Features/Agents` full slice + `AddAgents()`; add
   `<AgentsWidget>`. One commit.

Each slice commit must keep **ArchTests green** — a new feature may not reference
another feature; the screen composing them is allowed (`Screens → Features`). Adding
`Screens/` is the first code in that namespace; the `Core`-isolation and
slice-isolation rules already cover the new layout with no rule edits.

**Verify by running** (per `client-architecture.md`): boot the web head against the
server on :5179 (the project *list* is live; the command center is stub-backed until
swap), click into a project, confirm each widget loads (skeleton → data), the route
transition plays, and there are no console errors. The Playwright probe under
`tests/ABox.Morph.Browser` can assert the command-center DOM the same way it does the
list.

---

## 7. Swap-to-real checklist (per feature, when the server lands)

1. `pwsh tools/sync-contracts.ps1` — vendors `ABox.Features.<X>.Contracts.dll`.
2. Delete the slice's `XDto.cs` and `XStubData.cs`.
3. In `XApiClient`: add the `HttpClient http` ctor param, repoint the fetch delegate
   to `http.GetFromJsonAsync<XDto[]>(...)`, and `using ABox.Features.<X>.Contracts;`.
4. Build (the unqualified `XDto` now binds to the vendored type) + run. No widget,
   screen, cache, or DI changes.

---

## 8. Non-goals / open questions

- **Real DTO shapes are the server's to define.** The stub shapes in §4 are our
  proposal — confirm with the ABox.Server side so the swap is shape-for-shape.
- **Live KPIs.** Stubs are pull-only. If KPIs need live updates, that's a separate
  transport (SSE/SignalR) layered onto the same `ApiQuery` keys (invalidate on push),
  not a change to the widgets — out of scope here.
- **No new state library.** Widgets read through `ApiQuery`; nothing else is needed
  (see `client-architecture.md` §8).
