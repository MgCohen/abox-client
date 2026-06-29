# Deploy rollout plan — public client on Cloudflare Pages

Status + acceptance tracker for getting the ABox front-end apps onto public,
shareable URLs. This is the **plan**; the **how-to** lives in
[`deploy-cloudflare-pages.md`](deploy-cloudflare-pages.md).

> **Superseded (later):** the per-app callers this plan describes
> (`deploy-demo.yml` / `deploy-app.yml` / `deploy-doc-render.yml`, each with its
> own `paths:` filter) were consolidated into a single matrix-driven
> `deploy-production.yml` that deploys all apps on every push to `main` (no path
> filters). The notes below are kept as a point-in-time record; for the current
> shape see [`deploy-cloudflare-pages.md`](deploy-cloudflare-pages.md).

---

## Goal & scope

- **Goal:** the **main client** reachable on a public link — testable on other
  devices, shareable with friends.
- **In scope (this repo):** the **client apps** + the **generic deploy
  machinery** that other repos can reuse.
- **Out of scope:** **backend hosting** — owned by the server repo. The deployed
  client may show **empty / fake data**, and that is an accepted success here.
- **Deferred:** friends-only access gating (see `auth-access-plan.md` when it
  lands), custom domain, Aspire local control panel.

---

## Definition of done (expected results)

All must hold. These are the acceptance criteria for "done". **All met (2026-06-25).**

- [x] **R1 — Client runs properly.** The main client (`abox-app`) loads its shell
  on a public `*.pages.dev` URL from any device. Empty/fake data is acceptable
  (no reachable backend yet). → `https://abox-app.pages.dev` HTTP 200,
  `<title>A.Box</title>`; `HostBaseAddress` still `localhost:5179` so data is empty.
- [x] **R2 — Single upload flow.** Exactly one deploy primitive
  (`scripts/deploy-cloudflare-pages.sh`), invoked two ways from the same script:
  automatically by **GitHub Actions**, or **manually** by a person locally. → CI
  callers and the local preview both shell out to the same script.
- [x] **R3 — Branch deploys without merging.** Pushing a branch / opening a PR
  produces a working **preview URL** (`<branch>.<project>.pages.dev`) without
  touching production. → PR #27 preview
  `https://feat-publish-main-client.abox-app.pages.dev` HTTP 200, production untouched.
- [x] **R4 — Generic & replicable.** The machinery (script + workflow + doc) is
  parametrized and self-contained enough to copy to the **server repo** or any
  other repo by changing a small, documented config surface. → reusable engine
  (`deploy-pages.yml`) + ~12-line callers; the only per-app surface is two
  `with:` values + a `paths:` filter.
- [x] **R5 — Documented.** A cold-readable doc explains how to **operate, edit,
  and customize** the pipeline (add an app, replicate on a new repo,
  troubleshoot). → `deploy-cloudflare-pages.md` reconciled to the engine+callers
  model (§5 add an app, §6 replicate incl. server caveat, §9 troubleshooting).

---

## Status snapshot (2026-06-25)

- ✅ **Demo app live:** `abox-demo.pages.dev` (push → prod, PR → preview),
  validated by real CI runs.
- ✅ Deploy primitive, workflow, and ops doc merged (PR #24) + whitespace-cred
  fix (PR #25). The production deploy on `main` is green.
- ✅ **Main client wired + validated:** `abox-app` Pages project created; a local
  preview deploy renders the shell (empty data, as expected) at
  `local-preview.abox-app.pages.dev` (HTTP 200).
- ✅ **CI refactored to reusable engine + per-app callers** (`deploy-pages.yml`
  engine; `deploy-demo.yml` / `deploy-app.yml` callers). How-to reconciled.
- ✅ **Main client LIVE in production:** PR #27 merged; both production deploys
  green; `https://abox-app.pages.dev` HTTP 200 (A.Box shell, empty data as
  expected). Demo unaffected by the refactor (`abox-demo.pages.dev` HTTP 200).
- ✅ **All Definition-of-Done criteria (R1–R5) met.**

---

## Steps

### Phase 0 — Demo app + reusable pipeline ✅ DONE
- [x] Confirmed both deployable front-ends ("heads" — the Morph **demo** and the
      **main client**) are Blazor WASM (static) → publishable to Pages.
- [x] Chose **GitHub Actions + Wrangler Direct Upload** — CI builds, Wrangler
      uploads the finished static files (no .NET on CF's build image; this also
      skips the 500-builds/month quota; same script runs locally and in CI).
- [x] `scripts/deploy-cloudflare-pages.sh` — the single deploy primitive.
- [x] Workflow: push → prod, PR → preview, manual dispatch.
- [x] Repo secrets `CLOUDFLARE_API_TOKEN` + `CLOUDFLARE_ACCOUNT_ID`.
- [x] `abox-demo` Pages project created (Direct Upload); live + verified.
- [x] Ops doc `deploy-cloudflare-pages.md`; `.gitattributes` pins `*.sh` to LF.

### Phase 1 — Publish the main client ✅ DONE
- [x] **Leave `HostBaseAddress` as-is** in `src/ABox.Client.Web/wwwroot/appsettings.json`.
      With no reachable backend the client renders the shell with empty data —
      the accepted success. This is the **single swap-point** for when the server
      repo provides a public URL. (Confirmed: deployed `appsettings.json` still
      serves `http://localhost:5179/`.)
- [x] Create the `abox-app` Pages project:
      `wrangler pages project create abox-app --production-branch=main`.
- [x] Refactor CI to a **reusable engine + thin per-app callers** — the app is an
      *input*, so the flow is generic and scales to N projects:
  - [x] convert `.github/workflows/deploy-pages.yml` into a **reusable engine**
        (`on: workflow_call`, inputs `project_path` + `pages_project`) holding all
        the build/deploy boilerplate; it calls the one deploy script.
  - [x] add caller `deploy-demo.yml` → demo inputs + demo `paths:`.
  - [x] add caller `deploy-app.yml` → `src/ABox.Client.Web` / `abox-app`; `paths:`
        scoped to `src/ABox.Client.Web/**`, `src/ABox.Client.Ui/**`,
        `lib/contracts/**`.
  - [x] result: adding a future project = one ~12-line caller; the engine is
        untouched. (A backend like the server can't share this *Pages* engine —
        it needs its own same-shaped engine; see Phase 2.)
- [x] Open a PR; confirm the PR's **preview** deploy of `abox-app` loads (empty
      data OK) → exercises **R3**. (PR #27; CI preview
      `feat-publish-main-client.abox-app.pages.dev` → HTTP 200, A.Box shell.)
- [x] Merge → confirm `abox-app.pages.dev` loads on a remote device → **R1**.
      (Merged; production CI deploy green; `abox-app.pages.dev` → HTTP 200.)

### Phase 2 — Lock in the generic machinery + finish docs ✅ DONE
- [x] Confirm the deploy script carries **zero repo-specific values** (it takes
      `<project-path> <pages-project-name> [branch]`) → **R2 / R4**.
- [x] Update `deploy-cloudflare-pages.md`:
  - [x] the **reusable-engine + per-app-caller** model
  - [x] **add an app** (copy a caller file, change two values + `paths:`)
  - [x] **replicate on a new repo** — including the **server repo**: reuse the
        *pattern* (reusable engine + thin per-app callers + secrets + a deploy
        script + this doc). Static front-ends (`app`, `demo`, `otherApp`) share
        the **Pages** engine; the **server** gets its own same-shaped engine whose
        deploy step ships a service instead of uploading to Pages.
  - [x] **operate / edit / customize** + troubleshooting → **R5**.

### Out of scope / future (tracked elsewhere)
- Backend public URL (server repo) → then flip `HostBaseAddress` so the client
  shows real data.
- Friends-only gating (`auth-access-plan.md`), custom domain, Aspire control
  panel.

---

## How we verify (acceptance tests)

| Result | Check |
| --- | --- |
| **R1** | Open `https://abox-app.pages.dev` on a phone → shell renders (HTTP 200). |
| **R2** | `bash scripts/deploy-cloudflare-pages.sh src/ABox.Client.Web abox-app <branch>` locally produces the same deploy as CI. |
| **R3** | Open a PR → a `https://<branch>.abox-app.pages.dev` preview appears and loads. |
| **R4** | The only per-app surface is a workflow file's two deploy-script arguments (project path + project name) plus its `paths:` filter. |
| **R5** | Someone new can follow `deploy-cloudflare-pages.md` to add an app or stand up a new repo unaided. |

---

## Pointers

- **Operate / how-to:** [`deploy-cloudflare-pages.md`](deploy-cloudflare-pages.md)
- **Deploy primitive:** `scripts/deploy-cloudflare-pages.sh`
- **Workflows:** `.github/workflows/deploy-pages.yml` (reusable engine) +
  `deploy-demo.yml` / `deploy-app.yml` (per-app callers)
- **Live demo:** https://abox-demo.pages.dev
- **Main client:** https://abox-app.pages.dev (live after the merge below)
