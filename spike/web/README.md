# spike/web — retired SPA prototype

The original product Blazor WASM client, moved here from the orchestrator repo as unfinished
scaffolding. **It is superseded by the real client, `src/ABox.Client.Ui`** (the shared RCL behind
the three heads). Kept only as historical reference — **to remove it entirely, delete this whole
folder.** Nothing in `src/` references it, and it is excluded from `ABox.Client.slnx`, so it never
builds.

## Why it never compiled

It was written against a unified `RemoteAgents.Contracts` assembly that was **never authored** — its
`using RemoteAgents.Contracts` resolves to nothing, and the DTOs it needs (`ProjectInfo`, `FlowInfo`,
`StartRunRequest`, `StartRunResponse`, `OperationDto`, `FlowSnapshot`) only ever existed in the old
orchestrator prototype. The client was rebuilt from scratch as `ABox.Client.Ui` (vertical-slice
features + stub-first command center) rather than un-parking this, and the wire contracts are now
vendored as DLLs under `lib/contracts/` (see `docs/shared-contracts.md`).

## Historical naming

The folder keeps its original `RemoteAgents.Web.csproj` name and `RemoteAgents.Web` namespace on
purpose — it predates the A.Box rebrand and is frozen as a reference artifact, so renaming it would
be churn for no gain. The live code (client and server) carries no `RemoteAgents` names.

## What's worth salvaging

If anything here is still useful, it's the `Api/` clients (`HostApiClient`, `FlowStreamClient`,
`WebJson`) and the `Pages/` (`RunHistory`, `RunView`) as a sketch of the flow-run UI — read them for
ideas, but build against `ABox.Client.Ui`'s slice architecture (`docs/client-architecture.md`), not
this.
