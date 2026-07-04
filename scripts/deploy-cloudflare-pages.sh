#!/usr/bin/env bash
#
# Deploy a Blazor WebAssembly app to Cloudflare Pages via Wrangler (Direct Upload).
#
# This is the SINGLE deploy primitive, used identically in two places:
#   - Locally : authenticate once with `wrangler login`, then run this script.
#   - In CI   : GitHub Actions sets CLOUDFLARE_API_TOKEN + CLOUDFLARE_ACCOUNT_ID
#               in the environment and runs this exact script.
#
# It builds the app with `dotnet publish` and uploads the static output
# (publish/<name>/wwwroot) to a Cloudflare Pages project using Direct Upload —
# Cloudflare never sees the repo, it just receives the finished files, which is
# why this does NOT consume the Pages "500 builds/month" quota.
#
# Production vs preview is decided by branch: a deploy whose branch matches the
# project's production branch (set at project-create time, default `main`) goes
# to production; ANY other branch becomes a shareable *preview* deployment with
# its own stable URL ( https://<branch>.<project>.pages.dev ). That is how you
# "ship a branch to test before merging".
#
# Usage:
#   bash scripts/deploy-cloudflare-pages.sh <project-path> <pages-project-name> [branch]
#
# Examples:
#   bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo
#   bash scripts/deploy-cloudflare-pages.sh src/ABox.Morph.Demo abox-demo my-feature
#
# Requirements on PATH: dotnet (10.0+), wrangler, git.
# One-time prerequisites: see docs/deploy-cloudflare-pages.md
#
set -euo pipefail

PROJECT_PATH="${1:?Usage: deploy-cloudflare-pages.sh <project-path> <pages-project-name> [branch]}"
PAGES_PROJECT="${2:?Usage: deploy-cloudflare-pages.sh <project-path> <pages-project-name> [branch]}"
# Default the branch to whatever git is on. In CI we pass it explicitly.
BRANCH="${3:-$(git rev-parse --abbrev-ref HEAD)}"

# Git metadata so the Cloudflare dashboard can still attribute a Direct-Upload
# deploy to a commit (Cloudflare can't read the repo itself in this model).
# Prefer the CI-provided SHA; fall back to local git; tolerate neither existing.
COMMIT_HASH="${GITHUB_SHA:-$(git rev-parse HEAD 2>/dev/null || echo '')}"

OUT_DIR="publish/${PAGES_PROJECT}"

# Two kinds of app share this one primitive: a Blazor WASM project (has a .csproj -> dotnet
# publish) and a plain static site (no .csproj, just a wwwroot/ -> copied as-is; e.g.
# src/ABox.Client.Welcome). Either way the upload root ends up at ${OUT_DIR}/wwwroot.
rm -rf "${OUT_DIR}"
if compgen -G "${PROJECT_PATH}/*.csproj" > /dev/null; then
  echo "==> Publishing ${PROJECT_PATH} (Release) -> ${OUT_DIR}"
  dotnet publish "${PROJECT_PATH}" -c Release -o "${OUT_DIR}"
else
  echo "==> Static site (no .csproj): copying ${PROJECT_PATH}/wwwroot -> ${OUT_DIR}/wwwroot"
  [ -d "${PROJECT_PATH}/wwwroot" ] || { echo "ERROR: ${PROJECT_PATH} has neither a .csproj nor a wwwroot/." >&2; exit 1; }
  mkdir -p "${OUT_DIR}"
  cp -r "${PROJECT_PATH}/wwwroot" "${OUT_DIR}/wwwroot"
fi

# Cloudflare Pages Functions: if the project ships a functions/ dir, place it NEXT TO the asset
# dir (as a sibling of wwwroot, NOT inside it). Wrangler compiles Functions from the ./functions
# folder of the directory it RUNS FROM — which is why the deploy below cds into ${OUT_DIR}. A
# functions/ dir inside the asset folder is silently uploaded as plain static files (the bug that
# shipped the /api proxy as downloadable source instead of running it). Only the web head uses
# this today, for the same-origin /api/* proxy — see docs/auth-phase1-gating.md.
if [ -d "${PROJECT_PATH}/functions" ]; then
  echo "==> Including Pages Functions from ${PROJECT_PATH}/functions"
  cp -r "${PROJECT_PATH}/functions" "${OUT_DIR}/functions"
fi

# Defensive: a secret pasted with a trailing newline/space would corrupt the
# /accounts/<id>/ API route (Cloudflare error 7003 "object identifier is
# invalid"). Strip stray whitespace from the credentials Wrangler reads from
# the environment. (Harmless locally where these are usually unset.)
if [ -n "${CLOUDFLARE_ACCOUNT_ID:-}" ]; then
  export CLOUDFLARE_ACCOUNT_ID="$(printf '%s' "$CLOUDFLARE_ACCOUNT_ID" | tr -d '[:space:]')"
fi
if [ -n "${CLOUDFLARE_API_TOKEN:-}" ]; then
  export CLOUDFLARE_API_TOKEN="$(printf '%s' "$CLOUDFLARE_API_TOKEN" | tr -d '[:space:]')"
fi

# First-use convenience: create the Pages project if it doesn't exist yet (same behavior the
# preview workflow has for abox-previews), so adding an app to the production matrix needs no
# separate dashboard/CLI step.
if ! wrangler pages project list 2>/dev/null | grep -qw "${PAGES_PROJECT}"; then
  echo "==> Creating Pages project '${PAGES_PROJECT}' (production-branch=main)…"
  wrangler pages project create "${PAGES_PROJECT}" --production-branch=main
fi

echo "==> Deploying '${PAGES_PROJECT}' (branch: ${BRANCH}) from ${OUT_DIR}/wwwroot"
deploy_args=(
  wwwroot
  --project-name="${PAGES_PROJECT}"
  --branch="${BRANCH}"
  --commit-dirty=true
)
if [ -n "${COMMIT_HASH}" ]; then
  deploy_args+=(--commit-hash="${COMMIT_HASH}")
fi
# Run from ${OUT_DIR} so wrangler finds ./functions (see the Functions note above).
(cd "${OUT_DIR}" && wrangler pages deploy "${deploy_args[@]}")
