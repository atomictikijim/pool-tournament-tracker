# The app's version lives in three hand-maintained places - PoolTournamentManager.App.csproj, the
# Inno Setup script's MyAppVersion, and the winget manifest folder under winget/manifests - and they
# must agree with each other, and with the release tag when there is one. v0.64 was tagged with both
# still at 0.63 and published no setup at all, so this runs on every CI build as well as in the
# Release workflow before it packages anything.
#
#   ./check-version-stamps.ps1              # the app, the installer and the winget manifest agree
#   ./check-version-stamps.ps1 -Tag v0.64   # ... and all three match the release tag
#   ./check-version-stamps.ps1 -SkipWinget  # the release build only; see below
#
# -SkipWinget is for the Release workflow: the winget manifest pins the setup by its SHA-256, and
# that file does not exist until the same workflow has built it.
#
# The winget block checks the version, the InstallerUrl, the ReleaseNotesUrl (which the locale
# manifest must have) and the InstallerSha256 of 64 hexadecimal characters. It does not compare the
# hash with the file, because the setup is not in this repository.

param(
    [string]$Tag = '',
    [switch]$SkipWinget
)

$ErrorActionPreference = 'Stop'

$issPath = Join-Path $PSScriptRoot 'installer/PoolTournamentManager.iss'
$csprojPath = Join-Path $PSScriptRoot 'src/PoolTournamentManager.App/PoolTournamentManager.App.csproj'
$wingetRoot = Join-Path $PSScriptRoot 'winget/manifests/a/Atomictikijim/PoolTournamentManager'

$iss = Get-Content $issPath -Raw
if ($iss -notmatch '#define MyAppVersion "([^"]+)"') {
    throw "Could not read MyAppVersion from $issPath"
}
$installerVersion = $Matches[1]

$csproj = Get-Content $csprojPath -Raw
if ($csproj -notmatch '<Version>([^<]+)</Version>') {
    throw "Could not read <Version> from $csprojPath"
}
$appVersion = $Matches[1]

if ($installerVersion -ne $appVersion) {
    throw "Version stamps disagree: .iss says $installerVersion, .csproj says $appVersion - update both before committing."
}

if (-not $SkipWinget) {
    if (-not (Test-Path -LiteralPath $wingetRoot)) {
        throw "winget manifest folder not found: $wingetRoot"
    }

    $versionFolders = @(Get-ChildItem -LiteralPath $wingetRoot -Directory |
        Where-Object { $_.Name -match '^\d+\.\d+(\.\d+)?$' })
    if ($versionFolders.Count -eq 0) {
        throw "No version folder in $wingetRoot - copy the last release's manifests into one."
    }

    $wingetVersion = ($versionFolders | Sort-Object { [version]$_.Name } | Select-Object -Last 1).Name
    if ($wingetVersion -ne $appVersion) {
        throw "winget manifest is at $wingetVersion but the app is at $appVersion - copy winget/manifests/a/Atomictikijim/PoolTournamentManager/$wingetVersion to a $appVersion folder, put the new setup's URL and SHA-256 in it, and see winget/README.md."
    }

    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $wingetRoot $appVersion) -Filter '*.yaml') {
        $text = Get-Content -LiteralPath $file.FullName -Raw
        if ($text -notmatch 'PackageVersion:\s*(\S+)') {
            throw "$($file.Name) has no PackageVersion."
        }
        if ($Matches[1] -ne $appVersion) {
            throw "$($file.Name) says PackageVersion $($Matches[1]) but sits in the $appVersion folder."
        }
        if ($text -match 'InstallerUrl:\s*(\S+)' -and $Matches[1] -notmatch "/download/v$([regex]::Escape($appVersion))/") {
            throw "$($file.Name) points InstallerUrl at $($Matches[1]) - it must name the v$appVersion file."
        }
        # The locale manifest must name this release's notes, or the user lands on old notes.
        $notesTag = "/tag/v$appVersion"
        $notesMatch = [regex]::Match($text, 'ReleaseNotesUrl:[ \t]*(\S+)')
        if ($notesMatch.Success) {
            $notesUrl = $notesMatch.Groups[1].Value.Trim('"', "'")
            if ($notesUrl -notmatch ([regex]::Escape($notesTag) + '$')) {
                throw "$($file.Name) points ReleaseNotesUrl at $notesUrl - it must end with $notesTag."
            }
        } elseif ($text -match '(?m)^ManifestType:[ \t]*defaultLocale[ \t]*$') {
            throw "$($file.Name) has no ReleaseNotesUrl - add the link to the v$appVersion release notes."
        }
        # The hash proves the download, so the installer manifest must name one, and a short hash
        # still reads as text - check that every hash is 64 hexadecimal characters.
        $hashes = [regex]::Matches($text, 'InstallerSha256:[ \t]*(\S*)')
        if ($hashes.Count -eq 0 -and $text -match '(?m)^ManifestType:[ \t]*installer[ \t]*$') {
            throw "$($file.Name) has no InstallerSha256 - add the 64-character SHA-256 of the setup file."
        }
        foreach ($entry in $hashes) {
            $sha = $entry.Groups[1].Value.Trim('"', "'")
            if ($sha -notmatch '^[0-9A-Fa-f]{64}$') {
                throw "$($file.Name) has InstallerSha256 '$sha' ($($sha.Length) characters) - it must be 64 hexadecimal characters."
            }
        }
    }

    Write-Host "winget manifest matches the app: $appVersion."
}

if ($Tag) {
    $tagVersion = $Tag.TrimStart('v')
    if ($installerVersion -ne $tagVersion) {
        throw "Installer version $installerVersion does not match tag $tagVersion - bump the .iss before tagging."
    }
    if ($appVersion -ne $tagVersion) {
        throw "csproj version $appVersion does not match tag $tagVersion - bump the .csproj before tagging."
    }
    Write-Host "Version stamps match tag ${tagVersion}: .iss $installerVersion, .csproj $appVersion."
} else {
    Write-Host "Version stamps agree: .iss $installerVersion, .csproj $appVersion."
}
