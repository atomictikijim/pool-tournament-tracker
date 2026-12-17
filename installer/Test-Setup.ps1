<#
.SYNOPSIS
    Installs the built setup silently, checks it works, then uninstalls it.

.DESCRIPTION
    Runs in CI (and by hand on a test machine) after build-installer.ps1. The setup installs per
    machine under {autopf}, so the script needs administrator rights. It throws when the setup,
    the installed files, the Start Menu shortcut, the uninstall entry, the app start or the
    uninstall is not what installer/PoolTournamentManager.iss promises.

.PARAMETER SetupPath
    The setup file to test. Defaults to the file build-installer.ps1 writes for the version in
    installer/PoolTournamentManager.iss.
#>
param(
    [string]$SetupPath = ''
)

$ErrorActionPreference = 'Stop'

$issPath = Join-Path $PSScriptRoot 'PoolTournamentManager.iss'
$issText = Get-Content -LiteralPath $issPath -Raw
function Get-IssDefine([string]$name) {
    $pattern = '#define\s+' + [regex]::Escape($name) + '\s+"([^"]+)"'
    if ($issText -notmatch $pattern) {
        throw "Could not read $name from $issPath"
    }
    return $Matches[1]
}

$appName = Get-IssDefine 'MyAppName'
$appVersion = Get-IssDefine 'MyAppVersion'
$exeName = Get-IssDefine 'MyAppExeName'

if (-not $SetupPath) {
    $SetupPath = Join-Path (Split-Path -Path $PSScriptRoot -Parent) "installer/output/PoolTournamentManager-Setup-v$appVersion.exe"
}
if (-not (Test-Path -LiteralPath $SetupPath)) {
    throw "Setup file not found: $SetupPath - run build-installer.ps1 first."
}
$SetupPath = (Resolve-Path -LiteralPath $SetupPath).Path

$installDir = Join-Path ([Environment]::GetFolderPath('ProgramFiles')) $appName
$installedExe = Join-Path $installDir $exeName
$uninstaller = Join-Path $installDir 'unins000.exe'
$startMenuDir = Join-Path ([Environment]::GetFolderPath('CommonPrograms')) $appName
$shortcut = Join-Path $startMenuDir "$appName.lnk"

function Get-AppInstallEntry {
    $roots = @(
        'HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall',
        'HKLM:\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall',
        'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
    )
    foreach ($root in $roots) {
        if (-not (Test-Path $root)) { continue }
        foreach ($key in Get-ChildItem -LiteralPath $root -ErrorAction SilentlyContinue) {
            $props = Get-ItemProperty -LiteralPath $key.PSPath -ErrorAction SilentlyContinue
            # Inno Setup writes DisplayName as "<AppName> version <AppVersion>".
            if ($props -and $props.DisplayName -like "$appName*" -and $props.DisplayVersion) {
                return $props
            }
        }
    }
    return $null
}

Write-Host "Installing $SetupPath ..."
$installer = Start-Process -FilePath $SetupPath `
    -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-' -Wait -PassThru
if ($installer.ExitCode -ne 0) {
    throw "Setup failed with exit code $($installer.ExitCode)."
}

if (-not (Test-Path -LiteralPath $installedExe)) {
    throw "Installed exe not found: $installedExe"
}
if (-not (Test-Path -LiteralPath $uninstaller)) {
    throw "Uninstaller not found: $uninstaller"
}
if (-not (Test-Path -LiteralPath $shortcut)) {
    throw "Start Menu shortcut not found: $shortcut"
}

$entry = Get-AppInstallEntry
if (-not $entry) {
    throw "The install wrote no uninstall entry for '$appName'."
}
if ($entry.DisplayVersion -ne $appVersion) {
    throw "The uninstall entry says version '$($entry.DisplayVersion)' but the installer script says $appVersion."
}
Write-Host "Installed $appName $appVersion; exe, shortcut and uninstall entry ('$($entry.DisplayName)') are present."

Write-Host "Starting the installed app ..."
$app = Start-Process -FilePath $installedExe -PassThru
$deadline = (Get-Date).AddSeconds(25)
$windowSeen = $false
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 500
    $app.Refresh()
    if ($app.HasExited) {
        throw "The installed app exited with code $($app.ExitCode) before it opened a window."
    }
    if ($app.MainWindowHandle -ne [IntPtr]::Zero) {
        $windowSeen = $true
        break
    }
}
if (-not $windowSeen) {
    try { $app.Kill() } catch {}
    throw "The installed app did not open its main window within 25 seconds."
}
Write-Host "The installed app opened its main window."

[void]$app.CloseMainWindow()
if (-not $app.WaitForExit(10000)) {
    try { $app.Kill(); [void]$app.WaitForExit(5000) } catch {}
}

Write-Host "Uninstalling ..."
$uninstall = Start-Process -FilePath $uninstaller `
    -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
if ($uninstall.ExitCode -ne 0) {
    throw "Uninstaller failed with exit code $($uninstall.ExitCode)."
}

$deadline = (Get-Date).AddSeconds(20)
do {
    $leftBehind = (Test-Path -LiteralPath $installedExe) -or (Test-Path -LiteralPath $shortcut)
    if (-not $leftBehind) { break }
    Start-Sleep -Milliseconds 500
} while ((Get-Date) -lt $deadline)
if ($leftBehind) {
    throw "Uninstall left files behind: $installedExe or $shortcut still exists."
}

$deadline = (Get-Date).AddSeconds(10)
do {
    $entry = Get-AppInstallEntry
    if (-not $entry) { break }
    Start-Sleep -Milliseconds 500
} while ((Get-Date) -lt $deadline)
if ($entry) {
    throw "Uninstall left the uninstall entry for '$appName' behind."
}

Write-Host "Uninstall clean: files, shortcut and uninstall entry are gone."
