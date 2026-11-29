<#
.SYNOPSIS
  Saves the GitHub Packages credential for the github-abox feed in the user-level NuGet config.

.DESCRIPTION
  The repo nuget.config declares the github-abox source but holds no credential, so each machine
  gives its own token (read:packages). This script writes only the credential: the user config gets
  no github-abox source entry. A second source entry in the user config makes repos with central
  package management fail with NU1507.

  On Windows, NuGet stores the password encrypted. On other systems it stores it in clear text,
  because NuGet has no password encryption there.

.PARAMETER Token
  A token with read:packages (or write:packages). Default: the token of the current gh login.

.PARAMETER Username
  The GitHub user name of the token. GitHub Packages accepts any name with a PAT.

.EXAMPLE
  pwsh tools/register-nuget-credential.ps1
#>
[CmdletBinding()]
param(
    [string] $Token = (gh auth token),
    [string] $Username = 'ABox-Agent'
)
$ErrorActionPreference = 'Stop'
if (-not $Token) { throw 'No token. Sign in with gh auth login, or pass -Token.' }

$feed = 'https://nuget.pkg.github.com/MgCohen/index.json'
$config = if ($IsWindows) { Join-Path $env:APPDATA 'NuGet\NuGet.Config' } else { Join-Path $HOME '.nuget/NuGet/NuGet.Config' }

# Run outside the repo: in the repo folder, dotnet nuget writes to the repo nuget.config.
Push-Location ([IO.Path]::GetTempPath())
try {
    $clearText = if ($IsWindows) { @() } else { @('--store-password-in-clear-text') }
    dotnet nuget add source $feed --name github-abox --username $Username --password $Token @clearText --configfile $config | Out-Null
    if ($LASTEXITCODE -ne 0) {
        dotnet nuget update source github-abox --source $feed --username $Username --password $Token @clearText --configfile $config | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "dotnet nuget could not save the credential in $config." }
    }
} finally {
    Pop-Location
}

# Keep the credential, remove the source entry.
[xml] $xml = Get-Content -Raw -LiteralPath $config
$source = $xml.configuration.packageSources.add | Where-Object key -eq 'github-abox'
if ($source) {
    [void] $source.ParentNode.RemoveChild($source)
    $xml.Save($config)
}
Write-Host "Saved the github-abox credential in $config (no source entry)."
