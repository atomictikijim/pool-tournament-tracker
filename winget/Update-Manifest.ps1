# Adds or refreshes the winget manifest folder for one release version.
#
#   ./winget/Update-Manifest.ps1 -Version 0.97 -Sha256 <64 hex characters>
#
# The Release workflow runs this after the setup file is attached to the release: the manifest
# pins the setup by its SHA-256, so the hash only exists once the file is built. The script copies
# the newest version folder under winget/manifests/a/Atomictikijim/PoolTournamentManager to a
# folder named for the new version, then writes the new PackageVersion in every file, the new
# InstallerUrl, InstallerSha256 and ReleaseDate in the installer file, and the new ReleaseNotesUrl
# in the locale file. It does not commit: the workflow commits and pushes the folder so
# check-version-stamps.ps1 stays green on master after the tag.

param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Sha256,
    [string]$ReleaseDate = (Get-Date -Format 'yyyy-MM-dd'),
    [string]$AssetName = ''
)

$ErrorActionPreference = 'Stop'

if ($Version -notmatch '^\d+\.\d+(\.\d+)?$') {
    throw "Version '$Version' must look like 0.97 or 0.97.1."
}
$Sha256 = $Sha256.Trim()
if ($Sha256 -notmatch '^[0-9A-Fa-f]{64}$') {
    throw "Sha256 '$Sha256' must be 64 hexadecimal characters."
}
if ($ReleaseDate -notmatch '^\d{4}-\d{2}-\d{2}$') {
    throw "ReleaseDate '$ReleaseDate' must look like 2026-12-17."
}
if (-not $AssetName) {
    $AssetName = "PoolTournamentManager-Setup-v$Version.exe"
}

$packageRoot = Join-Path $PSScriptRoot 'manifests/a/Atomictikijim/PoolTournamentManager'
if (-not (Test-Path -LiteralPath $packageRoot)) {
    throw "winget manifest folder not found: $packageRoot"
}

$versionFolders = @(Get-ChildItem -LiteralPath $packageRoot -Directory |
    Where-Object { $_.Name -match '^\d+\.\d+(\.\d+)?$' })
if ($versionFolders.Count -eq 0) {
    throw "No version folder in $packageRoot - nothing to copy the layout from."
}

$target = Join-Path $packageRoot $Version
if (Test-Path -LiteralPath $target) {
    Write-Host "Version folder exists; updating it in place: $target"
} else {
    $newest = ($versionFolders | Sort-Object { [version]$_.Name } | Select-Object -Last 1).Name
    if ([version]$Version -lt [version]$newest) {
        throw "Version $Version is older than the newest folder $newest."
    }
    New-Item -ItemType Directory -Path $target | Out-Null
    Copy-Item -Path (Join-Path (Join-Path $packageRoot $newest) '*') -Destination $target
    Write-Host "Copied the $newest folder to $Version."
}

$urlBase = 'https://github.com/atomictikijim/pool-tournament-tracker/releases'
$installerUrl = "$urlBase/download/v$Version/$AssetName"
$notesUrl = "$urlBase/tag/v$Version"
$utf8 = New-Object System.Text.UTF8Encoding($false)

$files = @(Get-ChildItem -LiteralPath $target -Filter '*.yaml')
if ($files.Count -eq 0) {
    throw "No manifest files in $target."
}

foreach ($file in $files) {
    $text = [System.IO.File]::ReadAllText($file.FullName)
    $nl = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }

    if ($text -notmatch '(?m)^PackageVersion:[ \t]*\S+') {
        throw "$($file.Name) has no PackageVersion line."
    }
    $text = [regex]::Replace($text, '(?m)^PackageVersion:[ \t]*\S+', "PackageVersion: $Version")

    # These two sit under the Installers list, indented; keep the leading spaces.
    if ($text -match '(?m)^[ \t]*InstallerUrl:[ \t]*\S+') {
        $text = [regex]::Replace($text, '(?m)^([ \t]*)InstallerUrl:[ \t]*\S+', "`${1}InstallerUrl: $installerUrl")
    }
    if ($text -match '(?m)^[ \t]*InstallerSha256:[ \t]*\S*') {
        $text = [regex]::Replace($text, '(?m)^([ \t]*)InstallerSha256:[ \t]*\S*', "`${1}InstallerSha256: $Sha256")
    }
    if ($text -match '(?m)^ReleaseDate:[ \t]*\S+') {
        $text = [regex]::Replace($text, '(?m)^ReleaseDate:[ \t]*\S+', "ReleaseDate: $ReleaseDate")
    } elseif ($text -match '(?m)^ManifestType:[ \t]*installer[ \t]*$') {
        $text = [regex]::Replace($text, '(?m)^(Installers:)', "ReleaseDate: $ReleaseDate$nl`$1")
    }
    if ($text -match '(?m)^ReleaseNotesUrl:[ \t]*\S+') {
        $text = [regex]::Replace($text, '(?m)^ReleaseNotesUrl:[ \t]*\S+', "ReleaseNotesUrl: $notesUrl")
    }

    [System.IO.File]::WriteAllText($file.FullName, $text, $utf8)
    Write-Host "Updated $($file.Name)"
}

Write-Host "winget manifest ready: $target"
