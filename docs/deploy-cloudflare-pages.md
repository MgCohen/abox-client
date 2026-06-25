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
| `.github/workflows/deploy-pages.yml` | CI wiring. Runs the script on push to `main`, on PRs, and on manual dispatch. One job per app. |
| `docs/deploy-cloudflare-pages.md` | This document. |

Apps wired up today:

| App | Project path | Pages project | Needs backend? |
| --- | --- | --- | --- |
| Morph demo / sandbox | `src/ABox.Morph.Demo` | `abox-demo` | No — fully self-contained |
| Main client | `src/ABox.Client.Web` | `abox-app` *(not wired yet)* | Yes — needs the API reachable (see §7) |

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

### Deploy automatically

Just use git. The workflow handles the rest:

- **Push to `main`** → production deploy.
- **Open / update a PR** → preview deploy; the preview URL appears in the
  Actions run log (and the Cloudflare dashboard under the project's
  deployments).
- **Actions tab → "Deploy to Cloudflare Pages" → Run workflow** → manual deploy
  of the current ref.

### Deploy manually from your machine

Fast path during local sessions — no commit required:

```bash
# production-style deploy (branch = main)
bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo main

# preview under a named branch -> https://test-thing.abox-demo.pages.dev
bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo test-thing

# branch omitted -> inferred from the branch you're currently on
bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo
```

The script prints the deployed URL at the end.

---

## 5. Add another app *in this repo*

Everything is parametrized, so this is a copy-paste:

1. In `.github/workflows/deploy-pages.yml`, duplicate the `deploy-demo` job,
   rename it (e.g. `deploy-client`), and change the final line's two arguments:

   ```yaml
   run: bash scripts/deploy-cloudflare-pages.sh src/ABox.Client.Web abox-app "${{ steps.branch.outputs.name }}"
   ```

2. Add that app's source folder(s) to the `paths:` filters so a change to it
   triggers the workflow.
3. One-time: `wrangler pages project create abox-app --production-branch=main`.

That's it — the script itself needs no changes.

---

## 6. Replicate the whole setup on a *new* repo

For another **static front-end** repo (the deploy primitive assumes a
`dotnet publish` that yields `wwwroot/`):

1. Copy `scripts/deploy-cloudflare-pages.sh` and
   `.github/workflows/deploy-pages.yml` into the new repo.
2. In the workflow, update the `paths:` filters and the deploy line's two
   arguments (project path + Pages project name).
3. Add `publish/` to the new repo's `.gitignore`.
4. Do the one-time setup in §3 (token + secrets reuse across repos in the same
   Cloudflare account; create a new Pages project per app).
5. Copy this doc and update the app table in §2.

> **Not every repo is a Pages app.** Cloudflare Pages only hosts *static* output.
> The **ABox.Server** backend is a running .NET service, not static files, so it
> can **not** use this template — it needs real hosting or a tunnel (see §7).
> Reuse this template for client/UI/demo repos; give services their own deploy.

---

## 7. The backend caveat (for the main client)

The Morph demo is self-contained, so its Pages URL works for anyone immediately.
The **main client** (`abox-app`) calls a backend (`ABox.Server`, `GET /projects`)
whose address is read at runtime from `wwwroot/appsettings.json`
(`HostBaseAddress`). For a remote visitor that backend must be **publicly
reachable** — `localhost` won't do. Until the backend has a stable public URL
(e.g. a Cloudflare **named tunnel**), the main client will load but show no data.
That work is tracked separately; deploying `abox-app` is only useful once it
points at a reachable API.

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
| Preview URL not named after my branch | On PRs the workflow uses `github.head_ref`; on direct pushes it uses the branch name. Check the "Resolve deploy branch" step output. |
| Local run can't find `dotnet` or `wrangler` | Install the .NET 10 SDK and `npm install -g wrangler`; both must be on `PATH`. |

---

## 10. References

- Cloudflare Pages — Direct Upload: <https://developers.cloudflare.com/pages/get-started/direct-upload/>
- Wrangler `pages deploy`: <https://developers.cloudflare.com/workers/wrangler/commands/pages/>
- `cloudflare/wrangler-action`: <https://github.com/cloudflare/wrangler-action>
- Pages limits: <https://developers.cloudflare.com/pages/platform/limits/>
- Branch build controls (production/preview): <https://developers.cloudflare.com/pages/configuration/branch-build-controls/>
