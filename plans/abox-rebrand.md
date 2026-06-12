# Rebrand plan: `web` → `ABox.Client`

Brand: **A.Box** (display) / `ABox` (identifier — no literal dot in repos, solutions,
namespaces). This repo is the **client tier**; the sibling backend repo becomes
`ABox.Server`. `RemoteAgents` → `ABox` everywhere.

## Status (2026-06-12)

- ✅ **Section A (brand identity) — done.** `Web.slnx` → `ABox.Client.slnx`; README,
  `Directory.Build.props`, and the ArchTests harness (`SourceTree` marker, `ABox.*`
  production glob) all rebranded. Solution builds green, 14 tests pass.
- ✅ **Section C (Morph) — done, as `ABox.Morph`** (not `ABox.Client.Morph`). Morph is a
  standalone, theme-agnostic library, so it stays a top-level `ABox.` sibling rather than
  nesting under the client tier — and won't need re-namespacing if it graduates to its own
  repo. Folders/projects renamed `src/ABox.Morph`, `src/ABox.Morph.Demo`,
  `tests/ABox.Morph.Tests`, `tests/ABox.Morph.Browser`; namespaces `Morph`/`MorphDemo` →
  `ABox.Morph`/`ABox.Morph.Demo`; `_content/Morph/*` → `_content/ABox.Morph/*`.
- ⛔ **Section B (the SPA `RemoteAgents.Web` → `ABox.Client`) — deferred.** Blocked on the
  cross-repo `RemoteAgents.Contracts` → `ABox.Contracts` rename (the orchestrator repo must
  drive it first). `src/Web` stays parked and excluded; revisit when the first contract
  assembly / endpoint arrives (see `contract-dlls-to-web.md`).

> **Note on scope reality below:** §"two separate code bodies" was written when the SPA was
> the gitignored `apps/Web` staging copy. The repo was since flattened — it is now the
> **tracked** `src/Web`. The cross-repo Contracts coupling (and thus the B deferral) is
> unchanged; only the path/tracked-state framing is updated.

## Scope reality — two separate code bodies

- **Tracked**: Morph library + `Morph.Demo` + `Morph.Tests` (namespace `Morph` /
  `MorphDemo`). No `RemoteAgents` references — standalone component lib. Rebrand
  here is **prose only**.
- **Gitignored**: `apps/Web` — the *actual* client SPA, namespace `RemoteAgents.Web`,
  referencing `RemoteAgents.Contracts` (which lives in the **main repo**). Its
  `.editorconfig` marks it "pending relocation." This is the project that becomes
  **`ABox.Client`**.

So "rebrand this repo to ABox.Client" = this repo *is* the client tier (Morph lib +
the Web SPA), and the SPA project takes the `ABox.Client` name/namespace.

## A. Workspace / brand identity (tracked) — safe, no build impact

1. **README.md** — "front-end of the Unity-agent platform" → "the client tier of
   **A.Box**" (`ABox.Client`); mention sibling `ABox.Server`.
2. **`Web.slnx` → `ABox.Client.slnx`** — rename file; project paths unchanged.
3. **Directory.Build.props** — comment "web UI workspace" → "A.Box client workspace".
4. **.gitignore** — trivial comment only; no real change.

## B. The SPA: `RemoteAgents.Web` → `ABox.Client` (gitignored `apps/Web`)

5. Rename `RemoteAgents.Web.csproj` → `ABox.Client.csproj` (optionally folder
   `apps/Web` → `apps/ABox.Client`).
6. `RootNamespace`: `RemoteAgents.Web` → `ABox.Client`.
7. Namespace decls in `Api/*.cs` (`WebJson`, `HostApiClient`, `FlowStreamClient`):
   `RemoteAgents.Web.Api` → `ABox.Client.Api`.
8. Usings in `Program.cs` and `_Imports.razor`: `RemoteAgents.Web*` → `ABox.Client*`.
9. `Properties/launchSettings.json` — profile key `RemoteAgents.Web` → `ABox.Client`.
10. `apps/Web/.editorconfig` — update the "pending relocation" comment.
11. ⚠️ **Cross-repo coupling — leave until main repo renames first**:
    `@using RemoteAgents.Contracts`, `using RemoteAgents.Contracts` (in
    `HostApiClient`/`FlowStreamClient`), and `ProjectReference ..\RemoteAgents.Contracts\...`.
    Contracts lives in the main repo and becomes `ABox.Contracts` *there*. Renaming
    here before that breaks the build.

## C. Morph → `ABox.Morph` ✅ DONE

Originally deferred as "high churn, low value," but pulled in: Morph joins the brand as a
top-level `ABox.Morph` (kept a sibling of `ABox.Client`/`ABox.Server`, **not** nested under
the client — it's standalone and theme-agnostic). The rename was purely mechanical (Morph has
zero `RemoteAgents` coupling): namespace/assembly `Morph`→`ABox.Morph`, `MorphDemo`→
`ABox.Morph.Demo`, `Morph.Tests`→`ABox.Morph.Tests`, the browser suite →`ABox.Morph.Browser`,
and the `_content/Morph/*` static-asset paths →`_content/ABox.Morph/*`. Type names
(`MorphStage`, `MorphLayout`, …), the `.morph-*` CSS classes, `morph.js`, and the
`morph.bundle.css` filename are unchanged — only namespaces/assemblies/asset-roots moved.

**ArchTests coupling that had to move with it:** `ArchitectureModel`'s production-assembly
glob `Morph*.dll` → `ABox.*.dll`, and `SourceTree`'s repo marker `Web.slnx` →
`ABox.Client.slnx`. The `ArchTests` harness assembly deliberately stays brand-free (an
`ABox.ArchTests` name would match the `ABox.*` production glob).

## Gotchas

- `apps/Web` is gitignored and can't build standalone here (no Contracts present) —
  it's a staging copy. Main repo is its source of truth; rebrand it there and re-sync
  rather than editing this copy in isolation.
- The "root src/ namespace law" (IDE0130) and "leaving the repo" comments in
  `Morph.csproj` and `apps/Web/.editorconfig` are artifacts of the monorepo split —
  reconcile once names settle.

## Impact scan on the main repo (RemoteAgents → ABox) — NOT touched, assessed only

Inferred from references leaking into this repo:

- **Every `RemoteAgents.*` namespace** → `ABox.*` — at minimum `RemoteAgents.Contracts`
  and the API host (the `HostApiClient` / `HostBaseAddress` / `localhost:5179`
  references imply a Host/Server project → `ABox.Server`).
- **Project + folder + `.csproj` renames** for each, plus the solution file.
- **The namespace-matches-folder law (IDE0130)** — renaming the root namespace
  cascades to every file; per-project opt-outs (Morph, Web) need matching updates.
- **NuGet/package ids, `InternalsVisibleTo`, ProjectReferences** across the solution.
- **The staging copy of `apps/Web`** here — coordinate so the two don't diverge.
- **CI/CD, Docker, launch profiles, any `RemoteAgents` string in configs/URLs.**

Net: this repo is a ~1-hour prose-and-one-project rename; the main repo is a
solution-wide find/replace + folder moves that should drive the `Contracts`/`Server`
naming **first**, since this repo depends on those names.

## Recommended order

1. Do **Section A** now (safe, tracked).
2. Stage **Section B** until `RemoteAgents.Contracts` is renamed in the main repo.
3. Leave **Morph** (Section C) as-is.
