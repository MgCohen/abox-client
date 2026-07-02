# Deploying to Cloudflare Pages (GitHub Actions + Wrangler)

How the Blazor WebAssembly apps in this repo get published to a public URL, how
to do it again, and how to replicate the whole setup on another repo. Written to
be read cold — no prior context assumed.

---

## 1. The model in one paragraph

Each app is a **Blazor WebAssembly** project, which `dotnet publish` compiles to
a folder of static files (`wwwroot/`). We host that folder on **Cloudflare
Pages**. We do **not** use Cloudflare's native "connect your Git repo" build.
Instead, **GitHub Actions** builds the app and **Wrangler** (Cloudflare's CLI)
uploads the finished files via **Direct Upload**. GitHub watches the repo;
Cloudflare just receives files and serves them.

```
git push / open PR
      │
      ▼
GitHub Actions runner ── dotnet publish ──▶ publish/<name>/wwwroot
      │                                            │
      │                            wrangler pages deploy (Direct Upload)
      ▼                                            ▼
  (same script you can run locally)        Cloudflare Pages  ──▶  public URL
```

### Why this way (vs. Cloudflare's native Git build)

| | Native Git build | **This setup (Actions + Wrangler)** |
| --- | --- | --- |
| Who builds | Cloudflare's image (no .NET preinstalled) | GitHub Actions (full control, cached) |
| Build speed | Slow (reinstalls the .NET SDK each run) | Fast (SDK + NuGet cached) |
| Build quota | Counts against Pages' 500 builds/month | **Direct Upload does not count** |
| Run locally | No | **Yes — same script** |
| Git metadata | Automatic | We pass `--commit-hash` ourselves |

The headline benefit is the **one deploy primitive, two triggers**: the exact
same `scripts/deploy-cloudflare-pages.sh` runs on your machine for instant
manual deploys *and* inside CI for automated ones.

### Production vs. preview

Branch decides it. A deploy whose branch is the project's **production branch**
(`main`) publishes to production; **any other branch** becomes a **preview**
with its own stable URL — this is how you ship a branch to test before merging.

- Production: `https://<project>.pages.dev`
- Branch preview (stable alias): `https://<branch>.<project>.pages.dev`
- Per-commit preview (unique): `https://<hash>.<project>.pages.dev`

---

## 2. The moving parts in this repo

| Path | What it is |
| --- | --- |
| `scripts/deploy-cloudflare-pages.sh` | The single deploy primitive. Builds one app and uploads it. Generic — takes `<project-path> <pages-project-name> [branch]`, no repo-specific values baked in. |
| `.github/workflows/deploy-pages.yml` | **Reusable engine.** All the CI build/deploy boilerplate, once. Has no triggers of its own (`on: workflow_call`) — it runs only when a caller invokes it, with the app passed as inputs (`project_path`, `pages_project`). |
| `.github/workflows/deploy-production.yml` | **The one production caller.** Holds the trigger (push to `main`, plus manual dispatch) and a **matrix** of every production app; calls the engine once per app. No `paths:` filters — every push to `main` redeploys all apps (a no-op for unchanged static bundles). |
| `.github/workflows/preview-deploy.yml` | **Label-armed branch preview** (deploy). On a PR, a `preview:<app>` label arms it; every push then redeploys the chosen app to a per-branch alias on the shared `abox-previews` project. Self-contained (calls the deploy *script* directly, not the engine) and auto-creates the project on first use. See §4.2. |
| `.github/workflows/preview-teardown.yml` | **Label-armed branch preview** (teardown). Deletes a branch's deployments **and** the PR comment when the label is removed, the PR is closed/merged, or the branch is deleted. See §4.2. |
| `docs/deploy-cloudflare-pages.md` | This document. |

The split is deliberate: the **engine** owns *how* to build+deploy (one place to fix or improve); the **production caller** owns *when* (push to `main`) and *which apps* (the matrix). Adding an app is a one-line matrix row, never an engine edit — see §5.

> **Why no `paths:` filters?** They were brittle and implicit: a shared change
> (e.g. `src/ABox.Morph/**`, which both the client and the demo build on) had to be
> listed in *every* app's filter or that app silently wouldn't redeploy, and you
> couldn't tell from a PR what would ship. Deploying **all** apps on every push to
> `main` is deterministic instead — production always equals `main`. The cost is a
> few redundant builds per merge, which is cheap for static WASM (and an unchanged
> bundle re-uploads as a no-op).

Apps wired up today (all rows of the matrix in `deploy-production.yml`):

| App | Project path | Pages project | Needs backend? |
| --- | --- | --- | --- |
| Morph demo / sandbox | `src/ABox.Morph.Demo` | `abox-demo` | No — fully self-contained |
| Main client | `src/ABox.Client.Web` | `abox-app` | Yes — loads with empty data until the API is reachable (see §7) |

> **Spikes are no longer their own production apps.** They are hosted *inside* the
> Morph demo at `/spikes/<slug>` (lazy-loaded), so they deploy for free with `abox-demo`
> — no matrix row, no separate Pages project. `abox-doc-render` was retired when
> `spike/doc-render` moved under the demo host. See `docs/spike-hosting-plan.md`.

> **Previews are separate from this table.** The rows above are *production* apps,
> each with its own Pages project, published on push to `main`. To preview **any
> branch** — an in-place engine/client change *or* a spike — you do **not** add a
> matrix row: use the **label-armed preview** system (§4.2), which deploys to one
> shared **`abox-previews`** project that is created automatically on first use.

---

## 3. One-time setup (per repo)

Do this once. Steps marked **(you)** require account access and cannot be
scripted.

### 3.1 Create a Cloudflare API token — (you)

1. Cloudflare dashboard → **My Profile** → **API Tokens** → **Create Token**.
2. Use the **"Edit Cloudflare Workers"** template, or a custom token with at
   least **Account → Cloudflare Pages → Edit**.
3. Copy the token value (shown once).

Also grab your **Account ID**: dashboard → any domain / Workers & Pages → the
**Account ID** in the right sidebar.

### 3.2 Add the two GitHub repo secrets — (you)

Repo → **Settings** → **Secrets and variables** → **Actions** → **New repository
secret**:

- `CLOUDFLARE_API_TOKEN` = the token from 3.1
- `CLOUDFLARE_ACCOUNT_ID` = your account id

> Secrets are encrypted and are **not** exposed to pull requests from forks. On
> a **private** repo (this one), only collaborators can open PRs, so preview
> deploys on PRs work. If you ever make the repo **public**, revisit this — do
> not run the token against untrusted forked PR code.

### 3.3 Create the Pages project(s) — (you, once each)

Direct Upload needs the project to exist first. Locally, after `wrangler login`
(see 3.4):

```bash
wrangler pages project create abox-demo --production-branch=main
```

Repeat per app (`abox-app`, …). The `--production-branch` value must match the
branch your production deploys come from (`main`).

### 3.4 (Optional) Enable local deploys — (you)

To run the script from your machine, authenticate Wrangler once:

```bash
wrangler login        # opens a browser, click Allow
```

Wrangler is installed globally already; if not: `npm install -g wrangler`.
(Local runs also work without `wrangler login` if you instead export
`CLOUDFLARE_API_TOKEN` and `CLOUDFLARE_ACCOUNT_ID` in your shell.)

---

## 4. Everyday usage

### 4.1 Production deploys (automatic)

Just use git — the single production workflow (`deploy-production.yml`) handles it:

- **Push to `main`** → production deploy of **every** app in the matrix
  (`abox-app`, `abox-demo`). No `paths:` filter: each push
  redeploys all apps, so production always matches `main`. Unchanged static
  bundles re-upload as a cheap no-op. The matrix legs run in parallel and one
  app's failure does not cancel the others (`fail-fast: false`).
- **Actions tab → "Deploy production" → Run workflow** → manual deploy of the
  current ref (also all apps).
- Production never produces a preview. To preview **any** branch or app before
  merging, use the label-armed system in §4.2.

### 4.2 Preview any branch on demand (label-armed)

The general way to preview a branch — an in-place refactor, a Morph-engine
change, or a spike — with **no `paths:` filter and no per-app file**. It is driven
entirely by a PR label, so it works on any branch and any app.

- **Arm it (once):** add a `preview:<app>` label to the PR. The label *value*
  picks what to build:
  - `preview:demo` → `src/ABox.Morph.Demo` (also previews every hosted spike at
    `/spikes/<slug>` — they live inside the demo now)
  - `preview:client` → `src/ABox.Client.Web`
  - `preview:<path>` → any literal project path, e.g. `preview:spike/web`
- The deploy lands at `https://<branch>.abox-previews.pages.dev` and the URL is
  **commented on the PR**. The shared `abox-previews` Pages project is **created
  automatically on first use** — no dashboard step.
- **Refresh:** every push to the branch redeploys the *same* alias while the
  label is set. No commands, no re-labeling. (Reopening a closed PR also
  redeploys; a newer push cancels an older in-flight deploy for the same branch.)
- **Parallel:** each labeled PR is its own branch alias, so many previews coexist.
  Deploy and teardown for a *single* branch are serialized (shared concurrency
  group) so they can't race and orphan a deployment.
- **Tear down:** remove the `preview:*` label, **or** close/merge the PR, **or**
  delete the branch → the deployments **and** the PR comment are deleted.
  - *Caveat:* the branch-delete path (`on: delete`) only fires once
    `preview-teardown.yml` is on the **default branch** — GitHub runs non-PR
    triggers from the default branch only. The label-removal and PR-close paths
    work from any branch immediately.
- **Off by default:** no `preview:*` label → nothing deploys.

**Two ways to arm / disarm the label:**

- **Manually (you, in the GitHub UI):** on the PR, open the **Labels** picker in
  the right sidebar and add `preview:demo` (or `preview:client`, or
  `preview:<project path>`). The preview URL appears as a PR comment within a
  couple of minutes. To tear down, remove that label (or close/merge the PR, or
  delete the branch).
- **Programmatically (an agent, e.g. Claude):** add/remove the label via the
  GitHub API — `gh pr edit <number> --add-label preview:demo` (and
  `--remove-label preview:demo` to tear down), or the GitHub **MCP** `issue_write`
  tool (update `labels`). The deploy posts the URL as a PR comment **and** prints
  it in the run log's "Build & deploy preview" step. **Do not run `wrangler` from
  a cloud agent session** — there are no Cloudflare credentials there; setting the
  label hands the deploy to CI, which holds the secrets. (To drive a deploy
  *without* a PR/label, use the manual script in §4.3 — but that also needs creds,
  so it's a local-machine path, not a cloud-agent one.)

> Why labels and not `paths:`? Previewable work isn't confined to one folder — an
> engine or client refactor happens in place on a normally-named branch. Keying on
> a label (not file paths or a branch prefix) means *any* branch can opt in, and
> opt back out, without touching a workflow.

### 4.3 Deploy manually from your machine

Fast path during local sessions — no commit required:

```bash
# production-style deploy (branch = main)
bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo main

# preview under a named branch -> https://test-thing.abox-demo.pages.dev
bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo test-thing

# branch omitted -> inferred from the branch you're currently on
bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo

# fully-manual preview, no PR/label needed -> https://my-branch.abox-previews.pages.dev
bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-previews my-branch
```

The script prints the deployed URL at the end. This is the manual equivalent of
the label-armed previews (§4.2): same project (`abox-previews`), same per-branch
alias, but you drive it yourself and it needs Cloudflare creds locally
(`wrangler login`, or the two env vars — see §3.4).

---

## 5. Add another app *in this repo*

> This is for a **permanent, production** app — its own Pages project, deployed on
> push to `main`. To just **preview a branch or a spike** before merging (no
> permanent deploy), don't add anything here — use the label-armed preview system
> (§4.2).

You never touch the engine (`deploy-pages.yml`). Add **one row** to the matrix in
`deploy-production.yml`:

1. In `.github/workflows/deploy-production.yml`, add an entry under
   `strategy.matrix.include`:

   ```yaml
   - project_path: src/My.New.App
     pages_project: my-new-app
   ```

2. One-time: `wrangler pages project create my-new-app --production-branch=main`.

That's it — no `paths:` to maintain, no new file, and the engine + deploy script
are untouched. The next push to `main` deploys it alongside the others.

---

## 6. Replicate the whole setup on a *new* repo

For another **static front-end** repo (the deploy primitive assumes a
`dotnet publish` that yields `wwwroot/`), copy the *pattern*: engine + one
production caller with an app matrix + the deploy script + this doc.

1. Copy `scripts/deploy-cloudflare-pages.sh`, the engine
   `.github/workflows/deploy-pages.yml`, and the production caller
   `.github/workflows/deploy-production.yml` into the new repo.
2. In the caller, set the matrix rows (project path + Pages project per app).
   The engine needs no edits.
3. Add `publish/` (and `.wrangler/`) to the new repo's `.gitignore`, and pin
   `*.sh` to LF in `.gitattributes` (CI runs them on Linux).
4. Do the one-time setup in §3 (token + secrets reuse across repos in the same
   Cloudflare account; create a new Pages project per app).
5. Copy this doc and update the app table in §2.

> **Not every repo is a Pages app.** Cloudflare Pages only hosts *static* output.
> The **ABox.Server** backend is a running .NET service, not static files, so it
> can **not** use this *Pages* engine. Reuse the **same shape** — a reusable
> engine + one thin caller + the secrets + a deploy script + this doc — but
> give it its own engine whose deploy step ships a service (container/host)
> instead of uploading a folder to Pages. Static front-ends (`app`, `demo`,
> `otherApp`) share the Pages engine; a backend gets its own.

---

## 7. The backend caveat (for the main client)

The Morph demo is self-contained, so its Pages URL works for anyone immediately.
The **main client** (`abox-app`) calls a backend (`ABox.Server`, `GET /projects`)
whose address is read at runtime from `wwwroot/appsettings.json`
(`HostBaseAddress`). For a remote visitor that backend must be **publicly
reachable** — `localhost` won't do. `abox-app` is deployed and loads its shell
for anyone, but until the backend has a stable public URL (e.g. a Cloudflare
**named tunnel**) it shows **empty data** — the accepted state for now. When the
server repo provides a public URL, change that one `HostBaseAddress` value (no
rebuild logic needed) and the client shows real data. That work is tracked
separately.

---

## 8. Costs & limits (reality check)

- **Cloudflare Pages**: Direct Upload deploys **don't** count toward the
  500-builds/month quota. Requests and bandwidth are **unlimited** on the free
  plan. You will not hit a Pages limit at any normal cadence.
- **GitHub Actions**: builds run here instead. Public repos = unlimited minutes;
  **private** repos (this one) include ~2,000 minutes/month on the Free plan. A
  cached build is ~2–3 min, i.e. hundreds of builds/month — far more than needed.
- **Domain**: `*.pages.dev` is free. A custom domain (optional) needs a domain
  on your Cloudflare account.

---

## 9. Troubleshooting

| Symptom | Likely cause / fix |
| --- | --- |
| CI fails at deploy with an auth error | `CLOUDFLARE_API_TOKEN` / `CLOUDFLARE_ACCOUNT_ID` secret missing or token lacks **Pages: Edit**. |
| `project not found` | Pages project not created yet — run `wrangler pages project create <name> --production-branch=main` (§3.3). |
| Deploy works but the page is blank / 404 on refresh | Confirm the upload dir is the app's `wwwroot` (the script handles this) and that `index.html` is present. |
| Main client loads but shows no data | Expected until the backend is publicly reachable — see §7. |
| Preview URL not named after my branch | On PRs the workflow uses `github.head_ref`; on direct pushes it uses the branch name. Check the "Resolve deploy branch" step output. Cloudflare also sanitizes/truncates the alias to 28 chars. |
| Local run can't find `dotnet` or `wrangler` | Install the .NET 10 SDK and `npm install -g wrangler`; both must be on `PATH`. |
| Added a `preview:*` label but nothing deployed | `preview-deploy.yml` runs on the PR's pushes (`synchronize`) and on `labeled`; confirm the PR is **open** and the label name starts with `preview:`. A push with no label is a no-op by design. |
| Label-armed preview not torn down after deleting the branch | The `on: delete` trigger activates only once `preview-teardown.yml` is on the **default branch** (§4.2 caveat). Until then, remove the label or close the PR to tear down. |
| Preview deploy fails at "Ensure Pages project exists" (CF error 7003) | A Cloudflare secret has stray whitespace, which corrupts the `/accounts/<id>/` route. The preview steps and the deploy script strip it; make sure `CLOUDFLARE_ACCOUNT_ID` has no trailing newline/space. |

---

## 10. References

- Cloudflare Pages — Direct Upload: <https://developers.cloudflare.com/pages/get-started/direct-upload/>
- Wrangler `pages deploy`: <https://developers.cloudflare.com/workers/wrangler/commands/pages/>
- `cloudflare/wrangler-action`: <https://github.com/cloudflare/wrangler-action>
- GitHub Actions — reusable workflows (`workflow_call`): <https://docs.github.com/actions/using-workflows/reusing-workflows>
- Pages limits: <https://developers.cloudflare.com/pages/platform/limits/>
- Branch build controls (production/preview): <https://developers.cloudflare.com/pages/configuration/branch-build-controls/>
