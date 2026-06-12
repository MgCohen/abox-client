# Architecture tests

A 1-1 port of the orchestrator repo's arch-test harness — same files, same base machinery — with its
RemoteAgents-specific rules removed and paths renamed. The structure is in place; the rule book is empty.
Add rules as this workspace grows the code they govern.

## Layout

Files are grouped by role, not by C# kind:

- **`Fixtures/`** (`rules.md`) — the spec: the architecture rules in natural language. Empty today.
- **`Support/`** (`ArchitectureModel.cs`, `SourceTree.cs`, `RuleBook.cs`, `RuleAttribute.cs`) — the
  harness: the loaded-architecture model + layer allow-graph (bands empty), the on-disk project tree, the
  rule-book reflection, and the `[Rule]` attribute. No tests here.
- **`Tests/`** (`RuleTests.cs`, `StructureTests.cs`, `RuleBookTests.cs`) — the `[Fact]`s: the
  reference-graph assertions and the filesystem placement assertions (both empty skeletons), plus the
  rule↔test drift guard (live).

## How it fits together

- **`Fixtures/rules.md`** is the **single source of truth** — each `### ` header *is* a rule; the bullets
  under it carry the rationale. There are none yet.
- **`Tests/RuleTests.cs`** + **`Tests/StructureTests.cs`** each carry one `[Rule("<header>")]` test per
  block — the executable assertion. Empty skeletons today.
- **`Tests/RuleBookTests.cs`** (live) fails if a block has no test, a test cites a missing/renamed block,
  or a rule is tested twice. With an empty rule book it passes honestly — zero headers, zero tests.
- **`Support/ArchitectureModel.cs`** loads the production assemblies and defines the layer bands by
  namespace convention. The bands and allow-graph are empty until a layered architecture lands; the
  scaffolding (`Band`, `Layer`, `ForbiddenEdges`, the home-folder helpers) is kept so a rule can be added
  without rebuilding the harness.

## How to extend

| Want to… | Do this |
|----------|---------|
| Add a structure rule | append a `### ` block to `Fixtures/rules.md`, add a `[Rule("<that name>")]` test in `StructureTests.cs` that asserts over `SourceTree` |
| Add a reference-graph rule | define the band(s) + `Layer` entries in `ArchitectureModel.cs`, append a `### ` block to `rules.md`, add a `[Rule]` test in `RuleTests.cs` |
| Add a production library | **nothing** — the csproj globs `src\**\*.csproj` (Demo + parked Web excluded), so a new project is discovered and its dll loaded automatically |

## Brand / rename mapping

- Repo-root marker `RemoteAgents.slnx` → **`ABox.Client.slnx`** (`SourceTree`).
- Production-assembly prefix `RemoteAgents.*` → **`ABox.*`** (`ArchitectureModel`); every production
  library shares the `ABox.` prefix, so the glob widens to new libraries automatically.
- The harness assembly stays **`ArchTests`** (brand-free on purpose): naming it `ABox.ArchTests` would
  match the `ABox.*` production glob and load the test harness into its own production graph.

## Companion (not a test here)

**Namespace matches folder** is the SDK analyzer **IDE0130** at compile time, scoped to `src/`. The
orchestrator wires it in `/.editorconfig`; here `src/Web/.editorconfig` already opts out (it keeps its
`RemoteAgents.Web` namespace under a bare `Web/` folder), but the root opt-in isn't wired yet.
