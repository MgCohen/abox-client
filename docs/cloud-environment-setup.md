# Cloud environment setup (Claude Code on the web)

How to make **Claude Code on the web** sessions able to build and test the client on their own —
so cloud agents aren't blocked on a manual NuGet restore.

## The problem

Cloud sessions start from a fresh clone with the .NET SDK available, but they **can't restore the
private `ABox.Api` package** from GitHub Packages. `nuget.config` authenticates the `github-abox`
feed with `%GH_TOKEN%`, and in a cloud session `GH_TOKEN` is a *proxy sentinel* (the egress proxy
swaps it for the real token on git / GitHub-MCP flows, but **not** on NuGet's Basic-auth to the
registry). So restore returns `401` and no client build/test is possible. Local machines and CI are
unaffected — they have a real token. See [shared-contracts.md](shared-contracts.md).

## The fix — two things in the cloud environment settings

Both live in the environment settings dialog at **claude.ai/code** (cloud icon → select your
environment → settings/gear). There is **no dedicated secrets store yet**: environment variables
*and* the setup script are visible to anyone who can edit the environment — so use a **minimal-scope
token**, not a broad PAT.

### 1. Environment variable

In the **Environment variables** field (`.env` format, **one per line, no quotes** — quotes are
stored literally):

```
GH_PACKAGES_TOKEN=<a fine-grained token with read:packages only>
```

`read:packages` is all that's needed; keep the scope minimal and rotate freely.

### 2. Setup script

In the **Setup script** field, delegate to the version-controlled script (so the logic evolves
through PRs, and the dashboard holds only a stable one-liner):

```bash
bash scripts/cloud-restore.sh || true
```

`|| true` matters: a non-zero setup script **fails the whole session start**, so a transient
restore hiccup must not block the session.

## What the script does

[`scripts/cloud-restore.sh`](../scripts/cloud-restore.sh) restores every project **listed in the
solution** (`dotnet sln ABox.Client.slnx list`), skipping the **MAUI native head** (it needs the
maui/android workloads, which aren't installed in cloud — detected by `<UseMaui>`, not a hardcoded
path). It feeds the real token to `dotnet` via `GH_TOKEN`, exported only inside the script's own
process so the session's `GH_TOKEN` sentinel is never disturbed.

Because the project list comes from the solution, **new or renamed projects are picked up
automatically** — no edits to the script or the dashboard when the solution grows.

## Caching & lifecycle

- The setup script runs on the **first** session in an environment; the filesystem (including the
  restored `~/.nuget/packages`) is then **snapshotted and reused**, so later sessions start
  restore-ready without re-running it.
- It **re-runs** when you change the setup script or the environment's allowed hosts, or after the
  cache expires (~7 days). Resuming an existing session never re-runs it.
- After restore, build/test specific projects with `--no-restore` (e.g.
  `dotnet build src/ABox.Client.Web --no-restore`); avoid the `.slnx`, which pulls in the MAUI head.

## Verifying

Start a **fresh** cloud session (changing the env settings invalidates the cache, so the script
re-runs) and confirm the client builds:

```
dotnet build src/ABox.Client.Web --no-restore
dotnet test  tests/ArchTests --no-restore
```
