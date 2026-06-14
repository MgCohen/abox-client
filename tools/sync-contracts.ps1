#requires -Version 7.0
<#
.SYNOPSIS
  Vendors the ABox.Server's shared contract assemblies into this client repo.

.DESCRIPTION
  One command does the whole flow:
    1. DISCOVER  every *.Contracts.csproj under the server's src/ (by convention,
                 so new feature contracts are picked up with no edits here).
    2. BUILD     each one in Release.
    3. SYNC      the resulting *.dll/.pdb/.xml into lib/contracts/ — true sync:
                 stale assemblies (feature removed on the server) are deleted.
    4. STAMP     lib/contracts/manifest.json with assembly versions + the server
                 commit they were built from, for drift auditing.
    5. VERIFY    a client build, proving the new contracts actually compile in.

  The client csproj references lib/contracts/*.dll via a glob, so nothing here
  ever needs a per-feature edit — drop a new DLL in and it's referenced.

.PARAMETER ServerPath
  Root of the ABox.Server checkout. Defaults to the sibling C:\Unity\A.Box-server.

.PARAMETER Configuration
  Build configuration for the server contracts. Default: Release.

.PARAMETER SkipBuild
  Skip the server build and sync whatever already sits in the server's artifacts.

.PARAMETER NoVerify
  Skip the final client verification build.

.EXAMPLE
  pwsh tools/sync-contracts.ps1
#>
[CmdletBinding()]
param(
    [string] $ServerPath    = 'C:\Unity\A.Box-server',
    [string] $Configuration = 'Release',
    [switch] $SkipBuild,
    [switch] $NoVerify
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Write-Step([string] $msg) { Write-Host "==> $msg" -ForegroundColor Cyan }
function Fail([string] $msg) { Write-Host "ERROR: $msg" -ForegroundColor Red; exit 1 }

# Resolve paths relative to this script so it works from any CWD.
$ClientRoot  = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$VendorDir   = Join-Path $ClientRoot 'lib\contracts'
$Solution    = Join-Path $ClientRoot 'ABox.Client.slnx'

if (-not (Test-Path $ServerPath)) {
    Fail "Server checkout not found at '$ServerPath'. Pass -ServerPath <path>."
}
$ServerSrc = Join-Path $ServerPath 'src'
if (-not (Test-Path $ServerSrc)) { Fail "No 'src' under server path '$ServerPath'." }

# 1. DISCOVER — every contracts project, by convention.
Write-Step 'Discovering server contract projects'
$projects = Get-ChildItem -Path $ServerSrc -Recurse -Filter '*.Contracts.csproj' |
    Sort-Object FullName
if (-not $projects) { Fail "No *.Contracts.csproj found under '$ServerSrc'." }
$projects | ForEach-Object { Write-Host "    - $($_.BaseName)" }

# 2. BUILD each contracts project in the chosen configuration.
if ($SkipBuild) {
    Write-Step 'Skipping build (-SkipBuild)'
} else {
    Write-Step "Building $($projects.Count) project(s) in $Configuration"
    foreach ($proj in $projects) {
        dotnet build $proj.FullName -c $Configuration --nologo -v quiet
        if ($LASTEXITCODE -ne 0) { Fail "Build failed: $($proj.Name)" }
    }
}

# 3. SYNC — clear vendored assemblies, then copy fresh ones.
Write-Step "Syncing into $VendorDir"
New-Item -ItemType Directory -Force -Path $VendorDir | Out-Null
# True sync: drop every previously-vendored binary; survivors get re-copied below.
Get-ChildItem -Path $VendorDir -File -Include '*.dll', '*.pdb', '*.xml' -ErrorAction SilentlyContinue |
    Remove-Item -Force

$artifactsBin = Join-Path $ServerPath 'artifacts\bin'
$configDir    = $Configuration.ToLowerInvariant()   # artifacts layout lowercases the config
$copied = [System.Collections.Generic.List[object]]::new()

foreach ($proj in $projects) {
    $name    = $proj.BaseName                       # e.g. ABox.Projects.Contracts
    $outDir  = Join-Path $artifactsBin "$name\$configDir"
    $dll     = Join-Path $outDir "$name.dll"
    if (-not (Test-Path $dll)) {
        Fail "Expected output missing: $dll (build the server first, or drop -SkipBuild)."
    }
    foreach ($ext in '.dll', '.pdb', '.xml') {
        $src = Join-Path $outDir "$name$ext"
        if (Test-Path $src) { Copy-Item $src -Destination $VendorDir -Force }
    }
    $ver = [System.Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString()
    $copied.Add([pscustomobject]@{ assembly = $name; version = $ver })
    Write-Host "    + $name  ($ver)"
}

# 4. STAMP — a manifest for drift auditing.
$serverCommit = (& git -C $ServerPath rev-parse --short HEAD 2>$null)
if ($LASTEXITCODE -ne 0 -or -not $serverCommit) { $serverCommit = 'unknown' }
$manifest = [ordered]@{
    generatedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    serverPath     = $ServerPath
    serverCommit   = $serverCommit
    configuration  = $Configuration
    assemblies     = $copied
}
$manifestPath = Join-Path $VendorDir 'manifest.json'
$manifest | ConvertTo-Json -Depth 5 | Set-Content -Path $manifestPath -Encoding utf8
Write-Host "    manifest -> server@$serverCommit"

# 5. VERIFY — prove the synced contracts compile against the client.
if ($NoVerify) {
    Write-Step 'Skipping client verification build (-NoVerify)'
} else {
    Write-Step 'Verifying client build'
    dotnet build $Solution --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { Fail 'Client build failed against the synced contracts.' }
    Write-Host '    client build OK' -ForegroundColor Green
}

Write-Step "Done — $($copied.Count) assembly(ies) vendored. Commit lib/contracts/ to share."
