#requires -Version 7.0
<#
.SYNOPSIS
  Prepares a fresh checkout/worktree for the browser-based Playwright probes.

.DESCRIPTION
  node_modules is gitignored and a new git worktree starts empty, so the
  Playwright tooling under tests/ABox.Morph.Browser needs a one-time install
  before `npm test`, verify-client.mjs, verify-maui.mjs, or capture-splash.mjs
  will run. This script does that in one command:
    1. INSTALL  the Node deps from package-lock.json (npm ci — reproducible).
    2. BROWSER  the Chromium binary Playwright drives (cached globally per-user,
                so it only downloads the very first time on this machine).

  Idempotent: safe to re-run. npm ci re-syncs node_modules to the lockfile;
  the Chromium step is a no-op once the global cache is warm.

.PARAMETER SkipBrowsers
  Install the Node deps only; skip `playwright install chromium`. Useful when
  the global browser cache is already warm and you just need node_modules.

.EXAMPLE
  pwsh tools/setup-worktree.ps1
#>
[CmdletBinding()]
param(
    [switch] $SkipBrowsers
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Write-Step([string] $msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Fail([string] $msg) { Write-Host "ERROR: $msg" -ForegroundColor Red; exit 1 }

# Resolve paths relative to this script so it works from any CWD.
$ClientRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$BrowserDir = Join-Path $ClientRoot 'tests\ABox.Morph.Browser'

if (-not (Test-Path $BrowserDir)) { Fail "Browser tests folder not found at '$BrowserDir'." }
if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    Fail 'npm not found on PATH. Install Node.js (https://nodejs.org) and re-run.'
}

# 1. INSTALL — reproducible from the committed lockfile.
Write-Step "Installing Node deps in $BrowserDir"
Push-Location $BrowserDir
try {
    npm ci
    if ($LASTEXITCODE -ne 0) { Fail 'npm ci failed.' }

    # 2. BROWSER — Playwright's Chromium (skipped with -SkipBrowsers).
    if ($SkipBrowsers) {
        Write-Step 'Skipping Chromium install (-SkipBrowsers)'
    } else {
        Write-Step 'Installing Playwright Chromium (cached globally; first run only)'
        npx playwright install chromium
        if ($LASTEXITCODE -ne 0) { Fail 'playwright install chromium failed.' }
    }
} finally {
    Pop-Location
}

Write-Step 'Done — browser probes ready. Run them from tests/ABox.Morph.Browser (e.g. npm test).'
