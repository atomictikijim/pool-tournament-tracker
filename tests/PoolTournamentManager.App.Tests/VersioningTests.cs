using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Release workflow publishes the installer under the tag's version and refuses to build when
/// <c>installer/PoolTournamentManager.iss</c> disagrees with the tag. From v0.55.4 on the app version was
/// bumped in the .csproj and the .iss was left at 0.55.3, so each tag built, tested green, and then died
/// at that check - the run went red and no release was ever published. Checking the two here means a bump
/// that forgets the installer fails CI on the commit that introduces it, not silently at tag time.
/// The winget manifest pins one version in its folder and in each file, and it pins the setup URL,
/// the release notes URL and the setup's SHA-256, so check all of those too.
/// </summary>
public class VersioningTests
{
    [Fact]
    public void TheInstallerVersion_MatchesTheAppVersion()
    {
        var root = RepositoryRoot();
        var appVersion = AppVersion(root);

        var script = File.ReadAllText(Path.Combine(root, "installer", "PoolTournamentManager.iss"));
        var match = Regex.Match(script, "#define\\s+MyAppVersion\\s+\"(?<version>[^\"]+)\"");
        Assert.True(match.Success, "installer/PoolTournamentManager.iss declares no MyAppVersion.");
        var installerVersion = match.Groups["version"].Value.Trim();

        Assert.Equal(appVersion, installerVersion);
    }

    [Fact]
    public void TheWingetManifestVersion_MatchesTheAppVersion()
    {
        var root = RepositoryRoot();
        var appVersion = AppVersion(root);

        var wingetRoot = Path.Combine(root, "winget", "manifests", "a", "Atomictikijim", "PoolTournamentManager");
        Assert.True(Directory.Exists(wingetRoot), $"Missing winget manifest folder: {wingetRoot}");

        var versionFolders = Directory.GetDirectories(wingetRoot)
            .Select(Path.GetFileName)
            .Where(name => name is not null && Regex.IsMatch(name, @"^\d+\.\d+(\.\d+)?$"))
            .OrderBy(name => Version.Parse(name!))
            .ToList();
        Assert.True(versionFolders.Count > 0, $"No version folder in {wingetRoot}.");

        var newest = versionFolders[^1];
        Assert.True(
            newest == appVersion,
            $"winget manifest is at {newest} but the app is at {appVersion} - add the {appVersion} winget folder.");

        var files = Directory.GetFiles(Path.Combine(wingetRoot, appVersion), "*.yaml");
        Assert.True(files.Length > 0, $"The winget {appVersion} folder has no manifest files.");
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            var match = Regex.Match(text, "PackageVersion:\\s*(?<version>\\S+)");
            Assert.True(match.Success, $"{Path.GetFileName(file)} has no PackageVersion.");
            Assert.Equal(appVersion, match.Groups["version"].Value);
        }
    }

    [Fact]
    public void TheWingetManifestLinksAndHash_MatchTheAppVersion()
    {
        var root = RepositoryRoot();
        var appVersion = AppVersion(root);

        var folder = Path.Combine(
            root, "winget", "manifests", "a", "Atomictikijim", "PoolTournamentManager", appVersion);
        var files = Directory.GetFiles(folder, "*.yaml");
        Assert.True(files.Length > 0, $"The winget {appVersion} folder has no manifest files.");

        var urlPart = $"/download/v{Regex.Escape(appVersion)}/";
        var notesTag = $"/tag/v{appVersion}";

        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            var text = File.ReadAllText(file);

            // The InstallerUrl, when present, must name the v<version> download.
            var urlMatch = Regex.Match(text, "InstallerUrl:[ \\t]*(\\S+)");
            if (urlMatch.Success)
            {
                var url = urlMatch.Groups[1].Value.Trim('"', '\'');
                Assert.True(
                    Regex.IsMatch(url, urlPart),
                    $"{name} points InstallerUrl at {url} - it must name the v{appVersion} file.");
            }

            // The ReleaseNotesUrl must end at this version's tag, and the locale manifest must have one.
            var notesMatch = Regex.Match(text, "ReleaseNotesUrl:[ \\t]*(\\S+)");
            if (notesMatch.Success)
            {
                var notesUrl = notesMatch.Groups[1].Value.Trim('"', '\'');
                Assert.True(
                    Regex.IsMatch(notesUrl, Regex.Escape(notesTag) + "$"),
                    $"{name} points ReleaseNotesUrl at {notesUrl} - it must end with {notesTag}.");
            }
            else if (IsManifestType(text, "defaultLocale"))
            {
                Assert.True(false, $"{name} has no ReleaseNotesUrl - add the link to the v{appVersion} release notes.");
            }

            // The installer manifest must name a hash, and every hash must be 64 hexadecimal characters.
            var hashes = Regex.Matches(text, "InstallerSha256:[ \\t]*(\\S*)");
            if (IsManifestType(text, "installer"))
            {
                Assert.True(hashes.Count > 0, $"{name} has no InstallerSha256 - add the 64-character SHA-256 of the setup file.");
            }
            foreach (Match hash in hashes)
            {
                var sha = hash.Groups[1].Value.Trim('"', '\'');
                Assert.True(
                    Regex.IsMatch(sha, "^[0-9A-Fa-f]{64}$"),
                    $"{name} has InstallerSha256 '{sha}' ({sha.Length} characters) - it must be 64 hexadecimal characters.");
            }
        }
    }

    /// <summary>True when the manifest text declares the given <c>ManifestType</c> on its own line.</summary>
    private static bool IsManifestType(string text, string manifestType) =>
        Regex.IsMatch(text, $"(?m)^ManifestType:[ \\t]*{Regex.Escape(manifestType)}[ \\t]*$");

    /// <summary>The app's <c>&lt;Version&gt;</c> from the .csproj, checked to look like a version.</summary>
    private static string AppVersion(string root)
    {
        var project = XDocument.Load(
            Path.Combine(root, "src", "PoolTournamentManager.App", "PoolTournamentManager.App.csproj"));
        var appVersion = project.Descendants("Version").FirstOrDefault()?.Value.Trim();
        Assert.False(string.IsNullOrEmpty(appVersion), "The app .csproj has no <Version>.");
        Assert.Matches(@"^\d+\.\d+(\.\d+)?$", appVersion!);
        return appVersion!;
    }

    /// <summary>The checkout root, found by walking up from the test binaries to the solution.</summary>
    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "PoolTournamentManager.sln")) &&
                File.Exists(Path.Combine(directory.FullName, "installer", "PoolTournamentManager.iss")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException(
            $"Could not find the repository root above {AppContext.BaseDirectory}.");
    }
}
