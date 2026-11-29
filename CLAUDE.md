# CLAUDE.md

Guidance for working in this repo. See `README.md` for the project overview and
`Directory.Build.props` for build conventions (net10.0, nullable, warnings-as-errors,
single `/artifacts` output sink).

Sibling repo: the backend lives at `C:\Unity\A.Box-server` (the **ABox.Server**) —
the source of live data and the origin of some shared tooling (e.g. the
`thermo-nuclear-code-quality-review` skill).

Deploying the front-end apps to public Cloudflare Pages URLs (GitHub Actions +
Wrangler, with branch previews): `docs/deploy-cloudflare-pages.md`.

**Preview any branch (label-armed) — agent how-to.** To give a PR a live preview,
add a `preview:<app>` label to it: `preview:demo` → `src/ABox.Morph.Demo`
(which also previews every hosted spike at `/spikes/<slug>`), `preview:client` →
`src/ABox.Client.Web`, `preview:welcome` → `src/ABox.Client.Welcome` (the public
sign-in front door), or `preview:<project path>` for anything else. CI then deploys it to
`https://<branch>.abox-previews.pages.dev` and comments the URL on the PR; every
push refreshes it. Remove the label (or close/merge the PR, or delete the branch)
to tear it down. Set/remove the label with the GitHub MCP `issue_write` tool
(update `labels`) or `gh pr edit <n> --add-label/--remove-label`. **Don't run
`wrangler` in a cloud session — no Cloudflare creds there; the label hands the
deploy to CI, which has the secrets.** Full lifecycle + the manual (human / local
script) paths: `docs/deploy-cloudflare-pages.md` §4.2–§4.3.

## Sending the user content & files (screenshots, prints, video)

**Deployable app? Keep a live preview armed — by default.** If what you changed renders in a
front-end app with a preview path — any `ABox.Client.*` head, `ABox.Morph.Demo`, or any `spike/*`
app (anything `preview-deploy.yml` can build) — arm the PR with the `preview:<app>` label (see
"Preview any branch" above). The deploy **auto-refreshes on every push** to the same
`https://<branch>.abox-previews.pages.dev`, so once it's armed each commit hands the user a current,
interactive preview for free — the best way to review a UI change. So default to having one armed;
there's no per-commit step.

This doesn't replace screenshots — they're still useful for pointing at a specific detail without
making the user navigate, and the two complement each other. The one hard rule when you send an
image is to keep it **phone-sized** (see the Cloud/remote note below) so it doesn't fail to render.

When you send a file: check whether the session is **cloud or local** first, then:

- **Cloud / remote** (web, iOS, Dispatch): send with `SendUserFile` — it renders inline in
  the chat. Keep images **phone-sized**: capture a normal viewport (e.g. ≤ ~900 px wide, scale 1),
  not a full-page strip — a multi-thousand-pixel-tall PNG won't decode on mobile and shows as a
  broken chip.
- **Local** (Claude Code Desktop / Code tab): `SendUserFile` only shows a dead file chip.
  Instead, write the file to **`.prints/`** (gitignored scratch dir at the repo root) and
  post a **repo-relative, forward-slash** link — e.g. `[grid.png](.prints/grid.png)` — which
  the user clicks to open in the preview pane.

Local do / don't:

- ✅ Always put content under **`.prints/`** (create it if missing) — one place, no scattering.
- ✅ Paths **inside the repo**, **forward slashes** only.
- ❌ No absolute paths, backslashes, or paths outside the repo (incl. OS temp) — the preview
  pane won't open them.
- ❌ Don't commit prints, don't pop Explorer.

## Build & test

```
dotnet build ABox.Client.slnx
dotnet test  ABox.Client.slnx                     # ArchTests + ABox.Morph.Tests (xUnit)
dotnet watch --project src/ABox.Morph.Demo     # Morph showcase on http://localhost:5210, hot reload
```

**In a Claude Code on the web (cloud) session, restore first.** The private `ABox.Api` package
can't be restored with the proxy-sentinel `GH_TOKEN`, so a fresh cloud build fails with a `401`
(or `NETSDK1004`, no `project.assets.json`) until you run, once at the start of the session:

```
bash scripts/cloud-restore.sh                      # cloud only ($CLAUDE_CODE_REMOTE=true)
```

It registers the `GH_PACKAGES_TOKEN` env var as the user-level NuGet credential (and skips the MAUI head).
Then build/test specific projects, e.g. `dotnet build src/ABox.Client.Web`. This is in-session by
necessity — the dashboard setup script has neither the repo nor the token. Full rationale and the
optional `SessionStart` hook: `docs/cloud-environment-setup.md`.

`spike/web` holds the retired original SPA prototype — superseded by `ABox.Client.Ui`,
excluded from `ABox.Client.slnx`, kept only as reference (see `spike/web/README.md`). Don't
build it; the real client is `ABox.Client.*`.

## Shared contracts (server → client)

The server's wire DTOs (`ProjectDto`, the Inbox records, etc.) come from the **`ABox.Api`
NuGet package**, published from the ABox.Server repo to GitHub Packages — the single source of
truth. `ABox.Client.Ui.csproj` has one `<PackageReference Include="ABox.Api" />`; client code
binds the server namespaces directly (e.g. `ABox.Features.Projects.Api`,
`ABox.Features.Inbox.Api`). The heads are thin hosts and author no contract-typed components,
so only the shared UI (RCL) imports them.

- **Restore needs auth.** GitHub Packages requires a token even for public packages. The feed
  (`github-abox`) is declared in [`nuget.config`](nuget.config) with no credential. Each machine
  registers its own token (`read:packages`) in its user-level NuGet config: locally one time
  (see `docs/shared-contracts.md`), in CI and cloud sessions from the `GH_PACKAGES_TOKEN` secret.
  Dependabot uses the same secret through `.github/dependabot.yml`.
- **Source-mapped:** `ABox.*` resolves only from `github-abox`, everything else from nuget.org
  (dependency-confusion guard). Lockfile (`packages.lock.json`) pins the resolved version.
- **Updates are automated:** the server tags a release → publishes a new `ABox.Api` version →
  Dependabot opens a PR here (`.github/dependabot.yml`) → review the DTO diff and merge.
- **No compile-time safety across the wire:** a shape mismatch surfaces as a runtime JSON error.
  A major (breaking) version bump from the server is the signal to check client bindings.

How-to (consume the package, add auth, what Dependabot does): `docs/shared-contracts.md`. (The
old vendored-DLL mechanism — `lib/contracts/` + `tools/sync-contracts.ps1` — was retired in
favor of the package.)

## The client app (`ABox.Client.*`)

One shared UI, three heads — see README "one UI, three heads". UI lives in
`src/ABox.Client.Ui` (RCL); the heads are thin hosts:

```
dotnet run   --project src/ABox.Client.Web                              # web head → :5210
dotnet build src/ABox.Client.Maui -f net10.0-windows10.0.19041.0 -t:Run # PC head (native window)
dotnet build src/ABox.Client.Maui -f net10.0-android -t:Run            # mobile head (emulator)
```

**Responsive convention:** values come from the theme's layout tokens (`--morph-space-*`,
`--morph-radius-*`, `--page-*`, `--tap-min`); a component's narrow form is an `@container` rule
in its own CSS — never a viewport `@media` in components (legal only in app-shell CSS). See
`docs/mobile-responsiveness-strategy.md` + the Morph README's
"Responsive behaviour"; the guardrail is the 390×844 probe
(`tests/ABox.Morph.Browser/specs/mobile-viewport.spec.mjs`).

Live data comes from the sibling **ABox.Server** (`C:\Unity\A.Box-server`):
`dotnet run --project src/Host` serves `GET /projects` on `http://localhost:5179`
(CORS-open, stub-backed — no `projects.json` needed). The web head reads the base
URL from `wwwroot/appsettings.json` (`HostBaseAddress`); the MAUI head compiles it
into `MauiProgram.DefaultHostBaseAddress` (use `10.0.2.2` for the Android emulator).

Notes: `ABox.Client.Maui` is in the solution, so a bare `dotnet build`/`dotnet test`
also builds its native targets — build the specific project for a fast Morph loop. The
MAUI head's local `Directory.Build.props` is required (the root props' singular TFM
breaks MAUI multi-targeting).

### Verifying the heads with Playwright (manual probes, not in the suite)

Two throwaway probes live under `tests/ABox.Morph.Browser/` (need the one-time
`pwsh tools/setup-worktree.ps1` first; both expect the server on :5179):

- **Web head** — `node verify-client.mjs` loads `http://localhost:5210` and asserts the
  project cards render with no console errors.
- **PC/MAUI head** — Playwright can't screenshot a native window, but the MAUI window
  *is* a WebView2 (Chromium). Launch the app with its remote-debugging port, then attach
  over CDP — `verify-maui.mjs` reads the real Blazor DOM inside the native window:

  ```
  WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=9222" \
    dotnet build src/ABox.Client.Maui -f net10.0-windows10.0.19041.0 -t:Run   # then, once the window is up:
  node verify-maui.mjs   # chromium.connectOverCDP(:9222) → asserts cards + console
  ```

  `browser.close()` in the probe only detaches CDP; it does not close the app window.

## Verifying behavior in a real browser (Playwright)

Morph is an animation/FLIP engine, so the things that matter most — concurrent
transitions, FLIP scale, no stuck leavers/transforms — can only be checked by
running the demo and inspecting the live DOM. We use **Playwright (Node)** for this.

- The tests live at `tests/ABox.Morph.Browser/` on the **`@playwright/test`** runner
  (`^1.60.0`, **Chromium only** — Firefox/WebKit are not installed). `node_modules`
  is gitignored, so each fresh checkout/worktree needs a one-time setup —
  `pwsh tools/setup-worktree.ps1` (runs `npm ci` + `playwright install chromium`).
- The probe is `tests/ABox.Morph.Browser/specs/morph-layout.spec.mjs` — it drives the
  `/layout` page, samples `document.getAnimations()` + computed transforms across
  each transition, and asserts the engine settles cleanly (no orphan leavers, stuck
  FLIP transforms, dupes, or console errors). A final `visual:` test holds a
  `toHaveScreenshot` baseline of the settled grid (the before/after diff surface).

To run it:

```
pwsh tools/setup-worktree.ps1                      # once per checkout (npm ci + chromium)
cd tests/ABox.Morph.Browser
npm test                                           # auto-boots the demo on :5210 if it's down
```

The runner's `webServer` starts `dotnet run --project src/ABox.Morph.Demo` itself when
nothing serves `:5210`, and reuses a `dotnet watch` you already have running. Other
scripts: `npm run test:ui` (UI mode), `npm run test:update` (accept intended visual
changes), `npm run report` (HTML report — traces/video captured on failure).

The probe assertions mirror `Layout.razor`'s `Layouts[]` / `Next()` — keep them in
sync when those change. It only runs when invoked manually; it is **not** wired into
`dotnet test` / CI.

Note: this is the Node binding, by design — the assertions are browser-native JS
(`getAnimations`, `getComputedStyle`), so a .NET Playwright port would buy toolchain
unification but not capability. Don't reach for the .NET integration without a
specific reason to.
