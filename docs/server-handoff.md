# ABox.Server handoff — what the client needs, and how to host the server

**Read this cold, no prior context needed.** It has two distinct halves, on purpose:

- **Part 1 — What the client needs from the server.** The *contract*. These are the
  non-negotiable requirements the server must satisfy, **no matter how or where it's hosted**.
  If you meet Part 1, the client works.
- **Part 2 — How to host the server.** The *implementation*. A menu + roadmap of ways to
  actually run the server (tunnels, cloud, home box), with real costs we researched. This is
  free choice — pick what fits; it doesn't change Part 1.

Keep these separate in your head: **Part 1 is the interface, Part 2 is the plumbing.**

**Audience:** whoever owns the **ABox.Server** repo (`C:\Unity\A.Box-server`).
**Written:** 2026-06-25, from the client side.
**Companion docs** (all in the *client* repo — optional further reading, **not prerequisites** for
this handoff): `sharing-and-deploy.md`, `auth-access-plan.md`, `shared-contracts.md`.

---

## Background (the 60-second version)

- The **client** is a **Blazor WebAssembly** app: a bundle of **static files** (HTML / JS /
  `.wasm`) that runs **in the visitor's browser**. It needs no server of its own to *run*.
- It's hosted on **Cloudflare Pages** (free, global CDN, always-on). One demo app is already
  live at `https://abox-demo.pages.dev`. The **main client** (`src/ABox.Client.Web`) is built
  the same way and will go to its own Pages project (`abox-app`).
- The client has **no data of its own**. It fetches live data from **ABox.Server** over HTTP.
- **Therefore:** the main client cannot ship until ABox.Server is **reachable from the public
  internet over HTTPS**. That is the entire reason this handoff exists.
- **Today** the server is `http://localhost:5179`, CORS-open, returning stub data for
  `GET /projects`. It works locally; it is not reachable by anyone else.

```
A friend's phone ──► abox-app.pages.dev (Cloudflare serves the static files)
                         │ browser downloads + runs the WASM app
                         ▼
                  [ app running in the friend's browser ]
                         │ HTTPS  GET /projects
                         ▼
                  ABox.Server  ◄── this is what we need to make public
```

---

# Part 1 — What the client needs from the server

This is the **contract**. It is independent of hosting. Satisfy these five points and the
client is happy regardless of whether the server runs on a laptop, a home box, or a cloud VM.

### 1.1 — A public endpoint over **HTTPS**
The client is served over HTTPS (on `*.pages.dev`). Browsers **block plain-HTTP calls from an
HTTPS page** ("mixed content"). So the server's public address **must be `https://`**.
(Good news: every hosting option in Part 2 gives HTTPS automatically — a Cloudflare tunnel
terminates TLS for you even if your local server is plain HTTP, and cloud hosts issue certs.)

### 1.2 — A **stable** base URL
The client is configured with **one** value: the server's base URL (`HostBaseAddress`). That
value is **baked into the client at deploy time**. So:

- A **stable** URL (e.g. `https://api.yourdomain.com`) → set it once, never touch the client
  again, even as the server moves between hosts.
- A **changing** URL (e.g. a random quick-tunnel address that's different every restart) →
  you must re-deploy the client *every time it changes*. Avoid this except for throwaway tests.

> **This is the single most important thing to get right.** See §3.1 — a stable domain is the
> seam that decouples the client from everything in Part 2.

### 1.3 — The API the client calls
Relative to the configured base URL, the client makes these **live** HTTP calls **today**:

| Method | Path | Body | Returns |
|--------|------|------|---------|
| `GET`  | `/projects` | — | `ProjectDto[]` |
| `GET`  | `/inbox` | — | `InboxItemView[]` |
| `POST` | `/inbox` | `AddNoteRequest` `{ title?, tags? }` | the **created** `InboxItemView` |
| `POST` | `/inbox/{id}/seen` | — | the **updated** `InboxItemView` |
| `POST` | `/inbox/{id}/complete` | — | the **updated** `InboxItemView` |

- `InboxItemView` = `{ id: Guid, title: string, tags: string[], createdAt, seenAt?, completedAt? }`.
  `ProjectDto` exists only as a compiled DLL in the client's `lib/contracts/` (server-owned) — read
  it there for the exact shape.
- **Not called yet (client-side stubs):** Tasks, KPIs, and Agents currently render from **local stub
  data — no HTTP**. Their planned endpoints (when you build them) are `GET /projects/{id}/tasks`,
  `/projects/{id}/kpis`, `/projects/{id}/agents`. Listed so you know they're *deliberately* absent,
  not forgotten. **Keep the live table above current as features go stub → real.**

**Two JSON conventions the client depends on (hard requirements, easy to miss):**
1. **camelCase** property names — the client binds the server's camelCase JSON.
2. **Every mutation echoes the full updated entity in the response body.** The `POST /inbox*` calls
   must return the created/updated `InboxItemView`; the client splices that straight into its cache.
   A bare `204 No Content` **breaks the inbox UI.**

**Two contract-coupling models (important — they differ):**
- **Projects** → `ProjectDto` is **vendored** as a compiled DLL under `lib/contracts/`. Change it →
  the client re-runs `pwsh tools/sync-contracts.ps1` to pull the new shape.
- **Inbox** → `InboxItemView` / `AddNoteRequest` are **hand-mirrored** records on the client (the
  inbox contract isn't vendored yet), kept in sync **manually**. *More* fragile — no DLL refresh, so
  drift is silent.
- Either way there is **no compile-time safety net across the wire** — shape mismatches surface as
  **runtime JSON errors**. **Flag any DTO change in the handoff back to the client side.**

### 1.4 — **CORS** that allows the client's origin
The browser call is cross-origin (client on `pages.dev` → server on its own host), so the
server must return CORS headers allowing these origins:

- `https://abox-app.pages.dev` — production main client
- `https://*.abox-app.pages.dev` — Cloudflare **preview** deployments (wildcard subdomain)
- `http://localhost:5210` — local client dev
- any custom domain added later

> *"Preview deployments" = Cloudflare auto-publishes every client branch/PR to its own
> `<branch>.abox-app.pages.dev` URL — hence the wildcard. And `abox-app` is the **planned** project
> name for the main client; it doesn't exist yet, so treat it as **TBD** and confirm the final
> origin before locking down a strict (non-`AllowAnyOrigin`) allow-list.*

Notes:
- The server is reportedly already **CORS-open** (`AllowAnyOrigin`), which covers all of the
  above for **anonymous** requests — likely **no change needed yet**.
- **Later caveat:** `AllowAnyOrigin` cannot be combined with `AllowCredentials`. The moment
  auth uses cookies/credentials, switch to an explicit allow-list, and handle the wildcard
  preview subdomains with `SetIsOriginAllowed(...)` rather than a static string.

### 1.5 — (Nice to have) a health endpoint
A trivial `GET /healthz` → `200`. Most hosts and tunnels want one to know the server is alive.

### What the client does NOT need
- It does **not** care *where* or *how* the server is hosted.
- It does **not** need a server to run *itself* — it's static files on a CDN.
- It needs **no** changes when the server moves hosts, **as long as the base URL (§1.2) stays
  the same.** The client's only tie to all of Part 2 is that one URL.

---

# Part 2 — How to host the server

Part 1 said *what*. This is *how* — and it's a genuine choice. The job is simply: **keep the
.NET server running somewhere the internet can reach over HTTPS at a stable address.**

> **Recommended first step (today):** don't agonize over the menu. Start at **Phase 0** — run the
> server locally and expose it with a quick Cloudflare tunnel (§2.4) to prove the client works
> end-to-end. Buy a domain and choose a Phase-1 always-on host *only* once friends need it up while
> your PC is off.

Two independent dimensions:
- **Who operates the machine** — you (home box / VPS) vs a platform (Fly / Render / Cloudflare).
- **Is it always-on** — a sleeping dev laptop isn't; a home box or cloud host is.

## 2.1 — The recommended roadmap (start cheap, grow only when forced)

| Phase | Move here when… | Where the server runs | Why |
|-------|-----------------|----------------------|-----|
| **0 — Now** | You only need it during live co-testing | **Tunnel → your dev PC** | Free, real server, you're online anyway |
| **1 — Always-on** | "Friends use it when my PC is off" | **Pick ONE:** a **home box** (~$0/mo, you operate) **or** a **managed cloud** host like Cloudflare Containers (~$7–12/mo, zero ops) | First time it must survive your laptop sleeping |
| **2 — Commercial** | Real users, uptime matters, you need a database + scaling | **Managed cloud** (Fly / Render / CF / Azure) + managed DB + CI/CD + monitoring | Now you pay for scale, redundancy, support |

**Two clarifications that matter:**

1. **Phase 1 is an either/or, not two steps.** Home box vs managed cloud is decided by one
   question: *do you want to run a box, or pay ~$10/mo to never think about it?* Doing managed
   cloud **and then** moving to a home box (or vice-versa) means migrating twice for no gain —
   home box is *not* a "heavier load" rung above cloud (a single home box scales **worse** than
   managed cloud, not better). It's purely a cost/control choice.
2. **"Scales better" ≠ a specific product.** Fly/Render/Cloudflare Containers are all the same
   *family* (managed container platforms). The Phase-2 jump is about adding a **database,
   CI/CD, monitoring, and an uptime guarantee**, not about a magic host.

## 2.2 — The options, with real numbers

Costs below are **estimates for a light, mostly-idle .NET stub kept warm (running 24/7)**, our
actual target. Sources at the end.

| Option | Who operates | Always-on? | Est. warm cost/mo | Notes |
|--------|-------------|-----------|-------------------|-------|
| **Tunnel → dev PC** | You | No (PC sleeps) | **$0** (+ ~$10/yr domain) | Phase 0. Real server, free, but tied to your laptop being awake |
| **Home box + tunnel** | You | **Yes** | **~$0** + electricity | Warm, no cold starts, full RAM, $0/mo — best "personal + daily + warm" value if you own/buy a small box |
| **Cloudflare Containers** | Cloudflare | Yes (mostly) | **~$7** (256 MB) / **~$12** (1 GB) | All-in-one stack. $5/mo base (Workers Paid). CPU billed **active-only** → cheap for an idle stub; memory/disk billed 24/7 |
| **Fly.io** | Fly | Yes | **~$2** (256 MB) / **~$6** (1 GB) | Cheapest managed; no base fee; auto stop/start available |
| **Render** | Render | Yes ($7) / sleeps (free) | **$0** (free, cold starts) / **~$7** (512 MB) | Simplest DX; free tier sleeps after 15 min idle |
| **Hetzner VPS** | **You** | Yes | **~$5** (4 GB) | You **rent** the machine (that's the cost) but do your own OS/Docker/patching. Cheapest with lots of RAM; datacenter reliability |

**Reading the costs honestly:**
- **"Unmanaged" (Hetzner) doesn't mean free** — you pay rent for the rented machine; "unmanaged"
  only means *you* do the sysadmin (OS, Docker, updates), which is *why* it's cheap. A **home
  box** is the version where you *own* the hardware, so there's no rent — just electricity.
- **Cloudflare's reputation for being expensive is about CPU-heavy, always-warm production
  workloads.** Our stub is CPU-idle, and CF bills CPU on **active use only**, so we dodge the
  pricey part — warm lands around **$7–12/mo**, not the horror-story numbers. Still ~2× Fly,
  but only ~$6/mo more in absolute terms.
- **For "personal, daily, warm" the sweet spots are the home box (~$0) or Fly (~$6).**
  Cloudflare's extra ~$6/mo buys you "everything in one dashboard."

## 2.3 — All-Cloudflare consolidation: worth it?

If you value one account / one bill / one dashboard (DNS, Pages, Access, Tunnels, the backend
all together), **Cloudflare Containers is a defensible ~$12/mo at this scale with no serious
technical downside.** Caveats to go in eyes-open:
- It's a **newer** product (GA mid-2025), less battle-tested than Fly/Render for this exact job.
- Architecturally a container is **fronted by a Worker** that routes to it — fine, but slightly
  more moving parts than "just deploy a container" elsewhere.
- It's the **premium-priced** option; you're paying for integration, not raw compute.
- Community sentiment: great for light/demo use, criticized as overpriced for heavy/production.

**The ultra-consolidation shortcut:** because the backend is currently a *stub*, you could
reimplement that one endpoint as a **Cloudflare Worker** (JS) — $0, always-on, no cold starts,
100% on Cloudflare. But it's a JS rewrite that **diverges from the real .NET server**, so it
only makes sense as a throwaway feedback-phase backend, never the real thing.

## 2.4 — Hosting mechanics, by option

- **Tunnel (dev PC or home box):** run `cloudflared` next to the server. For a **stable** URL
  use a **named tunnel** (needs a domain on your Cloudflare account, ~$10/yr); a quick tunnel
  gives a random URL. **Use a tunnel, not router port-forwarding** — `cloudflared` makes only
  *outbound* connections, so it works behind home NAT / **CGNAT** (carrier-grade NAT — when your
  ISP doesn't hand you a public IP), doesn't expose your IP, and sidesteps ISP "no servers" rules. On a home box, run **both** the server and `cloudflared`
  **as auto-starting services** so a power blip recovers unattended.
- **Managed cloud (CF Containers / Fly / Render / Azure):** package the app as a container and
  push it; the platform gives you an HTTPS URL. In .NET you don't even need a Dockerfile —
  `dotnet publish --os linux --arch x64 /t:PublishContainer` builds an image directly.

## 2.5 — Portability: make every move a config change, not a rebuild

The roadmap is painless to climb **only if** you bake in three habits from Phase 1. These are
what make "swap hosts later" trivial:

1. **Containerize early.** Once the server is a container image, the *same image* runs on a
   home box, CF Containers, Fly, Render, or a VM. This is the core portability primitive.
2. **Configure via environment variables** (listen port, later DB connection string, etc.).
   Honor `ASPNETCORE_URLS` / `PORT`; bind `0.0.0.0`. No host hardcoded anywhere.
3. **Put a stable domain in front (the façade).** See §3.1 — this is what lets the backend move
   underneath without the client (or your friends) ever noticing.

Do these and reaching Phase 2 is a redeploy of the same image plus a DNS repoint — not a rewrite.

---

# Part 3 — How the client connects (the seam between Part 1 and Part 2)

## 3.1 — The stable-domain façade (do this early)
The client's *only* tie to all of Part 2 is the base URL from §1.2. So make that URL a **domain
you control**, pointed at the server via DNS / a named tunnel:

- Client always calls **`https://api.yourdomain.com`**.
- The server behind that name can move freely — dev PC → home box → CF Containers → cloud VM —
  and you just **repoint the DNS / tunnel**. The client never changes, never re-deploys.
- Without this, every server move forces a client `appsettings.json` edit + redeploy.

**Get a domain at Phase 1.** It's the cheapest insurance against future churn (~$10/yr).

## 3.2 — Wiring the client (what the client side does once you hand over a URL)
1. Set `src/ABox.Client.Web/wwwroot/appsettings.json` →
   `"HostBaseAddress": "https://api.yourdomain.com/"`.
   (WASM reads this at runtime, but a Pages deploy **bakes the file in**, so it's set before
   deploy. Throwaway tunnel URLs stay **out of git**.)
2. `dotnet publish src/ABox.Client.Web -c Release`
3. `wrangler pages deploy <wwwroot> --project-name=abox-app --branch=main`
4. Verify `https://abox-app.pages.dev` loads **and** renders live project data.

## 3.3 — The contracts coupling (don't forget)
A server DTO change → the client must re-sync and re-deploy, via **two different mechanisms**
(see §1.3): **vendored** contracts (Projects) refresh with `pwsh tools/sync-contracts.ps1`;
**hand-mirrored** contracts (Inbox) must be edited by hand on the client. Both lack a compile-time
safety net — mismatches surface as runtime JSON errors. Coordinate DTO changes across both repos.

## 3.4 — Contract syncing automation (planned)

Today's sync is manual (vendored DLLs via `tools/sync-contracts.ps1` + hand-mirrored Inbox
stubs). The planned upgrade — sharing the contract types as a **versioned private NuGet package**
(GitHub Packages), published tag-driven from the server and pulled into the client via a
Dependabot PR — has its own dedicated doc: **`contract-publishing.md`** (design + full build
plan, split across both repos). Decided 2026-06-25, not yet built.

**One thing to do regardless of that migration:** retire the **hand-mirrored Inbox stubs**
(`InboxItemView` / `AddNoteRequest`) by vendoring them like Projects — the one real
single-source-of-truth deviation today, and a cheap correctness fix independent of the package work.

---

# Checklists

## Server-side
- [ ] **Decide the hosting phase/option** (Part 2) — for now likely tunnel → dev PC, or a home box / CF Containers for always-on
- [ ] Guarantee a **public HTTPS** endpoint
- [ ] Make the URL **stable** — ideally `api.<yourdomain>` via a named tunnel or DNS (§3.1)
- [ ] Confirm **CORS** covers the `pages.dev` origins (prod + `*.preview` + `localhost:5210`)
- [ ] Serve **all live endpoints** in §1.3 — `/projects` **and** the four `/inbox` calls — with
      **camelCase** JSON and **mutations echoing the updated entity** (flag any DTO change)
- [ ] Add `GET /healthz`; honor `ASPNETCORE_URLS`/`PORT`; bind `0.0.0.0`
- [ ] (Portability) containerize + env-config from the first always-on step (§2.5)
- [ ] Decide data scope (stub vs persisted DB) and whether auth/gating is in scope (`auth-access-plan.md`)
- [ ] (When ready) publish contracts as a versioned **NuGet package** to GitHub Packages — MinVer + `publish-contracts.yml` on `v*` tag (§3.4)
- [ ] **Hand the stable public base URL back to the client side**

## Client-side (handled on the client repo, listed for shared visibility)
- [ ] Set `HostBaseAddress` to the handed-over URL
- [ ] Publish + `wrangler pages deploy … --project-name=abox-app --branch=main`
- [ ] Verify the live app renders real data
- [ ] Re-run `sync-contracts.ps1` if any DTO changed (until §3.4's NuGet+Dependabot loop replaces it)
- [ ] Retire the hand-mirrored Inbox stubs by vendoring them like Projects (correctness fix, independent of NuGet — §3.4)

---

# Appendix — research sources (pricing & sentiment, 2026)

- Cloudflare Containers pricing & billing model (CPU active-only; memory/disk provisioned):
  https://developers.cloudflare.com/containers/pricing/
- Keeping a container warm (`sleepAfter`, no auto-kill): https://developers.cloudflare.com/containers/faq/
- Fly.io pricing (shared-cpu-1x: 256 MB ≈ $2, 512 MB ≈ $3.3, 1 GB ≈ $5.9/mo): https://fly.io/docs/about/pricing/
- Render free tier & paid plans: https://render.com/articles/platforms-with-a-real-free-tier-for-developers-in-2026
- Cloudflare vs Fly comparison: https://getdeploying.com/cloudflare-vs-flyio
- Sentiment ("expensive for heavy/production, fine for light/demo"): https://news.ycombinator.com/item?id=45611237

Cost figures are estimates for a light, mostly-idle .NET stub kept warm; verify against current
pricing before committing.
