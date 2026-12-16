using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Release workflow publishes the installer under the tag's version and refuses to build when
/// <c>installer/PoolTournamentManager.iss</c> disagrees with the tag. From v0.55.4 on the app version was
/// bumped in the .csproj and the .iss was left at 0.55.3, so each tag built, tested green, and then died
/// at that check - the run went red and no release was ever published. Checking the two here means a bump
/// that forgets the installer fails CI on the commit that introduces it, not silently at tag time.
/// The winget manifest pins one version in its folder and in each file, so check that too.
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
