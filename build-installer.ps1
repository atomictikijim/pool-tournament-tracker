<#
.SYNOPSIS
    Publishes PoolTournamentManager as a self-contained single-file exe and builds the
    Windows installer (Setup.exe) with Inno Setup.

.DESCRIPTION
    1. dotnet publish (Release, win-x64, self-contained, single-file) to publish/win-x64
    2. Locates ISCC.exe (Inno Setup Compiler) and compiles installer/PoolTournamentManager.iss
    3. Output: installer/output/PoolTournamentManager-Setup-v<version>.exe

    With -Sign, the app exe and the finished setup are signed and each signature is verified.
    The certificate comes from PTM_SIGN_PFX (with PTM_SIGN_PFX_PASSWORD) or PTM_SIGN_THUMBPRINT;
    see "Signing the installer" in README.md. Without -Sign the setup is unsigned, and Windows
    SmartScreen will warn on every download.

    Requires Inno Setup 6 (install once with:
    winget install --id JRSoftware.InnoSetup -e)
#>

param(
    [switch] $Sign
)

$ErrorActionPreference = "Stop"

$repoRoot = $PSScriptRoot
$appProject = Join-Path $repoRoot "src\PoolTournamentManager.App\PoolTournamentManager.App.csproj"
$publishDir = Join-Path $repoRoot "publish\win-x64"
$issScript = Join-Path $repoRoot "installer\PoolTournamentManager.iss"
$signScript = Join-Path $repoRoot "installer\Sign-Build.ps1"
$appExe = Join-Path $publishDir "PoolTournamentManager.App.exe"

# Fail before the publish when -Sign is asked for and no certificate is set: a release that ships
# unsigned while its build said "signed" is the failure this check exists to stop.
if ($Sign) {
    & $signScript -Check
    if ($LASTEXITCODE -ne 0) {
        throw "Signing was asked for but no certificate is set (exit $LASTEXITCODE)."
    }
}

Write-Host "==> Publishing self-contained single-file build to $publishDir" -ForegroundColor Cyan
dotnet publish $appProject `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $publishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

if ($Sign) {
    # The installed app exe carries the signature, so the file on disk under Program Files is signed too.
    & $signScript -File $appExe
    if ($LASTEXITCODE -ne 0) {
        throw "Signing the app exe failed (exit $LASTEXITCODE)."
    }
}

Write-Host "==> Locating Inno Setup Compiler (ISCC.exe)" -ForegroundColor Cyan
$isccCandidates = @(
    (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source,
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
) | Where-Object { $_ -and (Test-Path $_) }

$iscc = $isccCandidates | Select-Object -First 1
if (-not $iscc) {
    throw "Could not find ISCC.exe (Inno Setup Compiler). Install it with:`n" +
          "  winget install --id JRSoftware.InnoSetup -e`nthen re-run this script."
}
Write-Host "    Using $iscc"

Write-Host "==> Compiling installer" -ForegroundColor Cyan
& $iscc $issScript

if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE"
}

if ($Sign) {
    $version = (Select-String -Path $issScript -Pattern '#define MyAppVersion "([^"]+)"' |
        Select-Object -First 1).Matches.Groups[1].Value
    & $signScript -File (Join-Path $repoRoot "installer\output\PoolTournamentManager-Setup-v$version.exe")
    if ($LASTEXITCODE -ne 0) {
        throw "Signing the setup failed (exit $LASTEXITCODE)."
    }
} else {
    Write-Warning "The setup is unsigned, so Windows SmartScreen will warn on every download. Re-run with -Sign and a certificate to sign it."
}

Write-Host "==> Done. Installer is in installer\output\" -ForegroundColor Green
Get-ChildItem (Join-Path $repoRoot "installer\output") -Filter "*.exe" |
    Select-Object Name, @{Name="SizeMB";Expression={[math]::Round($_.Length / 1MB, 1)}}
