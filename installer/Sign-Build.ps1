<#
.SYNOPSIS
    Signs build output with signtool.exe, then verifies each signature.

.DESCRIPTION
    A downloaded setup.exe that carries no signature makes Windows SmartScreen warn on every
    download. This script signs the files it is given and checks each signature straight away.

    The certificate comes from the first of these that is set:
      PTM_SIGN_PFX_BASE64   the .pfx file as base64 - what the release workflow holds as a secret;
                            it is decoded to a temporary file and deleted again
      PTM_SIGN_PFX          the path of a .pfx file, with PTM_SIGN_PFX_PASSWORD
      PTM_SIGN_THUMBPRINT   a certificate already in the Windows store, such as a hardware token
                            or a cloud key store; set PTM_SIGN_STORE=LocalMachine for that store

    PTM_SIGN_TIMESTAMP_URL overrides the timestamp server.

    Without a certificate the script stops, unless -AllowUnsigned is given: then it says the build
    is unsigned and exits 0, so a release from a repository with no certificate still publishes.

.EXAMPLE
    ./build-installer.ps1 -Sign

.EXAMPLE
    ./installer/Sign-Build.ps1 -File publish/win-x64/PoolTournamentManager.App.exe

.EXAMPLE
    ./installer/Sign-Build.ps1 -Check     # is a certificate set? sign nothing
#>
param(
    [Parameter(Position = 0)]
    [string[]] $File,

    [switch] $AllowUnsigned,

    [switch] $Check
)

$ErrorActionPreference = 'Stop'

$TimestampUrl = if ($env:PTM_SIGN_TIMESTAMP_URL) {
    $env:PTM_SIGN_TIMESTAMP_URL
} else {
    'http://timestamp.digicert.com'
}

function Resolve-SigningMaterial {
    if ($env:PTM_SIGN_PFX_BASE64) {
        $path = Join-Path ([IO.Path]::GetTempPath()) ("ptm-signing-{0}.pfx" -f [guid]::NewGuid().ToString('N'))
        [IO.File]::WriteAllBytes($path, [Convert]::FromBase64String($env:PTM_SIGN_PFX_BASE64))
        return [pscustomobject]@{ PfxPath = $path; Password = $env:PTM_SIGN_PFX_PASSWORD; Thumbprint = $null }
    }

    if ($env:PTM_SIGN_PFX) {
        return [pscustomobject]@{ PfxPath = $env:PTM_SIGN_PFX; Password = $env:PTM_SIGN_PFX_PASSWORD; Thumbprint = $null }
    }

    if ($env:PTM_SIGN_THUMBPRINT) {
        return [pscustomobject]@{ PfxPath = $null; Password = $null; Thumbprint = $env:PTM_SIGN_THUMBPRINT }
    }

    return $null
}

function Get-SignToolPath {
    $fromPath = (Get-Command signtool.exe -ErrorAction SilentlyContinue).Source
    if ($fromPath) {
        return $fromPath
    }

    $kits = @(
        "${env:ProgramFiles(x86)}\Windows Kits\10\bin",
        "$env:ProgramFiles\Windows Kits\10\bin"
    ) | Where-Object { $_ -and (Test-Path $_) }

    foreach ($kit in $kits) {
        $found = Get-ChildItem $kit -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\' } |
            Sort-Object FullName -Descending |
            Select-Object -First 1

        if ($found) {
            return $found.FullName
        }
    }

    throw "Could not find signtool.exe. Install the Windows SDK, or use a machine that has it."
}

function Invoke-SignFile {
    param(
        [string] $SignTool,
        [string] $Path,
        [pscustomobject] $Material
    )

    if (-not (Test-Path $Path)) {
        throw "Nothing to sign: $Path does not exist."
    }

    if ($Material.PfxPath -and -not (Test-Path $Material.PfxPath)) {
        throw "The signing certificate is not at $($Material.PfxPath)."
    }

    $arguments = @('sign', '/fd', 'SHA256', '/tr', $TimestampUrl, '/td', 'SHA256')
    if ($Material.PfxPath) {
        $arguments += @('/f', $Material.PfxPath)
        if ($Material.Password) {
            $arguments += @('/p', $Material.Password)
        }
    } else {
        $arguments += @('/sha1', $Material.Thumbprint)
        if ($env:PTM_SIGN_STORE -eq 'LocalMachine') {
            $arguments += '/sm'
        }
    }
    $arguments += $Path

    Write-Host "==> Signing $(Split-Path -Leaf $Path)" -ForegroundColor Cyan
    & $SignTool @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "signtool could not sign $Path (exit $LASTEXITCODE)."
    }

    & $SignTool verify /pa /v $Path
    if ($LASTEXITCODE -ne 0) {
        throw "The signature on $Path did not verify (exit $LASTEXITCODE)."
    }

    Write-Host "    Signed and verified: $Path" -ForegroundColor Green
}

$material = Resolve-SigningMaterial

if ($Check) {
    if (-not $material) {
        throw "No signing certificate is set, so -Sign cannot sign anything. Set PTM_SIGN_PFX (with " +
            "PTM_SIGN_PFX_PASSWORD) or PTM_SIGN_THUMBPRINT - see README.md, 'Signing the installer'."
    }

    Write-Host "A signing certificate is set."
    return
}

if (-not $File) {
    throw "Give at least one -File to sign, or -Check to test the setup."
}

if (-not $material) {
    if (-not $AllowUnsigned) {
        throw "No signing certificate is set, so these files cannot be signed. Set PTM_SIGN_PFX (with " +
            "PTM_SIGN_PFX_PASSWORD) or PTM_SIGN_THUMBPRINT - see README.md, 'Signing the installer'. " +
            "Pass -AllowUnsigned to build unsigned on purpose."
    }

    Write-Warning "No signing certificate is set. This build is UNSIGNED, so Windows SmartScreen will warn on every download:"
    foreach ($path in $File) {
        Write-Host "    unsigned: $path"
    }
    exit 0
}

$signTool = Get-SignToolPath

try {
    foreach ($path in $File) {
        Invoke-SignFile -SignTool $signTool -Path $path -Material $material
    }
} finally {
    # The decoded copy holds the private key: never leave it behind.
    if ($env:PTM_SIGN_PFX_BASE64 -and $material.PfxPath -and (Test-Path $material.PfxPath)) {
        Remove-Item $material.PfxPath -Force
    }
}
