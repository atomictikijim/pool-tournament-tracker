namespace PoolTournamentManager.App.Services;

/// <summary>
/// Which palette the app paints itself with. <see cref="System"/> is the default: it follows the
/// Windows "choose your color mode" setting live, which is how the app behaved before it had a
/// scheme of its own. The other three pin one palette regardless of Windows, and the operator's
/// choice is remembered between runs (see <see cref="ThemeService"/>).
/// </summary>
public enum ThemeMode
{
    /// <summary>Follow the Windows light/dark setting.</summary>
    System,

    Light,

    Dark,

    /// <summary>Dark blue-grey slate, for a dimmer room than plain Dark.</summary>
    Slate,
}

/// <summary>
/// One row of the header's appearance picker: a <see cref="ThemeMode"/> plus the label shown to the
/// operator. A tiny wrapper rather than binding the enum directly so the picker reads "Match
/// Windows" instead of "System", and so the order stays fixed.
/// </summary>
public sealed class ThemeOption
{
    /// <summary>Named MatchWindows rather than System so the field can't shadow the System
    /// namespace inside this class.</summary>
    public static readonly ThemeOption MatchWindows = new(ThemeMode.System, "Match Windows");
    public static readonly ThemeOption Light = new(ThemeMode.Light, "Light");
    public static readonly ThemeOption Dark = new(ThemeMode.Dark, "Dark");
    public static readonly ThemeOption Slate = new(ThemeMode.Slate, "Slate");

    /// <summary>Every option, in the order the picker lists them.</summary>
    public static IReadOnlyList<ThemeOption> All { get; } = new[] { MatchWindows, Light, Dark, Slate };

    private ThemeOption(ThemeMode mode, string label)
    {
        Mode = mode;
        Label = label;
    }

    public ThemeMode Mode { get; }

    public string Label { get; }

    public static ThemeOption For(ThemeMode mode) => All.First(option => option.Mode == mode);

    public override string ToString() => Label;
}
