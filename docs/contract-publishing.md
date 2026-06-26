# Contract publishing — sharing DTOs via a versioned NuGet package

How the **server → client** wire contracts (`ProjectDto`, the Inbox records, future DTOs) are
kept in sync from a **single source of truth**, with publishing/fetching/version-checks managed
by automation instead of by hand.

**Status:** design decided 2026-06-25, **not yet built.** Today the client still uses the manual
vendored-DLL sync (`tools/sync-contracts.ps1`) plus hand-mirrored Inbox stubs. This doc is the
target state and the build plan to get there.

**Audience:** whoever owns **ABox.Server** (`C:\Unity\A.Box-server`) and the client repo —
because the work is split across both.

Companion: `server-handoff.md` (§3.3–3.4 reference this doc), `shared-contracts.md` (today's
vendored-DLL mechanism).

---

## Why this, and why a package

Both the client and server are **.NET**. When both ends share a language, the industry standard
is to **share the actual contract types**, not regenerate or hand-copy them:

- **Same repo/solution** → a shared *project reference* (zero infra, can't drift). Not our case —
  the repos are separate.
- **Separate repos** → ship the contract types as a **versioned NuGet package**; the server
  publishes it, the client consumes it. **This is our case.**

> **Why not OpenAPI codegen (NSwag / Kiota)?** That's the standard when the client is a
> *different language* (TypeScript, Python, mobile-native) or you ship an SDK to outsiders. For
> an all-.NET pair it *duplicates* every DTO (generates a clone instead of reusing the shared
> type) — more machinery for less safety. Keep it in pocket only if a non-.NET client appears,
> or purely for live API docs / contract tests (.NET 9+ can emit the OpenAPI doc from code for
> free). It is **not** our DTO-sync mechanism.

### What changes vs today

| | Today (vendored DLLs) | Target (NuGet package) |
|---|---|---|
| Source of truth | server `*.Contracts.csproj` | same |
| Client gets it by | `tools/sync-contracts.ps1` copies DLLs into `lib/contracts/` (committed to git) | `<PackageReference>` restored from a private feed |
| Versioning | none — `manifest.json` stamps a server commit | **SemVer** — the package version *is* the contract version |
| Update trigger | you remember to run the script | **Dependabot opens a PR** when a new version publishes |
| Reproducibility | commit hash in a json file | `packages.lock.json` pins exact resolved version |
| Binaries in git | yes (DLLs committed) | no |
| Auth to consume | none (DLLs are in the repo) | one-time PAT per dev machine (the tax) |

---

## The feed: GitHub Packages (private, free)

A NuGet package is just a `.nupkg` pushed to a *feed*. The feed can be private — **do not use
nuget.org** (that's the public gallery; anyone could pull the contracts).

| Feed | Private? | Cost | Fit |
|---|---|---|---|
| **GitHub Packages** | Yes | Free for private | **Chosen** — both repos already on GitHub Actions; CI auth is free via `GITHUB_TOKEN` |
| Azure Artifacts | Yes | Free ≤2 GB | More machinery than needed |
| nuget.org | **No (public only)** | Free | Wrong tool — would expose the contracts |

The package **never becomes public.**

**The one tax:** a private feed needs auth to *restore*. CI is covered by the built-in
`GITHUB_TOKEN`, but **every dev machine** needs a one-time setup with a GitHub PAT:

```powershell
dotnet nuget add source "https://nuget.pkg.github.com/<owner>/index.json" \
  --name github --username <you> --password <GitHub PAT> --store-password-in-clear-text
```

(This is the thing the committed-DLL approach avoided — DLLs in the repo need no auth and work
offline. It's the price of proper versioning + Dependabot.)

---

## The loop: tag the server → bot opens a client PR → merge

Three decisions, all settled:

1. **Publish: tag-driven** (deliberate releases, not one per commit).
2. **Fetch: Dependabot PR** (automation *with* a review/CI gate, not a silent floating pull).
3. **Version checks: lockfile + SemVer.**

### 1. Publish (server repo)

Push a git tag `vX.Y.Z` → a GitHub Action packs and pushes:

- Version is **auto-derived from the tag** by **MinVer** (or Nerdbank.GitVersioning) — no
  hand-edited `<Version>` in the csproj. Tag `v1.3.0` → package `1.3.0`.
- SemVer convention: **patch** = additive/safe, **minor** = backward-compatible additions,
  **major** = breaking shape change (flag these loudly to the client side).

```yaml
# .github/workflows/publish-contracts.yml  (server repo)
name: publish-contracts
on:
  push:
    tags: ['v*']
jobs:
  publish:
    runs-on: ubuntu-latest
    permissions:
      contents: read
      packages: write
    steps:
      - uses: actions/checkout@v4
        with: { fetch-depth: 0 }          # MinVer needs full history/tags
      - uses: actions/setup-dotnet@v4
        with: { dotnet-version: '10.x' }
      - run: dotnet pack -c Release -o ./nupkg     # packs every IsPackable contracts project
      - run: dotnet nuget push "./nupkg/*.nupkg" \
               --source "https://nuget.pkg.github.com/<owner>/index.json" \
               --api-key ${{ secrets.GITHUB_TOKEN }} --skip-duplicate
```

### 2. Fetch (client repo)

The client references the contracts as a normal package; **Dependabot** watches the feed and
opens a PR when a new version lands. CI runs on the PR, you eyeball the DTO diff, you merge.

```xml
<!-- ABox.Client.Ui.csproj — replaces the lib/contracts/*.dll glob -->
<PackageReference Include="ABox.Features.Projects.Contracts" Version="1.3.0" />
<PackageReference Include="ABox.Features.Inbox.Contracts"    Version="1.3.0" />
```

```yaml
# .github/dependabot.yml  (client repo)
version: 2
registries:
  github-packages:
    type: nuget-feed
    url: https://nuget.pkg.github.com/<owner>/index.json
    token: ${{ secrets.PACKAGES_READ_PAT }}
updates:
  - package-ecosystem: nuget
    directory: "/"
    registries: [github-packages]
    schedule: { interval: daily }
```

### 3. Version checks

Enable lockfiles so the resolved version is pinned reproducibly with a git audit trail:

```xml
<!-- Directory.Build.props or the consuming csproj -->
<PropertyGroup>
  <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
</PropertyGroup>
```

`packages.lock.json` then records the exact contract version; CI restores with
`--locked-mode` to fail on unexpected drift.

---

## Build plan (what to actually do, when ready)

**Server repo:**
- [ ] Mark each contracts project packable: `<IsPackable>true</IsPackable>`, `PackageId`, repo
      metadata (`RepositoryUrl`, `PackageLicenseExpression`, etc.).
- [ ] Add **MinVer** (`<PackageReference Include="MinVer" PrivateAssets="all" />`) for
      tag-driven versioning.
- [ ] Add `.github/workflows/publish-contracts.yml` (on `v*` tag → pack → push) — see above.
- [ ] Cut the first release: `git tag v1.0.0 && git push --tags`; confirm the package appears
      under the org's Packages.

**Client repo:**
- [ ] Add `nuget.config` with the GitHub Packages source.
- [ ] Swap the `lib/contracts/*.dll` glob → `<PackageReference>`; delete
      `tools/sync-contracts.ps1`, `lib/contracts/*.dll`, and `manifest.json`.
- [ ] Enable `RestorePackagesWithLockFile`; commit `packages.lock.json`.
- [ ] Add `.github/dependabot.yml` watching nuget on the private feed.
- [ ] Document the one-time dev-machine PAT step in the client README.

---

## Independent of all the above: retire the hand-mirrored Inbox stubs

This is a **correctness fix, not part of the NuGet migration**, and worth doing **now**
regardless of when (or whether) the package work happens:

- `InboxItemView` and `AddNoteRequest` are currently **hand-copied records** on the client — the
  one real single-source-of-truth deviation today (Projects is already vendored; Inbox is not).
- Vendor them like Projects (the code comments already say to). Cheap, removes silent-drift risk.

The NuGet package is the *nicer sync mechanism*; killing the hand-mirrors is the *correctness*
fix. Don't conflate them — do the hand-mirror fix even if the package is deferred.

---

## Sources

- Shared contract project/assembly is the documented best practice for Blazor + ASP.NET Core
  when both ends are .NET: https://learn.microsoft.com/en-us/aspnet/core/blazor/hosting-models
- OpenAPI codegen duplicates DTOs rather than reusing shared types:
  https://stenbrinke.nl/blog/openapi-api-client-generation/
- Kiota vs NSwag vs Refitter (when codegen is the right call — crossing languages):
  https://codingdroplets.com/kiota-vs-nswag-vs-refitter-dotnet-typed-api-client-2026
- Publishing NuGet to GitHub Packages: https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry
- MinVer (git-tag-driven versioning): https://github.com/adamralph/minver
- Dependabot for NuGet private registries: https://docs.github.com/en/code-security/dependabot/working-with-dependabot/configuring-access-to-private-registries-for-dependabot
