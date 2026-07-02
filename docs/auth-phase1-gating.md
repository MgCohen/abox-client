# Auth phase 1 — gating the API with Cloudflare Access

Phase 1 of the [auth plan](auth-access-plan.md): **only allowlisted people get data.** No per-user
identity yet (that's phase 2). This doc is the runbook — the Cloudflare steps you do in the
dashboard (the real gate, which can't live in this repo) and the client wiring in this repo.

## Where we actually are

The named tunnel exposes ABox.Server at `api.duckduckweasel.com`, and Cloudflare **Access** gates it
with an email allowlist (verified: an unauthenticated `curl …/projects` returns a `302` to the team
login, not data). What follows is how the browser app completes a login against that gate.

## Topology (same-origin, via the edge)

We started cross-origin (app on Pages `abox-app.pages.dev`, API on the tunnel `api.duckduckweasel.com`)
and hit a wall:

- The Access session cookie is **per-origin**, and browsers won't attach it to a **cross-origin**
  `fetch` — `SameSite=Lax` blocks it, and even `SameSite=None` gets blocked as a third-party cookie.
  So an authenticated user's data probe still failed and the sign-in banner never cleared.
- Cross-origin sign-in also can't return to the SPA: Access only redirects post-login to a **relative
  path on the gated origin** (absolute / cross-origin `redirect_url` → `400`).

So phase 1 lands on **same-origin, stitched at the Cloudflare edge** — with **no app-server ↔ client
coupling**:

- **One host:** `https://app.duckduckweasel.com`
  - `/` and assets → the Pages app (this client, static; the shell stays **public**).
  - `/api/*` → a **Pages Function** (`src/ABox.Client.Web/functions/api/[[path]].js`) that proxies to
    ABox.Server, authenticating to the server's Access gate with a **service token**.
- **Access gates `app.duckduckweasel.com/api/*`** with the email allowlist. The cookie is now
  **first-party**, so every `/api` fetch carries it — no CORS, no third-party-cookie problem.
- The server stays API-only and the client stays independent; Cloudflare stitches them. More clients
  later = more Pages projects/Functions, not server changes.

## Part A — Cloudflare dashboard (your hands)

1. **API Access app (already done).** Self-hosted Access app on `api.duckduckweasel.com` + email
   allowlist. **Add a Service Auth policy:** create a service token (Access → Service Auth) and add a
   policy on this app with Action **Service Auth** → Include that token. This lets the Pages Function
   reach the API.
2. **Custom domain.** Workers & Pages → the `abox-app` project → **Custom domains** → add
   **`app.duckduckweasel.com`**.
3. **Front Access app.** Add a self-hosted Access app on **`app.duckduckweasel.com`** scoped to path
   **`/api`** (i.e. `/api/*`), with the email allowlist policy. Public-shell: the app root is *not*
   gated, only the data path.
4. **Pages secrets.** On the `abox-app` Pages project → Settings → environment variables, set
   `ACCESS_CLIENT_ID` and `ACCESS_CLIENT_SECRET` to the service token from step 1. The Function reads
   them; they never live in the repo.

## Part B — client wiring (this repo)

1. **Same-origin base.** `HostBaseAddress` = `api/` (relative), resolved against the app's own origin
   (`Program.cs`), so the client reads `/api/*` on its own host. A dev can set an **absolute**
   `HostBaseAddress` (e.g. `http://localhost:5179/`) or the `aboxApiBase` localStorage override to hit
   a server directly.
2. **The Pages Function** (`src/ABox.Client.Web/functions/api/[[path]].js`) proxies `/api/*` →
   ABox.Server with the service-token headers (dropping the `/api` prefix), and handles the sign-in
   bounce: `/api/auth/login` → `302` to `/`. It's shipped to the Pages deploy by
   `scripts/deploy-cloudflare-pages.sh`, which copies a project's `functions/` dir into the upload
   root — it is not part of the .NET build.
3. **Sign-in.** `LoginGate` + `BrowserAccessAuth` probe `/api/projects`; on failure the banner shows a
   **Sign in** button that navigates the top-level window to `AccessSignInPath` (`/api/auth/login`).
   That path is Access-gated, so Cloudflare logs the user in, then the Function `302`s back to `/`.
   The cookie is first-party, so the reloaded app's `/api` reads succeed and the gate clears. No team
   login URL / `kid` / server return-hop needed — all retired with the cross-origin approach.

## Definition of done (phase 1)

- [x] API Access app + email allowlist, plus a **Service Auth** policy for the proxy token (Part A 1).
- [ ] `app.duckduckweasel.com` custom domain on the `abox-app` Pages project (Part A 2).
- [ ] Front Access app scoping `app.duckduckweasel.com/api/*` to the email allowlist (Part A 3).
- [ ] `ACCESS_CLIENT_ID` / `ACCESS_CLIENT_SECRET` set as Pages secrets (Part A 4).
- [ ] Deploy; an allowlisted email loads data at `https://app.duckduckweasel.com`, a non-allowlisted
      email is blocked.

## Out of scope (later)

- **Phase 2 — identity:** ABox.Server validating the `Cf-Access-Jwt-Assertion` JWT and scoping
  data per verified email (server-repo work), plus greet-by-name via `get-identity`. See
  [auth-access-plan.md](auth-access-plan.md) §"Goal #2". Note the Function currently authenticates to
  the API with a **service token**, so the user's identity isn't forwarded yet — phase 2 would pass
  the user's Access JWT through instead.
- **MAUI gating:** native heads need a different login flow (no browser cookie); not addressed here.
- **Splash login UX polish:** the plan's "probe near the end of the splash / skip splash on
  return" choreography. Phase 1 uses a simple in-shell banner; the splash itself is untouched.
