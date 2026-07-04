# Auth phase 1 — gating the app with Cloudflare Access

Phase 1 of the [auth plan](auth-access-plan.md): **only allowlisted people get in.** No per-user
identity yet (that's phase 2). This doc is the runbook — the Cloudflare steps you do in the
dashboard (the real gate, which can't live in this repo) and the client wiring in this repo.

## Topology — two apps, and the gate is Cloudflare's page

Earlier phase-1 attempts had the SPA drive its own login (probe the API, show a Sign-in button,
bounce through a gated path). Every wall we hit — third-party-cookie blocking, cross-origin
`redirect_url` rejection, the same-origin redirect hang — came from that one choice: Cloudflare
Access is an **edge gate in front of an app**, not a login provider a SPA calls. So phase 1 splits
the front-end in two and lets Access do the login the way it's designed to:

- **The welcome page (public)** — `src/ABox.Client.Welcome`, a pure-static page on its own Pages
  project (`abox-welcome`). It plays the Morph brand splash, settles, and reveals a **Sign in**
  link: a plain top-level navigation to the app host. That's the entire app; no Blazor, no data.
- **The app (fully gated)** — `https://app.duckduckweasel.com` (Pages project `abox-app`). An
  Access application covers the **whole host**: no session → Cloudflare serves its login page
  (email OTP against the allowlist) *before any app bytes load*, then drops the user into the app;
  live session → straight in. The SPA boots already-authenticated — **no in-app auth code at all.**
- **The data path (same-origin)** — the app reads `/api/*` on its own host; a **Pages Function**
  (`src/ABox.Client.Web/functions/api/[[path]].js`) proxies those calls to ABox.Server
  (`api.duckduckweasel.com`, itself Access-gated), authenticating with a **service token**. The
  Access cookie is first-party and rides every read automatically.

No app-server ↔ client coupling anywhere: the server stays API-only, Cloudflare stitches the
seams. More clients later = more Pages projects, not server changes.

## Part A — Cloudflare dashboard (your hands)

1. **API Access app (done).** Self-hosted Access app on `api.duckduckweasel.com` + email
   allowlist, plus a **Service Auth** policy including the service token so the Pages Function
   can reach the API.
2. **Front Access app — whole host (the change from the public-shell attempt).** The self-hosted
   Access app on `app.duckduckweasel.com` must cover the **entire host**: edit it and clear the
   `/api` path (leave the path empty / `/`). Same email-allowlist + One-Time PIN policy.
3. **Custom domain (done).** `app.duckduckweasel.com` on the `abox-app` Pages project.
4. **Pages secrets (done).** `ACCESS_CLIENT_ID` / `ACCESS_CLIENT_SECRET` (the service token) on
   the `abox-app` project; the Function reads them, they never live in the repo.
5. **Welcome page domain.** After the first deploy auto-creates the `abox-welcome` Pages project,
   add whatever public hostname you want for it (e.g. `duckduckweasel.com` or
   `www.duckduckweasel.com`) under that project's **Custom domains**. No Access app on it — it's
   the public front door.

## Part B — client wiring (this repo)

1. **The welcome page** (`src/ABox.Client.Welcome`): static `wwwroot/` only — the splash, settled,
   with a `<a class="splash__enter" href="https://app.duckduckweasel.com/">Sign in</a>`. The deploy
   script uploads static projects as-is (no `.csproj` → copy `wwwroot/`); production deploys go to
   `abox-welcome` (deploy-production.yml), previews via a `preview:welcome` PR label.
2. **The app has no auth code.** The former probe/banner seam (`IAccessAuth`, `LoginGate`,
   `BrowserAccessAuth`, `AccessSignInPath`) is deleted — being served at all now implies an
   authenticated Access session.
3. **Same-origin base.** `HostBaseAddress` = `api/` (relative), resolved against the app's own
   origin (`Program.cs`). A dev can still use an absolute `HostBaseAddress` or the `aboxApiBase`
   localStorage override (trusted hosts only) to hit a server directly.
4. **The Pages Function** proxies `/api/*` → ABox.Server with the service-token headers, dropping
   the `/api` prefix. Shipped by `scripts/deploy-cloudflare-pages.sh` (stages `functions/` as a
   sibling of the asset dir and runs wrangler from there — inside the asset dir it would upload
   as plain static files instead of compiling); not part of the .NET build.
5. **Session expiry.** `BrowserCredentialsHandler` sets `redirect: manual` so a mid-session
   Access expiry (a `302` on a data read) fails fast to the page's error panel instead of hanging;
   a reload re-runs the Access login.

## Definition of done (phase 1)

- [x] API Access app + email allowlist + Service Auth policy for the proxy token.
- [x] `app.duckduckweasel.com` custom domain on the `abox-app` Pages project.
- [x] `ACCESS_CLIENT_ID` / `ACCESS_CLIENT_SECRET` set as Pages secrets.
- [ ] Front Access app widened from `/api` to the **whole `app.duckduckweasel.com` host**.
- [ ] Welcome page deployed (`abox-welcome`) + its public custom domain added.
- [ ] End-to-end: welcome page → Sign in → Cloudflare OTP (allowlisted email) → app loads data;
      non-allowlisted email is blocked.

## Known gap (accepted for phase 1)

The default Pages hostnames bypass the front gate: `abox-app.pages.dev` (and preview aliases)
serve the same bundle, and their `/api/*` Function authenticates to the server with the service
token — so someone who knows that URL can read data without logging in. Fix when it matters:
add an Access app covering `abox-app.pages.dev` (Access supports `*.pages.dev` app domains), or
move the service token out of the shared previews project and keep secrets only on `abox-app`.

## Out of scope (later)

- **Phase 2 — identity:** ABox.Server validating the `Cf-Access-Jwt-Assertion` JWT and scoping
  data per verified email (server-repo work). The Function currently authenticates with a
  service token, so the user's identity isn't forwarded yet — phase 2 passes the user's Access
  JWT through instead.
- **MAUI gating:** native heads need a different login flow (no browser cookie); not addressed
  here.
