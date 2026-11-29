#!/usr/bin/env bash
# SessionStart hook (cloud only): restore NuGet so cloud agents can build the client without a
# manual step. Runs IN-SESSION — the only place the repo checkout AND the GH_PACKAGES_TOKEN env
# var both exist (the dashboard setup script has neither; see docs/cloud-environment-setup.md).
# Local sessions use their own user-level NuGet credential, so we no-op there.
set -uo pipefail

[ "${CLAUDE_CODE_REMOTE:-}" = "true" ] || exit 0

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
log="${HOME:-/tmp}/cloud-restore.log"

if bash "$repo_root/scripts/cloud-restore.sh" >"$log" 2>&1; then
  echo "cloud-restore: NuGet restore complete."
else
  echo "cloud-restore: restore failed — see $log (likely the GH_PACKAGES_TOKEN env var is missing)."
fi
