# winget package

The manifests under `manifests/` describe the released setup file to
[winget](https://learn.microsoft.com/windows/package-manager/), the Windows
package manager. Users then install with:

```powershell
winget install Atomictikijim.PoolTournamentManager
```

The folder layout copies the one in
[microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs):
`manifests/<first letter>/<publisher>/<package>/<version>/`.

## Automatic update on each release

The Release workflow updates this folder by itself. After it attaches the setup,
`SHA256SUMS.txt` and the build attestation to the release, it runs
`winget/Update-Manifest.ps1` with the tag's version and the setup's SHA-256. The
script copies the newest version folder to a folder for the release, writes the
new `PackageVersion` in all three files, the new `InstallerUrl`,
`InstallerSha256` and `ReleaseDate` in the installer file, and the new
`ReleaseNotesUrl` in the locale file. The workflow then commits the folder and
pushes it to `master`, so the version check on CI stays green after the tag. A
push made with the workflow token does not start other workflows, so the release
workflow then starts CI and CodeQL on `master` with `workflow_dispatch`.

To also open the update pull request on `microsoft/winget-pkgs`, add the
repository secret `WINGET_CREATE_TOKEN`: a classic GitHub personal access token
with the `public_repo` scope. The workflow then runs `wingetcreate update` with
the release's setup URL and `--submit`. Without the secret, the workflow prints
that it skipped the pull request. `wingetcreate update` needs the package to
exist in `microsoft/winget-pkgs` already, so keep the secret unset until the
first pull request is merged.

## Refresh the hash by hand (fallback)

Use this only if a release run stopped before the automatic update step.

1. Download the setup file from the release page, for example
   `PoolTournamentManager-Setup-v0.97.exe`.
2. Get its hash:

   ```powershell
   Get-FileHash .\PoolTournamentManager-Setup-v0.97.exe -Algorithm SHA256
   ```

   The `SHA256SUMS.txt` file on the release page lists the same hash, so you
   can also copy the hash from there.

3. Run the update script with the version and the hash. It copies the newest
   folder to a folder for the new version and fills in the version, the setup
   URL, the hash, the date and the release notes link:

   ```powershell
   ./winget/Update-Manifest.ps1 -Version 0.97 -Sha256 <64-character-hash>
   ```

4. Check the manifest, then commit and push it here:

   ```powershell
   winget validate --manifest .\winget\manifests\a\Atomictikijim\PoolTournamentManager\0.97
   ```

5. Copy the version folder into your fork of `microsoft/winget-pkgs` at
   `manifests/a/Atomictikijim/PoolTournamentManager/`, commit, and open one pull
   request for that one version.

The first pull request asks for a new package. Later ones update it, and one
version per pull request is the rule.

## The version check

`check-version-stamps.ps1` runs in CI on every push. It fails when the newest
folder here is not the app's `<Version>`, when a file's `PackageVersion` does
not match its folder, when `InstallerUrl` does not name that version, when
`ReleaseNotesUrl` does not end with that version's tag, or when the locale
file has no `ReleaseNotesUrl` at all. So a release with no winget folder keeps
the build red until the folder is added.

The check also fails when the installer file has no `InstallerSha256`, or when
the value is not 64 hexadecimal characters. So a cut-off hash or a deleted line
stops the build. It cannot compare the hash with the file: the setup is not in
this repository. Copy the whole hash from step 2 yourself.

`VersioningTests` checks the same rules in the unit test suite.

## Why the fields look like this

- `InstallerType: inno` and `Scope: machine` match
  `installer/PoolTournamentManager.iss`, which installs under `{autopf}` with
  administrator rights.
- `ProductCode` is the `AppId` in the same script, so winget can find and
  upgrade an installed copy.
- `InstallerSha256` must be the hash of the published file. If the file changes,
  the hash changes.
