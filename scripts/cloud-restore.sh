#!/usr/bin/env bash
# Restore the solution's projects so Claude Code on the web (cloud) agents can build and test the
# client without a manual restore. Invoked from the cloud environment's Setup script field:
#
#     bash scripts/cloud-restore.sh || true
#
# Scales without edits: the project list comes from the solution itself (dotnet sln list), so new
# or renamed projects are picked up automatically — no hardcoded paths here. The only project
# skipped is the MAUI native head: it needs the maui/android workloads, which aren't installed in
# cloud. It's detected by <UseMaui> (a capability), never by a path, so it survives renames too.
#
# Auth: the shared UI binds the server's wire DTOs via the private ABox.Api package on GitHub
# Packages. nuget.config authenticates that feed with %GH_TOKEN%, but in a cloud session GH_TOKEN
# is a proxy sentinel NuGet can't use. We feed dotnet the real read:packages secret
# (GH_PACKAGES_TOKEN) via GH_TOKEN, exported only inside this script's process — the session's own
# GH_TOKEN (used for git / the GitHub MCP) is a separate process and is never touched. The cloud
# setup script runs before the session, so this export never reaches the session env either. See
# docs/shared-contracts.md and docs/cloud-environment-setup.md.
set -uo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

if [ -n "${GH_PACKAGES_TOKEN:-}" ]; then
  export GH_TOKEN="$GH_PACKAGES_TOKEN"
else
  echo "cloud-restore: GH_PACKAGES_TOKEN is not set — the ABox.Api-dependent projects will fail to" >&2
  echo "  restore. Add a fine-grained read:packages token as the GH_PACKAGES_TOKEN environment" >&2
  echo "  variable in the cloud environment settings. See docs/cloud-environment-setup.md." >&2
fi

# Enumerate the solution's projects. Capture first (not a process substitution) so a failure here
# is loud: a `< <(...)` producer's exit code bypasses `pipefail` and would otherwise be swallowed,
# leaving the loop empty and the script exiting 0 on a broken solution — the false "all good" this
# script exists to prevent.
if ! projects="$(dotnet sln ABox.Client.slnx list)"; then
  echo "cloud-restore: 'dotnet sln ABox.Client.slnx list' failed — cannot enumerate projects." >&2
  exit 1
fi

status=0
while IFS= read -r project; do
  case "$project" in
    *.csproj) ;;        # a project path
    *) continue ;;      # skip the "Project(s)" header / separator / blank lines
  esac

  # Skip the MAUI native head (needs workloads absent in cloud). Tolerant of whitespace/casing;
  # if it ever fails to match, the worst case is a restore attempt that fails safely (status=1).
  if grep -qiE '<UseMaui>[[:space:]]*true[[:space:]]*</UseMaui>' "$project"; then
    echo "cloud-restore: skipping MAUI head (needs workloads absent in cloud): $project"
    continue
  fi

  echo "cloud-restore: restoring $project"
  dotnet restore "$project" || status=1
done <<< "$projects"

if [ "$status" -ne 0 ]; then
  echo "cloud-restore: one or more restores failed (see output above)." >&2
fi
exit "$status"
