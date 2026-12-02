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

    /// <summary>Light scheme in the APA Pool League's blues.</summary>
    Apa,

    /// <summary>Navy-and-red scheme in the USA Pool League's colours.</summary>
    UsaPoolLeague,

    /// <summary>Strictly monochrome scheme after the Billiard Congress of America's mark.</summary>
    Bca,

    /// <summary>Near-black with the 9-ball's yellow, after the World Nineball Tour's broadcast
    /// graphics.</summary>
    NineballTour,

    /// <summary>Light scheme in the TAP Pool League's wordmark colours - crimson and navy.</summary>
    Tap,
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
    public static readonly ThemeOption Apa = new(ThemeMode.Apa, "APA League");
    public static readonly ThemeOption UsaPoolLeague = new(ThemeMode.UsaPoolLeague, "USA Pool League");
    public static readonly ThemeOption Bca = new(ThemeMode.Bca, "BCA Classic");
    public static readonly ThemeOption NineballTour = new(ThemeMode.NineballTour, "Nineball Tour");
    public static readonly ThemeOption Tap = new(ThemeMode.Tap, "TAP League");

    /// <summary>Every option, in the order the picker lists them.</summary>
    public static IReadOnlyList<ThemeOption> All { get; } = new[]
    {
        MatchWindows, Light, Dark, Slate, Apa, UsaPoolLeague, Bca, NineballTour, Tap,
    };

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
