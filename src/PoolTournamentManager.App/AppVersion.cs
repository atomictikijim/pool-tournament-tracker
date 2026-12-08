using System.Reflection;

namespace PoolTournamentManager.App;

/// <summary>
/// The version of the running app, read from the build rather than typed anywhere. The build's
/// &lt;Version&gt; becomes the assembly's informational version ("0.80"), so the About box and the
/// update check both compare the number the installer shipped rather than the fixed
/// &lt;AssemblyVersion&gt; that never changes between releases.
/// </summary>
public static class AppVersion
{
    /// <summary>The running version, e.g. 0.80 or 0.61.3. Never null.</summary>
    public static Version Current { get; } = ReadRunningVersion();

    /// <summary>"0.80" or "0.61.3" - the app's own 0.&lt;major&gt;[.&lt;ui&gt;] spelling, with no
    /// trailing ".0" for a two-part version.</summary>
    public static string Label => Format(Current);

    public static string Format(Version version) =>
        version.Build > 0
            ? $"{version.Major}.{version.Minor}.{version.Build}"
            : $"{version.Major}.{version.Minor}";

    /// <summary>
    /// Reads a version out of a release tag ("v0.80"), an informational version ("0.80+abcdef") or
    /// a plain number ("0.61.3"). The "v" prefix and any "+build" or "-prerelease" suffix are
    /// dropped before parsing. Null when there is no version in the text.
    /// </summary>
    public static Version? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
        {
            value = value[1..];
        }

        var plus = value.IndexOf('+');
        if (plus >= 0)
        {
            value = value[..plus];
        }

        var dash = value.IndexOf('-');
        if (dash >= 0)
        {
            value = value[..dash];
        }

        return Version.TryParse(value, out var version) ? version : null;
    }

    private static Version ReadRunningVersion()
    {
        var assembly = typeof(AppVersion).Assembly;
        var informational = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        return Parse(informational)
            ?? assembly.GetName().Version
            ?? new Version(0, 0);
    }
}
