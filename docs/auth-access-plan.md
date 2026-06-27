# Auth plan — Cloudflare Access (gating + identity)

> **Status:** phase 1 (gating) in progress — see the runbook
> [auth-phase1-gating.md](auth-phase1-gating.md) for the concrete Cloudflare + client steps.
> Note: the named tunnel exposes the API but does **not** gate it; Access is still being applied.

Design only; not built yet (decided 2026-06-25). Goal: a shared, reachable client where
**(1)** only allowlisted people can use it, and **(2)** the app knows who the user is so it can
show user-specific data (profiles). The client is **Blazor WASM (static, no server)** — that
constraint drives the whole design: the client can never be the security boundary.

The chosen tool is **Cloudflare Access** (Zero Trust): edge authentication for a Cloudflare
hostname. Free up to **50 users**. Fits the "me + friends + test devices" stage; revisit if we
ever want public self-signup (that would move identity into the app via OIDC — see Deferred).

## Chosen model: public shell, gated data

We do **not** gate the app at the edge. The **Pages site (app + splash) is public** — anyone can
load the visuals. **Cloudflare Access protects only the backend API** (the tunnel hostname). An
unauthenticated visitor gets the splash and empty UI chrome but **zero data** (the API returns
401/redirect). Only allowlisted people can actually *use* the app.

This is the textbook SPA security model, not a compromise — a static, secret-free WASM bundle is a
*public client*; client code can never enforce authorization, so all of it is enforced at the API.
Validated against OWASP, Auth0, Microsoft's Blazor WASM guidance, and Cloudflare's own "self-hosted
public app" topology (see Sources). The corollary rules are non-negotiable:

- **No secrets in the bundle, ever** (keys, connection strings, private logic). Treat it as public source.
- **The API validates auth on every request** — every endpoint, every method, not just the first call.
- The public bundle **reveals your API endpoints + DTO shapes** to anyone. Fine *because* those
  endpoints are gated — never rely on an endpoint being secret.

**When this is NOT acceptable:** if the *existence or shape* of the UI itself must be hidden
(unannounced product, endpoint enumeration is itself a risk). Then gate everything at the edge
instead — put the Access policy on the Pages hostname too, so outsiders hit the login wall and never
receive the bundle. For us, the UI is fine to show and the data is not → public shell, gated data.

```
 Browser ─▶ Pages static site (app + splash)            ◀ PUBLIC — no Access policy
              │
              │  splash ends → "Login" button  (or skipped if the session is cached)
              │  click → full-page redirect to Access login → back
              ▼
            API call ─▶ Cloudflare Access (edge) ─▶ Tunnel ─▶ ABox.Server
                          authn + allowlist          injects Cf-Access-Jwt-Assertion;
                                                     ABox.Server validates JWT → user data
```

## The two layers (do not conflate)

- **Gating** = the Access policy on the **API** decides who gets data. Config, no app code.
- **Identity for display** = client calls `get-identity` (convenience, **not** trusted).
- **Identity for data** = the **backend validates the JWT** on every request. The only real boundary.

## Flow graph — boot, login, requests

![Cloudflare Access auth flow — public boot/login on the left, gated requests on the right](auth-access-flow.svg)

<details>
<summary>Mermaid source (editable)</summary>

```mermaid
flowchart TD
    A([User opens app URL]) --> B["Pages serves app + splash<br/>PUBLIC — no Access policy"]
    B --> RT{"Returning from a<br/>login redirect?"}
    RT -->|"yes — skip splash"| M[Enter app]
    RT -->|no| C[Splash animation starts]
    C --> D{"Silent auth probe<br/>GET /api/me"}

    D -->|"200 — session cached"| E["Play splash fully,<br/>don't hang at the end"]
    E --> M
    D -->|"401 — no session"| F[Finish splash, reveal Login button]

    F --> G([Click Login — set return flag])
    G --> H["Full-page redirect to<br/>Cloudflare Access login"]
    H --> I["Authenticate<br/>(one-time PIN / Google)"]
    I --> J{Email on allowlist?}
    J -->|No| K["Blocked — no access"]
    J -->|Yes| L["Set CF_Authorization cookie,<br/>reload"]
    L --> B

    M --> N["Data request → /api/..."]
    N --> O["Cloudflare Access (edge):<br/>validates cookie,<br/>injects Cf-Access-Jwt-Assertion"]
    O --> P{"ABox.Server validates JWT<br/>issuer · audience · signature · expiry"}
    P -->|valid| Q["Return user-scoped data<br/>(keyed by verified email)"]
    P -->|invalid / direct-to-origin bypass| X[401]
    Q --> M

    classDef public fill:#e8f5e9,stroke:#43a047,color:#1b5e20;
    classDef gated fill:#fff3e0,stroke:#fb8c00,color:#e65100;
    classDef deny fill:#ffebee,stroke:#e53935,color:#b71c1c;
    class B,C,E,F,M public;
    class H,I,L,O,P,Q gated;
    class K,X deny;
```

</details>

Reading it: **green** = public surface (loads for anyone, no auth). **orange** = the gated path
(Access edge + backend JWT validation — the real boundary). **red** = denied. Two things to note:
the **`Returning from login redirect?`** check at the top is what makes the post-login reload **skip
the splash** and drop straight into the app (no second splash). And the cookie set at `L` is what
makes that returning probe resolve as authenticated — so the user logs in once and flows straight in.

## Splash as the public surface (login UX)

The existing splash screen ([[splash-and-loading]] / `docs/splash-and-loading.md`) is the public
landing surface — no separate marketing page needed.

1. **First load:** before the splash starts, check a `returning-from-login` flag (set in step 3).
   - **Flag set →** skip the splash entirely, straight into the app. *Don't replay it.*
   - **Flag absent →** play the splash normally (continue below).
2. Near the end of the splash, the app **silently probes auth** — a credentialed call to a gated API
   endpoint (e.g. `GET /me`) or `get-identity`.
   - **Session cached / valid →** no button; the splash **plays through fully (don't hang)** and
     flows straight into the app with data.
   - **Not authenticated →** reveal a **Login** button at the end and wait for the click.
3. Click → **set the `returning-from-login` flag**, then **full-page redirect** to the Access login
   (branded card, or straight to Google via instant-auth).
4. **On return** (post-login reload): step 1 sees the flag → **skip the splash, straight into the
   app** (the probe now resolves as authenticated); clear the flag. *Decided 2026-06-25 — refined:
   do **not** replay the splash after login, since the user just watched it before clicking Login.*

So "replay fully, don't hang" applies to the **already-authenticated fresh visit** (cached session) —
**not** the post-login return, which skips the splash outright.

Mechanics / caveats:
- **The flag must survive the redirect round-trip.** Use **`sessionStorage`** — it persists across
  the navigate-away-and-back within the same tab and clears when the tab closes (so a genuinely fresh
  visit later still shows the splash). `localStorage` would over-persist (skip the splash for days); a
  URL marker on the return URL is the fallback if storage is unavailable.
- Access login is a **redirect**, not an embeddable popup — the page leaves and returns. Detect the
  authenticated return and proceed. (A true in-page popup = build-your-own OIDC = Deferred.)
- **CORS preflight gotcha:** if app and API are different origins, the browser sends an `OPTIONS`
  preflight with no cookie → Access answers it with a 302 to login → the browser reports a CORS
  failure. Fix via Access's CORS settings on the API app, or bypass `OPTIONS` to origin.
  **Same-origin (`/api/*` via the tunnel) avoids this entirely** — preferred.
- Design the unauthenticated state around "redirect to login," not an inline JSON 401.

## Goal #1 — Gating (only certain people get in)

An **Access application** wraps the **API** hostname; an **Access policy** says who may pass.

- **Allowlist by email** (the friends' addresses) — simplest, recommended.
- Login method: **one-time PIN** (Cloudflare emails a code — zero IdP setup) is easiest for friends;
  **Google/GitHub** also available, and pairs with **instant auth** for the closest "click → Google
  → in" feel.
- **Edge-gating the Pages site** (Access policy on the Pages hostname) is the *other* option — the
  "hide everything" wall with no custom splash. Use it only as an interim "keep WIP private" measure,
  or when the UI itself must be hidden. The chosen model gates the **API**, not the shell.
- **"Certain devices":** Access is *user*-identity based. True device-binding (mTLS client certs, or
  WARP enrollment + device posture) is much heavier — each device installs a cert or the WARP client.
  **Punt it.** Per-user email allowlist is the right call and yields the identity Goal #2 needs.

## Goal #2 — Identity (per-user data / profiles)

Two pieces, only the second is security-bearing.

### Layer A — client display (convenience, untrusted)
The WASM app GETs (with the Access cookie):
```
/cdn-cgi/access/get-identity   →  { email, name, ... }
```
Use it to greet the user and select their profile in the UI. **Never gate data on this** —
client code is editable by anyone.

### Layer B — backend validation (the real boundary)
The **backend (ABox.Server) sits behind Access**. On every request Cloudflare injects a signed JWT
in the **`Cf-Access-Jwt-Assertion`** header. ABox.Server validates it and reads the verified identity:

- **Issuer:** `https://<team>.cloudflareaccess.com`
- **Signing keys (JWKS):** `https://<team>.cloudflareaccess.com/cdn-cgi/access/certs`
- **Audience:** the Access application's **AUD tag** (per-app, in the Access app config)
- **Key rotation:** every 6 weeks; old keys valid 7 more days. Match the JWT's `kid` against JWKS —
  let the JWT library refresh JWKS automatically, never hardcode a key.
- Validate the `Cf-Access-Jwt-Assertion` **header**, not the `CF_Authorization` cookie (the cookie
  isn't guaranteed to be forwarded).
- **Validate at the origin even though Access is in front** (defense in depth) — so a request that
  *bypasses* Cloudflare and hits the origin directly is still rejected.

**.NET wiring sketch** (ABox.Server — *server-repo work*; confirm exact `Authority`/metadata against
Cloudflare's "Validate JWTs" doc):

```csharp
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.Authority = "https://YOURTEAM.cloudflareaccess.com";
        // JWKS lives at /cdn-cgi/access/certs; JwtBearer's ConfigurationManager
        // refreshes it, so key rotation (kid match) is handled for you.
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer   = true, ValidIssuer   = "https://YOURTEAM.cloudflareaccess.com",
            ValidateAudience = true, ValidAudience = "YOUR_ACCESS_APP_AUD_TAG",
            ValidateLifetime = true,
        };
        // Access passes the token in a custom header, not Authorization: Bearer.
        o.Events = new JwtBearerEvents
        {
            OnMessageReceived = ctx =>
            {
                var t = ctx.Request.Headers["Cf-Access-Jwt-Assertion"].FirstOrDefault();
                if (!string.IsNullOrEmpty(t)) ctx.Token = t;
                return Task.CompletedTask;
            }
        };
    });
```
Then `[Authorize]` the endpoints; read `User.FindFirst("email")` (claim name to confirm) to scope
`/projects` etc. to that user.

## Login page: branding & session lifetime

- **Branding (account-wide):** org name, **logo**, custom header/footer text, background color. One
  look for *all* apps (not per-app); it styles Cloudflare's login *card*, not arbitrary HTML. The
  2026 refresh adds dark mode + mobile responsiveness. (Full custom HTML is only offered for the
  *denied/block* page, not the login.)
- **Session caching:** after the first login a session cookie carries the user through with **no
  prompt** until it expires. **Session Duration** is configurable (default **24h**; ~30 min up to
  **1 month**). Set it long (1 week+) for friends so re-login is rare; even then re-entry is silent
  if they're still signed into Google / via instant-auth. Cookie is **per-browser/device** and
  **per-hostname** (SSO makes the second hostname transparent). Removing someone from the allowlist
  or revoking their session locks them out on the next check.

## Cross-origin: app vs api

If the app is `app.example.com` and the API is `api.example.com`, browser API calls are
**cross-origin**: need `credentials: 'include'` + an Access **CORS** allowance on the API app, and
you hit the preflight gotcha above. **Same origin** — serve the app at `example.com/` and route
`example.com/api/*` through the tunnel to ABox.Server — gives one hostname, no CORS, one cookie.
**Prefer same-origin.** (CLAUDE.md notes ABox.Server is CORS-open for dev; that's orthogonal to Access.)

## The prerequisite this forces

- **Edge-gate the public Pages shell** (the "hide everything" wall, no identity): works today on
  `*.pages.dev`, **no domain needed**.
- **Functional gating + per-user data** (the chosen model): the **API must be behind Access** →
  backend on a Cloudflare hostname → **named tunnel + a domain** (see [[sharing-deployment-plan]]).
  So the real flow is what justifies buying the domain (~$10/yr).

## Phased plan

1. *(Optional interim)* Edge-gate the Pages site to keep WIP private — a plain wall, no identity,
   no domain. Skip if the demo can stay public.
2. **Domain + named tunnel** for ABox.Server (prerequisite for everything real).
3. **Access app on the API** (allowlist friends) + **backend JWT validation** (the .NET wiring above);
   `[Authorize]` endpoints.
4. **Splash login UX:** silent auth probe → Login button when unauthenticated → redirect login →
   on return replay the splash fully and flow straight in.
5. **Per-user data + greet-by-name:** server scopes data to the verified email; client personalizes
   via `get-identity`.

## Decisions to make when we implement

- Team name (becomes `<team>.cloudflareaccess.com`).
- Login method: one-time PIN vs Google/GitHub (+ instant auth?).
- Domain registration (Cloudflare Registrar, ~$10/yr) — needed at phase 2.
- Same-origin (`/api/*` via tunnel) vs split `app.`/`api.` subdomains — prefer same-origin.
- Session Duration (recommend 1 week+ for friends).
- Profile data model in ABox.Server keyed by the verified email/sub (server-repo work).

## Deferred

| Item | Trigger to revisit | Why not now |
|------|--------------------|-------------|
| Device-level binding (mTLS / WARP posture) | A real "this exact device only" requirement | Heavy per-device setup; email allowlist covers the sharing/testing need |
| In-app OIDC login (popup, identity inside the app) | Public self-signup, or wanting login with no page redirect | Access is far less work while the audience is a known, small group |
| Per-app fine-grained authz (roles/groups) | More than one access tier among users | Single "allowed friend" tier is enough to start |

## Sources

- [OWASP Authorization Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html) — never rely on client-side checks; enforce server-side / at the gateway
- [Microsoft Learn — Secure ASP.NET Core Blazor WebAssembly](https://learn.microsoft.com/en-us/aspnet/core/blazor/security/webassembly/) — client code is modifiable; no secrets in client; enforce at the API
- [Auth0 — Authentication & Authorization Flows](https://auth0.com/docs/get-started/authentication-and-authorization-flow) — public client gets tokens; the API enforces
- [Cloudflare — Self-hosted public application + Access](https://developers.cloudflare.com/cloudflare-one/access-controls/applications/http-apps/self-hosted-public-app/)
- [Cloudflare — Secure application delivery reference architecture](https://developers.cloudflare.com/reference-architecture/design-guides/secure-application-delivery/)
- [Cloudflare — Validate JWTs at the origin (Cf-Access-Jwt-Assertion, certs, rotation)](https://developers.cloudflare.com/cloudflare-one/access-controls/applications/http-apps/authorization-cookie/validating-json/)
- [Cloudflare — CORS with Access](https://developers.cloudflare.com/cloudflare-one/access-controls/applications/http-apps/authorization-cookie/cors/)
- [Cloudflare — Access on Pages](https://developers.cloudflare.com/pages/functions/plugins/cloudflare-access/)
- [Cloudflare — Application token / get-identity](https://developers.cloudflare.com/cloudflare-one/access-controls/applications/http-apps/authorization-cookie/application-token/)
- [Zero Trust plans & pricing (50-user free)](https://www.cloudflare.com/plans/zero-trust-services/)
