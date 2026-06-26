# Sharing & deploy — reaching the apps from other devices

How the ABox client apps are exposed publicly (for testing on phones / sharing with
friends), how to turn things on and off, what to edit, and what it costs. Set up
2026-06-25. Companion docs: `shared-contracts.md`, `auth-access-plan.md` (gating, design-only).

## TL;DR

- **Demo app is permanently live → https://abox-demo.pages.dev** (Cloudflare Pages, free,
  always up, no PC needed). This is the link to share.
- **Main client app is NOT publicly deployed yet** — it needs the backend (ABox.Server)
  reachable on the internet first. Until then it's only viewable via a temporary tunnel.
- Two tools live **on the machine** (not in this repo): `cloudflared` (winget) and
  `wrangler` (npm -g).

## The two apps, two URLs model

Cloudflare allows many Pages projects for free, so each app gets its own project/URL:

| App | Source | Cloudflare Pages project | URL | Backend needed? |
|-----|--------|--------------------------|-----|-----------------|
| **Demo** (gallery, dashboard, spikes) | `src/ABox.Morph.Demo` | `abox-demo` | https://abox-demo.pages.dev | No — self-contained |
| **Main client** | `src/ABox.Client.Web` (+ shared UI in `src/ABox.Client.Ui`) | _not created yet_ | _pending_ | Yes — ABox.Server |

Both are **Blazor WebAssembly** (static): `dotnet publish` produces a folder of files that
any static host (Cloudflare Pages) can serve. No .NET server runs in production.

The demo serves all its pages on one URL simultaneously:
`/`, `/components`, `/dashboard`, `/layout`, `/sequence`, `/profile`.

## How the permanent demo link works (Cloudflare Pages)

1. We build the app locally (the .NET SDK is **not** on Cloudflare's build image, so we do
   NOT use git-connected builds — we upload pre-built output).
2. `wrangler` uploads the static files to Cloudflare's global CDN under project `abox-demo`.
3. Cloudflare serves it at `abox-demo.pages.dev` over HTTPS, worldwide, always on.

This requires **nothing running on your PC**. Your machine can be off; the link still works.

### Update / re-upload the demo

Two commands (run in a terminal — `wrangler` and `dotnet` are on PATH):

```powershell
dotnet publish src/ABox.Morph.Demo -c Release
wrangler pages deploy artifacts/publish/ABox.Morph.Demo/release/wwwroot --project-name=abox-demo --branch=main --commit-dirty=true
```

- **`--branch=main` is required.** Without it the deploy inherits the current git branch
  name and lands as a *preview* deployment — the canonical `abox-demo.pages.dev` would 404.
  `main` = the production branch, which is what `abox-demo.pages.dev` serves.
- Each deploy also gets a unique preview URL like `https://<hash>.abox-demo.pages.dev`
  (handy for sharing a specific version without touching production).

### Take the demo offline

It is always-on by design. To remove it: Cloudflare dashboard → Workers & Pages →
`abox-demo` → delete the project (or a specific deployment). Or roll back to a previous
deployment from the same screen.

## Turning the *temporary* tunnels on/off (the quick-share path)

Before Pages, sharing worked by running the app locally and opening a Cloudflare **quick
tunnel** to it. This is still useful for the **main client** (not yet on Pages) and for
showing un-deployed work-in-progress. Quick tunnels give a **random URL that changes every
restart** and only work **while your PC and the processes are running**.

Each app needs TWO processes: the dev server + the tunnel.

### Turn ON (e.g. the main client)

```powershell
# 1. Serve the app locally (leave running)
dotnet run --project src/ABox.Client.Web        # -> http://localhost:5210

# 2. In a second terminal, open a public tunnel (leave running)
cloudflared tunnel --url http://localhost:5210
# prints: https://<random-words>.trycloudflare.com  <- share this
```

The demo uses port 5211 if you ever want a local+tunnel copy of it instead of Pages:
`dotnet run --project src/ABox.Morph.Demo --urls http://localhost:5211`.

### Turn OFF

Close those terminals, or kill the processes:

```powershell
Get-Process cloudflared -ErrorAction SilentlyContinue | Stop-Process   # stops all tunnels
# stop a dev server by its port (e.g. 5210):
Get-NetTCPConnection -LocalPort 5210 -State Listen | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force }
```

Stopping these has **no effect** on `abox-demo.pages.dev` — that's on Cloudflare, not your PC.

## What to edit, and where it matters

| You want to… | Edit / do this |
|--------------|----------------|
| Change demo pages/routes | `src/ABox.Morph.Demo/Pages/*.razor` (`@page "/route"` sets the path) |
| Point the main client at a backend | `src/ABox.Client.Web/wwwroot/appsettings.json` → `HostBaseAddress`. WASM reads it **at runtime**, so no rebuild needed — but a Pages deploy bakes the current file in. Keep throwaway tunnel URLs OUT of git. |
| Publish a new demo version | the two commands under "Update / re-upload" above |
| Rename the public URL | Pages project name = subdomain. Create a new project with the desired name, or add a custom domain (needs a domain on the Cloudflare account). |

## Cost & limits (Cloudflare free plan)

For "me developing + friends giving feedback," **you will not hit any limit. It is $0.**

- **Bandwidth & requests: unlimited** on the free plan.
- **Monthly builds: 500/month — does NOT apply to us.** That quota is only for
  git-connected builds where Cloudflare builds your project. We use **direct upload**
  (`wrangler pages deploy` of pre-built files), which bypasses the build system and does
  not count. (Cloudflare may add a separate, higher direct-upload limit someday.)
- **Files per deployment: 20,000** (the demo uses ~141).
- **Max file size: 25 MiB.**
- **Custom domains: 100 per project.**
- **Preview deployments: unlimited.**
- **If you ever exceeded a real limit:** deploys get blocked / you request an increase —
  the live site stays up; nothing is deleted.

The **only** potential cost is a **custom domain** (~$10/yr via Cloudflare Registrar),
needed only if you want a vanity URL or a **named tunnel** (stable URL) for the backend so
the **main client** can go permanently live. The `*.pages.dev` and `*.trycloudflare.com`
names are free.

## Not done yet / next steps

- **Main client → Pages.** Blocked on a public backend. Plan: named Cloudflare tunnel
  (needs a domain) for a stable ABox.Server URL → set `HostBaseAddress` → deploy
  `src/ABox.Client.Web` to its own Pages project (`abox-app`).
- **Aspire AppHost** as a one-command local control panel (server + app + tunnels, with a
  dashboard to start/stop each) — deferred by choice; pairs best with the named tunnel.
- **Access gating** (allowlist friends / per-user identity) — design in `auth-access-plan.md`.
