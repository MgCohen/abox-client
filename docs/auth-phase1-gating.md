# Auth phase 1 — gating the API with Cloudflare Access

Phase 1 of the [auth plan](auth-access-plan.md): **only allowlisted people get data.** No per-user
identity yet (that's phase 2). This doc is the runbook — the Cloudflare steps you do in the
dashboard (the real gate, which can't live in this repo) and the client wiring that's already done
here.

## Where we actually are (the surprise)

The named tunnel is up and serving, but **a tunnel only *exposes* the origin — it is not a gate.**
Right now the API is wide open:

```
$ curl -i https://api.duckduckweasel.com/projects
HTTP/2 200
[{"id":"…","name":"card-framework", … }]      # full data, no login, to anyone
```

Cloudflare **Access** is a separate policy layer that hasn't been applied. Phase 1 = put an Access
application in front of `api.duckduckweasel.com` and allowlist who may pass.

## Topology (decided)

- **App:** `https://abox-app.pages.dev` (Cloudflare Pages, public — the "public shell")
- **API:** `https://api.duckduckweasel.com` (tunnel → ABox.Server) — **gate this**
- **Cross-origin** (app ≠ api), so credentialed CORS is required. We chose to keep the split and
  handle CORS rather than move to same-origin (revisit later if CORS gets painful).

The shell stays public on purpose: a static WASM bundle can never be the security boundary, so we
gate the **data**, not the visuals. An unauthenticated visitor sees the app chrome but gets zero
data. See [auth-access-plan.md](auth-access-plan.md) for the why.

## Part A — Cloudflare dashboard (the actual gate — your hands)

Do these in the Cloudflare **Zero Trust** dashboard. Free up to 50 users.

1. **Note your team name.** Zero Trust → Settings → Custom Pages (or the URL) shows
   `‹team›.cloudflareaccess.com`. Write `‹team›` down — we need it in step 6 and again in phase 2.
2. **Create a self-hosted Access application** for the API.
   - Access → Applications → Add an application → **Self-hosted**.
   - Application domain: **`api.duckduckweasel.com`** (the whole host; or scope to `/` paths).
3. **Add a policy — the allowlist.**
   - Action **Allow**; Include → **Emails** → add each person's address (you + friends).
   - Pick a **login method**: **One-time PIN** (Cloudflare emails a code — zero IdP setup, easiest
     for friends) or **Google**. Set under Settings → Authentication; can be changed later.
   - Set **Session Duration** long (e.g. 1 week+) so re-login is rare.
4. **CORS — required because app ≠ api.** On the Access application's settings:
   - Allow origin **`https://abox-app.pages.dev`** (exact, not `*` — `*` is incompatible with
     credentials).
   - **Allow credentials = on** (so the browser may send the `CF_Authorization` cookie).
   - Allow the methods/headers the app uses (GET + JSON content-type to start).
   - Make sure the **`OPTIONS` preflight** is handled by Access (it must answer the preflight
     instead of bouncing it to login, or the browser reports a CORS error). Cloudflare has a
     setting for this on the Access app.
5. **Verify the gate is live.** Re-run the curl — it should **no longer** return data:
   ```
   $ curl -i https://api.duckduckweasel.com/projects
   HTTP/2 302        # redirect to the Access login  → gated ✓   (was 200 with data)
   ```
   And in a browser, signing in as an allowlisted email should let the app load data; a
   non-allowlisted email should be blocked.
6. **Hand me the team name** (and tell me when the Access app exists) so we can finish the login
   redirect — see Part B step 3.

## Part B — client wiring (this repo — already done on this branch)

1. **Credentialed cross-origin calls.** `BrowserCredentialsHandler` (web head) sets
   `BrowserRequestCredentials.Include` on every API request, so the Access cookie rides along once
   Part A is on. Wired via the new `messageHandlerFactory` hook on `AddAboxClientUi`. Web/WASM
   only — the MAUI native client manages its own cookies. Inert until Part A is enabled (calls
   still return 200 today).
2. **Sign-in affordance.** `IAccessAuth` (shared UI) + `BrowserAccessAuth` (web head) silently
   probe the gated API on load; if the probe fails (401 / login redirect / network error), the
   `LoginGate` banner appears with a **Sign in** button. Other heads get `AlwaysAuthenticated` (no
   gate). The probe reuses the `projects` read — no new server endpoint needed.
3. **The redirect (done).** `BrowserAccessAuth.SignInAsync()` navigates to the Access team login
   endpoint from `AccessLoginUrl` in `appsettings.json`:
   `https://quiet-silence-08c1.cloudflareaccess.com/cdn-cgi/access/login/api.duckduckweasel.com`
   (team domain read off the live Access 302). It appends `redirect_url=<current app origin>`
   (`NavigationManager.BaseUri`) at click time, so login returns to wherever the user signed in
   from — prod, a branch preview, or localhost — rather than hard-pinning prod. Access still only
   honors redirect targets it's configured to allow. If `AccessLoginUrl` is ever cleared, the
   button reports "Sign-in isn't available yet" instead of silently doing nothing.

   **Branch previews and the full data round-trip.** The sign-in redirect now returns to the
   preview origin, but a preview only loads *data* if two more things are true, both Cloudflare-side
   (dashboard): (a) the preview origin is in the Access app's **CORS allowed origins** — credentialed
   CORS can't use `*`, so add the exact origin or a `*.abox-previews.pages.dev` subdomain wildcard,
   and make sure Access answers the `OPTIONS` preflight (preflight carries no cookie, so an
   unconfigured Access app 403s it); and (b) Cloudflare allows that origin as a login redirect
   target. Prod (`abox-app.pages.dev`) already has all of this; previews are opt-in per the notes
   above.

## Definition of done (phase 1)

- [x] Access application on `api.duckduckweasel.com` with an email-allowlist policy (Part A 2–3).
- [x] CORS configured for `https://abox-app.pages.dev` with credentials + preflight (Part A 4).
- [x] `curl …/projects` returns a login redirect, not data (Part A 5) — verified 302 to
      `quiet-silence-08c1.cloudflareaccess.com`, response carries `access-control-allow-credentials: true`.
- [x] `AccessLoginUrl` filled in; **Sign in** redirects to Access and returns into the app (B 3).
- [ ] Allowlisted email loads data in the browser; non-allowlisted is blocked (manual browser check).

## Out of scope (later)

- **Phase 2 — identity:** ABox.Server validating the `Cf-Access-Jwt-Assertion` JWT and scoping
  data per verified email (server-repo work), plus greet-by-name via `get-identity`. See
  [auth-access-plan.md](auth-access-plan.md) §"Goal #2".
- **MAUI gating:** native heads need a different login flow (no browser cookie); not addressed here.
- **Splash login UX polish:** the plan's "probe near the end of the splash / skip splash on
  return" choreography. Phase 1 uses a simple in-shell banner; the splash itself is untouched.
