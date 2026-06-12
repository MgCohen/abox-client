# Architecture rules

The rule book. Each `### ` header **is** a rule, stated as the constraint itself, and is the **single
source of truth** for it; a `[Rule("<header>")]` test in this project enforces it, and `RuleBookTests`
fails the build if a header has no test or a test cites no header. The bullets under a rule carry its
rationale. To add a rule: append a `### ` block here and its tagged test in `RuleTests.cs` or
`StructureTests.cs`. Categories are resolved to types by namespace convention in `ArchitectureModel`.

The live rules today are the filesystem structure guards below. The reference-graph (layer-dependency)
rules from the orchestrator repo are deliberately omitted: this workspace has no layered architecture yet.
They return as the code they govern lands (contracts pulled in, a shell + component libraries, real
layers); `RuleTests` + `ArchitectureModel`'s bands are the empty scaffold waiting for them.

---

### Every project sits directly under src
- **Why:** The workspace is flat — one folder per project (`src/<Name>/<Name>.csproj`): libraries, their
  demos, and the client side by side, no `apps/` or `samples/` buckets. A project nested deeper has
  slipped back into the bucketed layout this structure replaced.
- **How:** A filesystem scan (`SourceTree.NonFlatProjects`) — every `*.csproj` under `src/` must be
  exactly one folder deep. Sees projects on disk whether or not they compile, so the parked `src/Web` is
  governed too.

### No build output lives under src or tests
- **Why:** `UseArtifactsOutput` + a **pinned** `ArtifactsPath` centralize every project's bin/obj into the
  repo-root `/artifacts`. A `bin`, `obj`, or `artifacts` folder under `src/` or `tests/` means a project
  escaped the root `Directory.Build.props`.
- **How:** A filesystem scan (`SourceTree.StrayBuildOutput`) over `src/` and `tests/`, reporting the
  top-most offending folder. The output is gitignored and so invisible to any reference graph — only a
  disk scan can catch it.
