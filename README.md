# ABox.Client

The client tier of **A.Box** (`ABox.Client`) — the front-end of the Unity-agent
platform, developed on its own so the interface can evolve independently of the
orchestrator's spine (the sibling backend, **`ABox.Server`**).

**ABox.Morph** is the first library here (a Blazor WASM transition/animation
engine), but this repo's subject is the *overall UI*: the design system, shell, and
component libraries land alongside it as the product grows.

## Layout

```
src/        projects — one folder per project (libraries, their demos, the client)
  ABox.Morph/        the transition/animation engine  (see src/ABox.Morph/README.md)
  ABox.Morph.Demo/   the ABox.Morph showcase  (dotnet watch → http://localhost:5210)
  Web/               the product UI client  — PARKED, see below
tests/      test projects
  ArchTests/         structure guards — flat layout + artifacts sink, enforced as tests  (see tests/ArchTests/README.md)
  ABox.Morph.Tests/
  ABox.Morph.Browser/ browser end-to-end tests (Playwright, Node) — manual, see CLAUDE.md
spikes/     throwaway experiments + findings
plans/      active plans for in-flight work
docs/       reference + design notes, grouped by package
artifacts/  ALL build output (bin/obj/publish) — gitignored, single sink
```

`src/` = project code (libraries, their demos, the client), `spikes/` =
experiments, `plans/` = active plans, `docs/` = reference notes. A demo lives beside
the library it showcases (`src/ABox.Morph.Demo` next to `src/ABox.Morph`); a new UI
library or app is a new `src/<Name>/` folder, not a reshuffle.

### `src/Web` is parked (does not compile yet)

`src/Web` is the product Blazor WASM client, moved from the orchestrator repo as
unfinished scaffolding. It was written against a unified `RemoteAgents.Contracts`
assembly that was **never authored** — its `using RemoteAgents.Contracts` resolves
to nothing, and the DTOs it needs (`ProjectInfo`, `FlowInfo`, `StartRunRequest`,
`StartRunResponse`, `OperationDto`, `FlowSnapshot`) are split across the old
prototype and the rebuild's `src/`. Making it build means authoring that Contracts
surface here first (the `plans/contract-dlls-to-web.md` workstream). Until then it
is **deliberately excluded from `ABox.Client.slnx`** so the solution stays green.

> The SPA keeps its `RemoteAgents.Web` namespace for now: renaming it to
> `ABox.Client` is coupled to the cross-repo `RemoteAgents.Contracts` → `ABox.Contracts`
> rename, which the orchestrator repo must drive first. See `plans/abox-rebrand.md`.

## Build & run

```
dotnet build ABox.Client.slnx
dotnet test  ABox.Client.slnx
dotnet watch --project src/ABox.Morph.Demo    # showcase on :5210, hot reload
```

All build conventions (net10.0, nullable, warnings-as-errors) and the single
`/artifacts` output sink live in `Directory.Build.props`.
