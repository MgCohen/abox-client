# ABox.Client.Welcome — the public front door

The tiny public landing page for the ABox client (docs/auth-phase1-gating.md): it plays the
Morph-aperture brand splash to its settled state, then reveals a **Sign in** link — a plain
top-level navigation to the fully Access-gated app host (`https://app.duckduckweasel.com`).
No session → Cloudflare Access intercepts with its login page; live session → straight into
the app. The page itself is public by design; the gate is entirely Cloudflare's.

**Pure static** — no `.csproj`, no Blazor, no build: just `wwwroot/` (HTML + CSS + the inline
theme pre-paint script). `scripts/deploy-cloudflare-pages.sh` detects the missing project file
and uploads `wwwroot/` as-is; production deploys land on the `abox-welcome` Pages project
(deploy-production.yml), and a `preview:welcome` PR label previews a branch of it.

The splash markup/CSS are an **intentional adapted copy** of the app splash
(`src/ABox.Client.Ui/wwwroot/{css/splash.css,js/splash.js}` + the MAUI head's `index.html` —
the web head no longer plays a splash, since this page owns the brand moment): this page
can't consume RCL `_content`, and it diverges on purpose — the intro here never exits
(the page is the destination); it settles and reveals the link instead. Keep the intro
sequence in sync when the app splash changes.
