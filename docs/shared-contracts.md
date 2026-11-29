# Shared contracts: server → client (how-to)

The client consumes the **ABox.Server**'s wire DTOs (`ProjectDto`, the Inbox records, etc.)
from the **`ABox.Api` NuGet package**, published from the server repo to GitHub Packages. The
package is the single source of truth; the client takes one `PackageReference` and binds the
server namespaces directly.

> Replaced the old vendored-DLL approach (`lib/contracts/*.dll` + `tools/sync-contracts.ps1`),
> which had no versioning and was synced by hand.

## TL;DR

- **Reference:** `ABox.Client.Ui.csproj` → `<PackageReference Include="ABox.Api" Version="x.y.z" />`
- **Namespaces:** `ABox.Features.Projects.Api`, `ABox.Features.Inbox.Api`, …
- **Feed:** `github-abox` (`https://nuget.pkg.github.com/MgCohen/index.json`), declared in
  [`nuget.config`](../nuget.config). `ABox.*` is source-mapped to it; everything else → nuget.org.
- **Updates:** server publishes a new version → Dependabot opens a PR here → review + merge.

## One-time auth (every dev machine)

GitHub Packages requires a token to restore **even for public packages**. `nuget.config` holds
no credential for `github-abox`: a credential there would override the one of each machine. Each
machine registers its own token, with `read:packages`, in its **user-level** NuGet config.

Run this command one time, **outside the repo** (in the repo folder, `dotnet nuget` writes to the
repo's `nuget.config`). On Windows, NuGet stores the password encrypted:

```powershell
cd ~
dotnet nuget add source "https://nuget.pkg.github.com/MgCohen/index.json" `
  --name github-abox --username <you> --password (gh auth token)
```

`gh auth token` gives the token of your `gh` login. `gh auth status` must list `read:packages`
(or `write:packages`). You can also use a PAT. After a token change, run the same command with
`update source` in place of `add source`.

Then `dotnet restore` / `dotnet build` work as normal.

## CI / Dependabot secrets

- **Actions:** the deploy engine sets `GH_TOKEN` from the `GH_PACKAGES_TOKEN` **Actions** secret.
  Only the main client's build needs it; the demo never queries the feed (source-mapping).
- **Dependabot:** add the same PAT as a **Dependabot** secret named `GH_PACKAGES_TOKEN`
  (Settings → Secrets and variables → Dependabot). Dependabot can't see Actions secrets.

## Bumping the contract version

1. Server tags a release (`vX.Y.Z`) → its CI publishes `ABox.Api` `X.Y.Z`.
2. Dependabot ([`.github/dependabot.yml`](../.github/dependabot.yml)) opens a PR here bumping the
   `PackageReference` and the lockfile.
3. Review the DTO diff, let CI build, merge. A **major** bump = breaking shape change; check
   bindings. (No compile-time safety across the wire — mismatches are runtime JSON errors.)

To bump manually: edit the `Version` on the `ABox.Api` `PackageReference`, then
`dotnet restore` (refreshes `packages.lock.json`).

## Adding a new contract feature

When the server adds a `Features/<F>/Api/*.Api.csproj` leaf, it's bundled into `ABox.Api`
automatically (server-side wildcard). On the client: bump `ABox.Api`, then
`using ABox.Features.<F>.Api;` where you need the new DTOs. No new package, no csproj plumbing.
