# Vendored server contracts

These DLLs are the **shared contract assemblies** from the sibling **ABox.Server**
(`C:\Unity\A.Box-server`) — zero-dependency POCO records (`ProjectDto`, etc.) that
define the wire shapes of the server's HTTP API.

**Do not edit these files by hand.** They are generated. To refresh after the
server's contracts change:

```pwsh
pwsh tools/sync-contracts.ps1
```

That discovers every `*.Contracts.csproj` on the server, builds them, syncs the
DLLs here, stamps `manifest.json`, and runs a client build to prove they compile.

`ABox.Client.Ui.csproj` references everything in this folder via a glob, so a new
contract assembly is picked up automatically — no project edits required. The
`manifest.json` records the server commit each DLL was built from, for drift audits.
