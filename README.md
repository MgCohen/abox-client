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
  ABox.Client.Ui/    the product UI — ONE shared Razor Class Library (pages, layout, API client)
  ABox.Client.Web/   web head: Blazor WASM host for ABox.Client.Ui  (→ http://localhost:5210)
  ABox.Client.Maui/  mobile + PC head: MAUI Blazor Hybrid host (android/ios/maccatalyst/windows)
  Web/               an earlier product UI client  — PARKED, kept as reference, see below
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

### The client app: one UI, three heads

`ABox.Client.*` is the real client, built on the cross-platform base tech proven in
the orchestrator repo's `spikes/maui-shell` (the same Morph Razor + CSS renders and
animates unchanged in web/WASM, Windows-native/WebView2, and Android-native). All UI
lives once in **`src/ABox.Client.Ui`** (a Razor Class Library, organized into feature
slices + a shared `Core/` — see [`docs/client-architecture.md`](docs/client-architecture.md));
the thin per-platform heads —
**`ABox.Client.Web`** (Blazor WASM) and **`ABox.Client.Maui`** (MAUI Blazor Hybrid) —
only own the host bootstrap (HTTP base address, Morph services, HTML shell). Adding a
head is a new project that references the RCL — never a UI rewrite.

The first feature is the project list, consumed live from `ABox.Server`'s
`GET /projects` (`http://localhost:5179`). The `ProjectDto` is local for now but
isolated in `ABox.Client.Ui/Contracts/` so a published `ABox.Projects.Contracts`
package/DLL can replace it with a single reference swap.

> `ABox.Client.Maui` carries a local `Directory.Build.props` on purpose: the root
> props pins a singular `net10.0` TFM that breaks MAUI multi-targeting, so the MAUI
> head shadows it (and re-points output at `/artifacts`). The RCL and web head inherit
> the root props normally.

### `spike/web` — retired SPA prototype (reference only)

`spike/web` is the original product Blazor WASM client, moved from the orchestrator
repo as unfinished scaffolding. It was written against a unified `RemoteAgents.Contracts`
assembly that was never authored, and has since been **superseded by the real client,
`ABox.Client.Ui`** (the shared RCL behind the three heads). It is kept only as
historical reference — excluded from `ABox.Client.slnx`, never built, and parked under
`spike/` (not `src/`) so it doesn't read as live source. To drop it entirely, delete the
folder. See `spike/web/README.md`.

## Build & run

```
dotnet build ABox.Client.slnx
dotnet test  ABox.Client.slnx
dotnet watch --project src/ABox.Morph.Demo    # Morph showcase on :5210, hot reload

# The client app (needs ABox.Server's /projects on :5179 for live data):
dotnet run   --project src/ABox.Client.Web                              # web head → :5210
dotnet build src/ABox.Client.Maui -f net10.0-windows10.0.19041.0 -t:Run # PC head (native window)
dotnet build src/ABox.Client.Maui -f net10.0-android -t:Run            # mobile head (emulator)
```

> The solution includes `ABox.Client.Maui`, so a bare `dotnet build`/`dotnet test`
> also builds its native targets (android always; windows on Windows). For a tight
> Morph-only loop, build the specific project instead. For an Android emulator run,
> point `MauiProgram.DefaultHostBaseAddress` at `http://10.0.2.2:5179/` (the emulator's
> alias for the host's `localhost`).

All build conventions (net10.0, nullable, warnings-as-errors) and the single
`/artifacts` output sink live in `Directory.Build.props`.
