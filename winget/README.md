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

## Submit a new version

1. Bump the version in the app and in `installer/PoolTournamentManager.iss`, tag
   the release, and wait for the workflow to publish the setup.
2. Copy the three files to a new folder named after the version.
3. Put the new `InstallerUrl` and the SHA-256 of the new setup in the installer
   manifest. Get the hash with:

   ```powershell
   Get-FileHash .\PoolTournamentManager-Setup-v0.97.exe -Algorithm SHA256
   ```

4. Check the manifest before you send it:

   ```powershell
   winget validate --manifest .\winget\manifests\a\Atomictikijim\PoolTournamentManager\0.97
   ```

5. Fork `microsoft/winget-pkgs`, copy the version folder into
   `manifests/a/Atomictikijim/PoolTournamentManager/`, commit, and open one pull
   request for that one version.

The first pull request asks for a new package. Later ones update it, and one
version per pull request is the rule.

## Why the fields look like this

- `InstallerType: inno` and `Scope: machine` match
  `installer/PoolTournamentManager.iss`, which installs under `{autopf}` with
  administrator rights.
- `ProductCode` is the `AppId` in the same script, so winget can find and
  upgrade an installed copy.
- `InstallerSha256` must be the hash of the published file. If the file changes,
  the hash changes.
