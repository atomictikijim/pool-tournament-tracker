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

## Refresh the hash after each release

A manifest folder names one setup file, so a new release needs a new folder with
a new hash. Do this after the release workflow has attached the setup to the
release:

1. Download the setup file from the release page, for example
   `PoolTournamentManager-Setup-v0.97.exe`.
2. Get its hash:

   ```powershell
   Get-FileHash .\PoolTournamentManager-Setup-v0.97.exe -Algorithm SHA256
   ```

   The `SHA256SUMS.txt` file on the release page lists the same hash, so you
   can also copy the hash from there.

3. Copy the last version folder to a new folder named after the new version.
4. Put the new version in the folder name and in `PackageVersion` in all three
   files. Update `ReleaseDate` and `ReleaseNotesUrl` in the locale file too.
5. Put the new `InstallerUrl` and the whole new `InstallerSha256` in the
   installer file. Both go in one commit with the folder.
6. Check the manifest, then commit and push it here:

   ```powershell
   winget validate --manifest .\winget\manifests\a\Atomictikijim\PoolTournamentManager\0.97
   ```

7. Fork `microsoft/winget-pkgs`, copy the version folder into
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
