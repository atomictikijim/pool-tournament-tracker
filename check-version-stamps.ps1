# The app's version lives in two hand-maintained places - PoolTournamentManager.App.csproj and the
# Inno Setup script's MyAppVersion - and they must agree with each other, and with the release tag
# when there is one. v0.64 was tagged with both still at 0.63 and published no setup at all, so this
# runs on every CI build as well as in the Release workflow before it packages anything.
#
#   ./check-version-stamps.ps1             # the two files agree
#   ./check-version-stamps.ps1 -Tag v0.64  # ... and both match the release tag

param([string]$Tag = '')

$ErrorActionPreference = 'Stop'

$issPath = Join-Path $PSScriptRoot 'installer/PoolTournamentManager.iss'
$csprojPath = Join-Path $PSScriptRoot 'src/PoolTournamentManager.App/PoolTournamentManager.App.csproj'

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
