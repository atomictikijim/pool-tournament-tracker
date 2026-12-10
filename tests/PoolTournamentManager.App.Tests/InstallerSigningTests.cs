using System.Diagnostics;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The installer is signed by <c>installer/Sign-Build.ps1</c>, called by the local build with -Sign
/// and by the release workflow. The dangerous failure is quiet: a build that says "signed" and ships
/// an unsigned setup leaves SmartScreen warning on every download. So the guard is tested by running
/// it - it must stop without a certificate, and say so plainly when a release goes out unsigned.
/// </summary>
public class InstallerSigningTests
{
    [Fact]
    public void SigningWithoutACertificate_StopsAndNamesWhatIsMissing()
    {
        var result = RunSignScript("-File", "PoolTournamentManager-Setup-v0.0.exe");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("PTM_SIGN_PFX", result.Output);
        Assert.Contains("PTM_SIGN_THUMBPRINT", result.Output);
        Assert.Contains("Signing the installer", result.Output);
    }

    [Fact]
    public void AnUnsignedBuild_IsSaidOutLoud_AndDoesNotFailTheRelease()
    {
        var result = RunSignScript("-File", "PoolTournamentManager-Setup-v0.0.exe", "-AllowUnsigned");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("UNSIGNED", result.Output);
        Assert.Contains("PoolTournamentManager-Setup-v0.0.exe", result.Output);
    }

    [Fact]
    public void CheckingTheSetup_WithoutACertificate_Stops()
    {
        var result = RunSignScript("-Check");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("No signing certificate is set", result.Output);
    }

    [Fact]
    public void TheBuildAndTheReleaseWorkflow_SignTheAppExeAndTheSetup()
    {
        var build = File.ReadAllText(Path.Combine(RepositoryRoot(), "build-installer.ps1"));

        // The local build asks before it publishes, then signs both files it produced.
        Assert.Contains("& $signScript -Check", build);
        Assert.Contains("& $signScript -File $appExe", build);
        Assert.Contains("PoolTournamentManager-Setup-v$version.exe", build);
        Assert.Contains("Write-Warning", build);

        var workflow = File.ReadAllText(
            Path.Combine(RepositoryRoot(), ".github", "workflows", "release.yml"));

        Assert.Contains(
            "Sign-Build.ps1 -File publish/win-x64/PoolTournamentManager.App.exe",
            workflow);
        Assert.Contains(
            "Sign-Build.ps1 -File \"installer/output/PoolTournamentManager-Setup-v$version.exe\"",
            workflow);
        Assert.Contains("PTM_SIGN_PFX_BASE64", workflow);
        // A repository without the secrets still releases; it says the build is unsigned.
        Assert.Contains("-AllowUnsigned", workflow);
    }

    [Fact]
    public void TheSigningScript_NeverWritesThePasswordOut()
    {
        var script = File.ReadAllText(
            Path.Combine(RepositoryRoot(), "installer", "Sign-Build.ps1"));

        Assert.Contains("PTM_SIGN_PFX_PASSWORD", script);

        // The password is handed to signtool only; a line that writes it would end up in the CI log.
        var leaking = script
            .Split('\n')
            .Where(line => line.Contains("Write-Host") || line.Contains("Write-Warning"))
            .Where(line => line.Contains("Password"))
            .ToList();
        Assert.Empty(leaking);
    }

    private static (int ExitCode, string Output) RunSignScript(params string[] arguments)
    {
        var root = RepositoryRoot();
        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = root
        };

        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(Path.Combine(root, "installer", "Sign-Build.ps1"));
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // A certificate on this machine must not make the guard pass in a test, and its password
        // must not be passed into a process the test starts.
        foreach (var name in new[]
                 {
                     "PTM_SIGN_PFX", "PTM_SIGN_PFX_BASE64", "PTM_SIGN_PFX_PASSWORD",
                     "PTM_SIGN_THUMBPRINT", "PTM_SIGN_STORE"
                 })
        {
            startInfo.Environment.Remove(name);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start powershell.exe.");
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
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
