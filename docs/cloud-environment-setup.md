# Cloud environment setup (Claude Code on the web)

How to make **Claude Code on the web** sessions able to build and test the client on their own —
so cloud agents aren't blocked on a manual NuGet restore.

## The problem

Cloud sessions start from a fresh clone with the .NET SDK available, but they **can't restore the
private `ABox.Api` package** from GitHub Packages until a credential is registered. `nuget.config`
holds no credential for the `github-abox` feed: each machine registers one in its user-level NuGet
config. A fresh cloud session has none, and its `GH_TOKEN` is a *proxy sentinel* (the egress proxy
swaps it for the real token on git / GitHub-MCP flows, but **not** on NuGet's Basic-auth to the
registry). So restore returns `401` and no client build/test is possible. Local machines and CI
register a real token. See [shared-contracts.md](shared-contracts.md).

## Why the restore can't live in the dashboard *setup script*

The obvious place — the environment's **Setup script** field — does **not** work for this restore,
and we verified it empirically. A boot-time probe (the setup script writing what it sees to a file
that survives into the session) reported:

```
pwd=/home/user                 # setup runs OUTSIDE the repo checkout (repo is /home/user/abox-client)
GH_PACKAGES_TOKEN_len=0        # environment variables are NOT injected into the setup-script phase
script_present=NO              # so scripts/cloud-restore.sh isn't even reachable there
```

Two independent blockers, neither fixable from the dashboard:

1. **No token at setup time.** Environment variables are injected into the *interactive session*
   (where `GH_PACKAGES_TOKEN` is present), **not** into the setup-script process. So even if the
   script found the repo, `dotnet restore` would `401`.
2. **No repo at the setup cwd.** The setup script runs from `/home/user`, not the repo root.

This matches the official guidance: a *setup script* is for installing things the cloud lacks but
your laptop has (a language runtime, a CLI tool); **repo-dependent dependency restore** (their
example is `npm install`) belongs **in-session**, after the repo is checked out and the env vars
exist.

## The fix — two pieces

### 1. Environment variable (dashboard)

In the environment settings dialog at **claude.ai/code** (cloud icon → select your environment →
gear), **Environment variables** field (`.env` format, **one per line, no quotes** — quotes are
stored literally):

```
GH_PACKAGES_TOKEN=<a fine-grained token with read:packages only>
```

`read:packages` is all that's needed. There is **no dedicated secrets store yet** — this value is
visible to anyone who can edit the environment — so use a **minimal-scope** token, never a broad
PAT, and rotate freely.

### 2. Setup script (dashboard) — SDK + git only, **not** the restore

Keep the setup script for what it *can* do at boot without the repo or a token:

```bash
#!/bin/bash
export DEBIAN_FRONTEND=noninteractive
SUDO=""; [ "$(id -u)" -ne 0 ] && SUDO="sudo"
$SUDO apt-get update || true
$SUDO apt-get install -y dotnet-sdk-10.0 git-lfs
dotnet --version
git config --global user.name  "ABox-Agent"
git config --global user.email "294015314+ABox-Agent@users.noreply.github.com"
```

The SDK install is cached via the environment snapshot, so it's paid once. **Do not** add
`bash scripts/cloud-restore.sh` here — per the section above it silently no-ops (no repo, no token).

### 3. The restore — run it *in-session*

The restore has to happen after the session starts. [`scripts/cloud-restore.sh`](../scripts/cloud-restore.sh)
does the work: it enumerates the solution's projects (`dotnet sln ABox.Client.slnx list`), skips the
**MAUI native head** (needs workloads absent in cloud — detected by `<UseMaui>`, not a path), and
registers the real token (`GH_PACKAGES_TOKEN`) as the user-level NuGet credential for `github-abox`.
It never reads or changes the session's `GH_TOKEN` sentinel. Because the project list comes from the solution,
new or renamed projects are picked up automatically.

Two triggers are wired, and they reinforce each other:

- **SessionStart hook (committed, fully automatic).** [`.claude/settings.json`](../.claude/settings.json)
  registers a `SessionStart` hook → [`.claude/hooks/session-start.sh`](../.claude/hooks/session-start.sh),
  which runs the restore at session start *before the agent acts*. It is **cloud-guarded**
  (`[ "$CLAUDE_CODE_REMOTE" = "true" ]`) so local sessions — which already have a real token via
  `gh` — no-op. Verbose restore output goes to `~/cloud-restore.log`; the hook prints a one-line
  summary so it doesn't flood the session context.

  > Note: committing `.claude/settings.json` is an *agent-self-modification* action that Claude
  > Code's auto mode blocks by default — it was added with operator approval. Editing the hook
  > later needs the same.

- **Agent-driven (belt-and-suspenders).** `CLAUDE.md` also tells the agent to run
  `bash scripts/cloud-restore.sh` before its first cloud build, so the restore still happens even
  in a context where the hook didn't (e.g. a checkout predating this change).

## Verifying

Start a **fresh** cloud session, then run a restore-enabled build (do **not** use `--no-restore` —
`project.assets.json` is per-checkout and won't exist on a fresh clone):

```
bash scripts/cloud-restore.sh          # if not already run by a hook
dotnet build src/ABox.Client.Web       # WITH restore
dotnet test  tests/ArchTests
```

A green build means the token + in-session restore are working. A `401` /
"unable to load the service index for source github-abox" means the `GH_PACKAGES_TOKEN` env var is
missing or the restore didn't run.
