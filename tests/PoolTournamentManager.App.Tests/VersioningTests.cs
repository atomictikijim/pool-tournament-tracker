using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Release workflow publishes the installer under the tag's version and refuses to build when
/// <c>installer/PoolTournamentManager.iss</c> disagrees with the tag. From v0.55.4 on the app version was
/// bumped in the .csproj and the .iss was left at 0.55.3, so each tag built, tested green, and then died
/// at that check - the run went red and no release was ever published. Checking the two here means a bump
/// that forgets the installer fails CI on the commit that introduces it, not silently at tag time.
/// </summary>
public class VersioningTests
{
    [Fact]
    public void TheInstallerVersion_MatchesTheAppVersion()
    {
        var root = RepositoryRoot();

        var project = XDocument.Load(
            Path.Combine(root, "src", "PoolTournamentManager.App", "PoolTournamentManager.App.csproj"));
        var appVersion = project.Descendants("Version").FirstOrDefault()?.Value.Trim();
        Assert.False(string.IsNullOrEmpty(appVersion), "The app .csproj has no <Version>.");
        Assert.Matches(@"^\d+\.\d+(\.\d+)?$", appVersion!);

        var script = File.ReadAllText(Path.Combine(root, "installer", "PoolTournamentManager.iss"));
        var match = Regex.Match(script, "#define\\s+MyAppVersion\\s+\"(?<version>[^\"]+)\"");
        Assert.True(match.Success, "installer/PoolTournamentManager.iss declares no MyAppVersion.");
        var installerVersion = match.Groups["version"].Value.Trim();

        Assert.Equal(appVersion, installerVersion);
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
