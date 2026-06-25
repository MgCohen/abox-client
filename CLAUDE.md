# CLAUDE.md

Guidance for working in this repo. See `README.md` for the project overview and
`Directory.Build.props` for build conventions (net10.0, nullable, warnings-as-errors,
single `/artifacts` output sink).

Sibling repo: the backend lives at `C:\Unity\A.Box-server` (the **ABox.Server**) —
the source of live data and the origin of some shared tooling (e.g. the
`thermo-nuclear-code-quality-review` skill).

Deploying the front-end apps to public Cloudflare Pages URLs (GitHub Actions +
Wrangler, with branch previews): `docs/deploy-cloudflare-pages.md`.

## Sending the user content & files (screenshots, prints, video)

Check whether the session is **cloud or local** first, then:

- **Cloud / remote** (web, iOS, Dispatch): send with `SendUserFile` — it renders inline in
  the chat.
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

`spike/web` holds the retired original SPA prototype — superseded by `ABox.Client.Ui`,
excluded from `ABox.Client.slnx`, kept only as reference (see `spike/web/README.md`). Don't
build it; the real client is `ABox.Client.*`.

## Shared contracts (server → client)

The server's wire DTOs (`ProjectDto`, etc.) are **vendored** into `lib/contracts/` as
committed DLLs — the client builds without an ABox.Server checkout. To refresh after the
server's contracts change:

```
pwsh tools/sync-contracts.ps1            # -ServerPath / -SkipBuild / -NoVerify available
```

It discovers every `*.Contracts.csproj` on the server (by convention — no hardcoded list),
builds them in Release, syncs the DLLs into `lib/contracts/`, stamps `manifest.json` (with
the server commit), and runs a client build to prove they compile. `ABox.Client.Ui.csproj`
references `lib/contracts/*.dll` via a **glob**, so a new contract assembly needs no csproj
edit — it's picked up automatically and flows into every head's output at runtime. Client
code binds to the server namespaces directly (e.g. `ABox.Features.Projects.Contracts`); the
heads are thin hosts and author no contract-typed components, so only the shared UI (RCL)
imports them. Note: a vendored binary has no version negotiation — if the server's DTO
shape changes, re-run the sync (and commit `lib/contracts/`) or you'll get runtime JSON
mismatches rather than compile errors.

Step-by-step how-to (refresh a contract, add a new feature): `docs/shared-contracts.md`.

## The client app (`ABox.Client.*`)

One shared UI, three heads — see README "one UI, three heads". UI lives in
`src/ABox.Client.Ui` (RCL); the heads are thin hosts:

```
dotnet run   --project src/ABox.Client.Web                              # web head → :5210
dotnet build src/ABox.Client.Maui -f net10.0-windows10.0.19041.0 -t:Run # PC head (native window)
dotnet build src/ABox.Client.Maui -f net10.0-android -t:Run            # mobile head (emulator)
```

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
