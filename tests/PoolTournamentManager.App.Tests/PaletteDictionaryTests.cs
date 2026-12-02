using System.Xml.Linq;
using PoolTournamentManager.App.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Guards the one thing about a palette that can't be checked by using the app: that every scheme
/// defines exactly the same brush keys. Every themed surface is a <c>DynamicResource</c>, and an
/// unresolvable <c>DynamicResource</c> fails silently - the property keeps its default value, so a
/// scheme that's missing a brush renders black text on a transparent background in one corner of one
/// window rather than throwing. This reads the palette XAML files as XML (no WPF Application needed)
/// and pins the key set, so a scheme added later can't ship incomplete.
/// </summary>
public class PaletteDictionaryTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void EveryPalette_DefinesExactlyTheSameBrushKeys()
    {
        var palettes = PaletteKeys();

        Assert.True(palettes.ContainsKey("Light"), "Themes/Palette.Light.xaml is missing.");
        Assert.True(palettes.ContainsKey("Dark"), "Themes/Palette.Dark.xaml is missing.");

        var expected = palettes["Light"];

        // Guard the test itself: if the XAML scan ever stopped finding keys, every set would be empty,
        // compare equal, and this would pass while proving nothing.
        Assert.True(expected.Count >= 10, $"The Light palette parsed with only {expected.Count} brush key(s) - the XAML scan is probably broken.");
        Assert.Contains("AppBackgroundBrush", expected);
        Assert.Contains("AccentPrimaryBrush", expected);
        Assert.Contains("TextPrimaryBrush", expected);

        foreach (var (name, actual) in palettes)
        {
            var missing = expected.Except(actual).OrderBy(key => key, StringComparer.Ordinal).ToArray();
            var extra = actual.Except(expected).OrderBy(key => key, StringComparer.Ordinal).ToArray();

            Assert.True(
                missing.Length == 0,
                $"Themes/Palette.{name}.xaml is missing brush key(s) the Light palette defines: {string.Join(", ", missing)}.");
            Assert.True(
                extra.Length == 0,
                $"Themes/Palette.{name}.xaml defines brush key(s) no other palette does: {string.Join(", ", extra)}.");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryThemeMode_ResolvesToAPaletteFileWithTheSameKeys(bool windowsIsLight)
    {
        var directory = ThemeDirectory();
        var expected = LoadKeys(Path.Combine(directory, "Palette.Light.xaml"));

        foreach (var mode in Enum.GetValues<ThemeMode>())
        {
            var source = ThemeService.ResolvePaletteSource(mode, windowsIsLight);
            var path = Path.Combine(directory, Path.GetFileName(source));

            Assert.True(File.Exists(path), $"ThemeMode.{mode} resolves to {source}, which does not exist.");
            Assert.True(
                expected.SetEquals(LoadKeys(path)),
                $"ThemeMode.{mode} resolves to {source}, whose brush keys differ from Themes/Palette.Light.xaml.");
        }
    }

    [Fact]
    public void EveryPaletteFile_IsReachableFromAThemeMode()
    {
        // Both Windows settings, because "Match Windows" resolves to Light or Dark depending on it.
        var reachable = Enum.GetValues<ThemeMode>()
            .SelectMany(mode => new[] { true, false })
            .Select(windowsIsLight => Path.GetFileName(ThemeService.ResolvePaletteSource(ThemeMode.System, windowsIsLight)))
            .Concat(Enum.GetValues<ThemeMode>().Select(mode => Path.GetFileName(ThemeService.ResolvePaletteSource(mode, true))))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var files = Directory.GetFiles(ThemeDirectory(), "Palette.*.xaml").Select(Path.GetFileName).ToArray();

        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            Assert.True(reachable.Contains(file!), $"{file} ships but no ThemeMode selects it.");
        }
    }

    private static Dictionary<string, HashSet<string>> PaletteKeys()
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var path in Directory.GetFiles(ThemeDirectory(), "Palette.*.xaml"))
        {
            var file = Path.GetFileNameWithoutExtension(path); // "Palette.Slate"
            result[file["Palette.".Length..]] = LoadKeys(path);
        }

        return result;
    }

    /// <summary>Every <c>x:Key</c> declared in a palette dictionary - one per SolidColorBrush.</summary>
    private static HashSet<string> LoadKeys(string path)
    {
        var document = XDocument.Load(path);
        return document.Root!.Elements()
            .Select(element => element.Attribute(Xaml + "Key")?.Value)
            .Where(key => !string.IsNullOrEmpty(key))
            .Select(key => key!)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The palettes, copied next to the test binaries by this project's csproj (they are
    /// compiled Pages in the App project, so they wouldn't otherwise be here).</summary>
    private static string ThemeDirectory()
    {
        var themes = Path.Combine(AppContext.BaseDirectory, "Themes");
        Assert.True(Directory.Exists(themes), $"Expected the palette directory at {themes}.");
        return themes;
    }
}
