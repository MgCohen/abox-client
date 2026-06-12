# Feature-contract DLLs → web

**Status:** plan only — not started. Source of truth for this workstream.
**One line:** every feature in the orchestrator repo exposes a `<Feature>.Contracts`
leaf assembly; build each to a DLL; **this repo** references those DLLs locally
(single dev, no feed) so `apps/Web` can compile against the real wire types.

> Cross-repo plan. "This repo" = `web` (`C:\Unity\web`). "The orchestrator repo" =
> `remote-unity-agents` (`C:\Unity\remote-unity-agents`), where the features and
> their contract source live. Do **not** touch the orchestrator's `main` checkout.

## Where we are

- This repo holds the UI extracted from the orchestrator repo. `Morph` works;
  **`apps/Web` is parked** — it does not compile.
- `apps/Web` was scaffolded against a unified `RemoteAgents.Contracts` assembly
  **that was never authored**. That baseline is gone for good; it only ever
  existed under the orchestrator repo's `prototype/`.
- The replacement is **per-feature contract leaves.** The pilot is
  `RemoteAgents.Git.Contracts` (uncommitted WIP on the orchestrator's `main`
  checkout). Its *structure is canonical*; its file contents are not yet reviewed.

## Goal

Make `apps/Web` build against feature-contract DLLs produced by the orchestrator
repo, referenced here as plain DLLs. No NuGet feed, no versioning — one dev, one
machine. Un-park `apps/Web` once the contracts it consumes exist as DLLs.

## The model — a per-feature contract leaf (Git template)

In the orchestrator repo, one feature = one `Contracts/` leaf, shared by that
feature's use-case slices:

```
src/Features/Git/
  Contracts/   RemoteAgents.Git.Contracts.csproj   ← bare SDK project, NO refs
    IPullRequests.cs        port interface          ns RemoteAgents.Features.Git.Contracts
    PullRequestDto.cs       DTO
  PrList/      → ProjectReference ..\Contracts
  PrOps/       → ProjectReference ..\Contracts
  Module/      → Contracts + every slice
```

The leaf is **dependency-free** (port interfaces + DTOs only). That is what makes
it cheap to publish and safe for the browser/WASM client to reference.

## Where the DLL actually lives (the gotcha)

The orchestrator repo sets `UseArtifactsOutput=true` with a pinned `ArtifactsPath`.
So the build output is **not** beside the source:

| Thing | Path (in the orchestrator repo) |
|---|---|
| Source | `src/Features/<F>/Contracts/RemoteAgents.<F>.Contracts.csproj` (+ `.cs`) |
| Built DLL | `artifacts/bin/RemoteAgents.<F>.Contracts/<config>/RemoteAgents.<F>.Contracts.dll` |

`artifacts/` is gitignored. The refresh step copies **from** that path. A pure
leaf's output folder holds essentially just its own DLL — no transitive deps to
chase.

## Consumption mechanism (this repo)

```
contracts/                         ← the DLL drop
  RemoteAgents.Git.Contracts.dll
  RemoteAgents.Flows.Contracts.dll
apps/Web/RemoteAgents.Web.csproj   → <Reference> + <HintPath> into ..\..\contracts
tools/refresh-contracts.ps1        ← copies DLLs from the orchestrator's artifacts/
```

`apps/Web.csproj` references each contract DLL directly:

```xml
<ItemGroup>
  <Reference Include="RemoteAgents.Flows.Contracts">
    <HintPath>..\..\contracts\RemoteAgents.Flows.Contracts.dll</HintPath>
  </Reference>
</ItemGroup>
```

`tools/refresh-contracts.ps1` (sketch): for each known contract, copy
`$orchestrator/artifacts/bin/RemoteAgents.<F>.Contracts/<config>/RemoteAgents.<F>.Contracts.dll`
→ `contracts/`. Run it after building the contracts; `apps/Web` then builds against
the latest. The orchestrator repo path is a script parameter (default the sibling
`..\remote-unity-agents`).

## What `apps/Web` actually consumes — and why this is design work

The DTOs `apps/Web` uses are scattered across three homes in the orchestrator repo
today, and only one is a feature-level type:

| Type | Today (orchestrator repo) | Kind |
|---|---|---|
| `FlowInfo` | `src/Features/Flows/Catalog/FlowInfo.cs` | feature |
| `StartRunRequest`, `StartRunResponse` | `src/Features/Flows/Start/StartRunRequest.cs` | feature |
| `OperationDto` | `src/Domain/Flow/Operations/OperationDto.cs` | **domain** |
| `FlowSnapshot` | `src/Domain/Flow/FlowSnapshot.cs` | **domain** |
| `ProjectInfo` | nowhere in `src/` (prototype only) | **missing** |

So a `Flows.Contracts` leaf can't just "move embedded DTOs." It has to:

1. **Decide the wire surface.** `OperationDto` and `FlowSnapshot` are *domain*
   types. A clean contract owns its **own** DTO records (decoupled from domain),
   and the Host maps domain → contract DTO at the API boundary. Otherwise the
   contract leaf gains a dependency on `Domain` and stops being a leaf.
2. **Author `ProjectInfo`** (and confirm `FlowInfo`/`StartRun*` shapes) as
   contract records.
3. **Relocate** the feature-level DTOs into the leaf and repoint the slices.

This is the part the "files not reviewed" caveat covers — the exact records are
a design call, not a mechanical move.

## Structure note: Flows is ONE feature

Mirroring Git (one `Git.Contracts` shared by `PrList`/`PrOps`), the Flows feature
gets **one** `src/Features/Flows/Contracts/RemoteAgents.Flows.Contracts.csproj`,
shared by the `Start`/`Get`/`List`/`Watch`/`Catalog`/`Definitions` slices — not a
contract per slice.

## Rollout

- **Phase 0 — template settles (orchestrator repo, owned elsewhere).**
  `RemoteAgents.Git.Contracts` lands/commits on `main`. Treated here as the
  canonical shape; not this plan's to commit. Do not touch `main`.
- **Phase 1 — web mechanism (this repo).** Add `contracts/`,
  `tools/refresh-contracts.ps1`, and the `<Reference>` convention. Prove the
  pipeline end-to-end with the one DLL that exists (`RemoteAgents.Git.Contracts`),
  even though `apps/Web` doesn't use it.
- **Phase 2 — author `Flows.Contracts` (orchestrator repo).** Create the leaf,
  decide + author the wire DTOs (the table above), relocate feature DTOs, repoint
  the Flows slices + Module. Keep it a true leaf (no `Domain` ref).
- **Phase 3 — un-park `apps/Web` (this repo).** Build `Flows.Contracts` → refresh
  DLL into `contracts/` → reference from `apps/Web` → fix its `using` (today's
  `using RemoteAgents.Contracts` becomes `RemoteAgents.Features.Flows.Contracts`)
  → add `src/Web` back into `ABox.Client.slnx` → build green.

## Open decisions

1. **`contracts/` — commit the DLLs or gitignore + regenerate?** Committing makes
   `apps/Web` self-contained (builds without the orchestrator repo present);
   gitignoring keeps binaries out of git but requires running the refresh script
   first. Single-dev-local leans toward committing for simplicity.
2. **Build config for the "published" DLL** — `debug` or `release`? The `<config>`
   segment in the artifacts path depends on it; the refresh script and HintPath
   must agree.
3. **Wire-DTO ownership** — do `OperationDto`/`FlowSnapshot` get contract-owned
   copies (recommended; keeps the leaf dependency-free), or does the contract take
   a `Domain` reference (rejects the leaf model)?
4. **`ProjectInfo` shape** — author fresh; confirm against the Host's `projects`
   endpoint.
