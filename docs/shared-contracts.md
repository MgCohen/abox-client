# Shared contracts: server → client (how-to)

The client consumes the **ABox.Server**'s wire DTOs (`ProjectDto`, etc.) as
**vendored DLLs** committed under [`lib/contracts/`](../lib/contracts/). This means
the client builds with no server checkout, and refreshing the contracts is one command.

- **Server:** `C:\Unity\A.Box-server` — each shareable contract is its own
  zero-dependency project named `*.Contracts.csproj` under `src/Features/<Feature>/Contracts/`.
- **Sync tool:** [`tools/sync-contracts.ps1`](../tools/sync-contracts.ps1)
- **Wiring:** `ABox.Client.Ui.csproj` references `lib/contracts/*.dll` via a **glob**, so
  new contract assemblies are picked up automatically — no project edits.

---

## TL;DR

```pwsh
pwsh tools/sync-contracts.ps1     # rebuild + re-vendor the server contracts, then verify
git add lib/contracts/ && git commit
```

Whenever the server's contracts change, **re-sync and commit `lib/contracts/`.** A stale
vendored DLL surfaces as a *runtime* JSON mismatch, not a compile error — this is the only
sharp edge, and the re-sync ritual is the guard.

---

## What the sync script does

`pwsh tools/sync-contracts.ps1` runs the whole flow:

1. **Discovers** every `*.Contracts.csproj` under the server's `src/` (by convention — no
   hardcoded list).
2. **Builds** each in Release.
3. **Syncs** the resulting `*.dll` into `lib/contracts/` (true sync — a contract removed on
   the server is removed here too).
4. **Stamps** `lib/contracts/manifest.json` with each assembly's version and the server
   commit it was built from (for drift audits).
5. **Verifies** with a client build, so it returns green/red.

Flags:

| Flag | Effect |
|------|--------|
| `-ServerPath <path>` | Point at a server checkout other than `C:\Unity\A.Box-server`. |
| `-SkipBuild` | Don't rebuild the server; vendor whatever is already in its `artifacts/`. |
| `-NoVerify` | Skip the final client build. |

---

## Case 1 — An existing contract changed

*e.g. the server adds a field to `ProjectDto`.*

1. **Sync:** `pwsh tools/sync-contracts.ps1`
2. **Fix any compile errors.** If your client code uses the changed shape, the verify build
   points at the exact spots. Edit as normal.
3. **Commit** `lib/contracts/` (+ any code you touched) and open a PR.

No csproj or wiring changes — ever — for a shape change.

---

## Case 2 — The server adds a brand-new feature

*e.g. a new `ABox.Widgets.Contracts` with `WidgetDto`, and the client needs it.*

1. **Sync:** `pwsh tools/sync-contracts.ps1`
   The script **auto-discovers** the new `*.Contracts.csproj`, builds it, and drops
   `ABox.Widgets.Contracts.dll` into `lib/contracts/`. The glob reference picks it up — **no
   csproj edit.** The DLL is now referenced and present, but nothing uses it yet.
2. **Write the client code that consumes it** (the only manual part — ordinary coding):
   - Add a typed client in the feature's slice, e.g.
     [`src/ABox.Client.Ui/Features/Widgets/WidgetsApiClient.cs`](../src/ABox.Client.Ui/Features/Widgets/WidgetsApiClient.cs)
     with a `GetWidgetsAsync()` (see [`docs/client-architecture.md`](client-architecture.md)
     for the feature-slice layout).
   - Add `using ABox.Features.Widgets.Contracts;` in any C# file that names `WidgetDto`
     (or `@using ABox.Features.Widgets.Contracts` in
     [`src/ABox.Client.Ui/_Imports.razor`](../src/ABox.Client.Ui/_Imports.razor) if a
     `.razor` page uses it).
   - Build the page/component you need.
3. **Verify:** `dotnet build ABox.Client.slnx` (or just re-run the script — its last step is
   the verify build).
4. **Commit** `lib/contracts/` (new DLL + updated manifest) **and** your new client code, then
   open a PR.

---

## Mental model

- **Plumbing is done once and never repeats.** Script + glob reference mean a new feature DLL
  needs *no* infrastructure change — it just appears after a sync.
- **The only per-feature work is using the new type** — a `using` and the code that calls it,
  same as adding any class anywhere.
- **Runtime is automatic.** `<Private>true</Private>` on the glob reference copies each
  vendored DLL into every head's output (Web, MAUI-Windows, MAUI-Android); a WASM client
  loads it in-browser.

## Conventions & gotchas

- **Namespaces are the server's.** Client code binds to `ABox.Features.<Feature>.Contracts`,
  not a local namespace. There is no local DTO mirror to keep in sync.
- **Heads stay thin.** Only the shared UI (`ABox.Client.Ui`, the RCL) authors
  contract-typed components, so only it imports the contract namespaces. The heads
  (`ABox.Client.Web`, `ABox.Client.Maui`) reference the DLL at runtime but don't import it —
  a bare assembly reference doesn't flow transitively at compile time, and that's fine here.
- **`.dll` is committed, `.pdb` is gitignored.** The contracts are trivial POCOs, so debug
  symbols add churn without value.
- **`manifest.json`** records the server commit each DLL was built from — check it if you
  suspect the client is built against stale contracts.
