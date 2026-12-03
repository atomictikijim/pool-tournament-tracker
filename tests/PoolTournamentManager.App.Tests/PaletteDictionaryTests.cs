using System.Xml.Linq;
using PoolTournamentManager.App.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Guards the things about a palette that can't be checked by using the app: that every scheme
/// defines exactly the same brush keys, and that its colours are actually readable. Every themed
/// surface is a <c>DynamicResource</c>, and an unresolvable key fails silently - the property keeps
/// its default, so a scheme missing a brush renders black text on a transparent background in one
/// corner of one window rather than throwing. Colour values have a matching trap: a palette can
/// declare every brush and still be unreadable (an accent the same shade as the body text), which
/// only shows up when someone looks at that scheme. This reads the palette XAML as XML (no WPF
/// Application needed) and checks both.
/// </summary>
public class PaletteDictionaryTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void EveryPalette_DefinesExactlyTheSameBrushKeys()
    {
        var palettes = Palettes();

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
            var missing = expected.Keys.Except(actual.Keys).OrderBy(key => key, StringComparer.Ordinal).ToArray();
            var extra = actual.Keys.Except(expected.Keys).OrderBy(key => key, StringComparer.Ordinal).ToArray();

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
        var expected = LoadBrushes(Path.Combine(directory, "Palette.Light.xaml"));

        foreach (var mode in Enum.GetValues<ThemeMode>())
        {
            var source = ThemeService.ResolvePaletteSource(mode, windowsIsLight);
            var path = Path.Combine(directory, Path.GetFileName(source));

            Assert.True(File.Exists(path), $"ThemeMode.{mode} resolves to {source}, which does not exist.");
            Assert.True(
                expected.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(LoadBrushes(path).Keys),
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

    /// <summary>Text has to stay readable on the surfaces it actually sits on, and the caption on an
    /// accent-filled control (buttons, the selected tab) has to stay readable on the accent itself.
    /// Thresholds are WCAG AA: 4.5:1 for body text, 3:1 for secondary/caption text.</summary>
    [Fact]
    public void EveryPalette_HasReadableTextAndCaptionPairs()
    {
        foreach (var (name, brushes) in Palettes())
        {
            AssertContrastAtLeast(name, brushes, "AccentPrimaryTextBrush", "AccentPrimaryBrush", 4.5);
            AssertContrastAtLeast(name, brushes, "TextPrimaryBrush", "AppBackgroundBrush", 4.5);
            AssertContrastAtLeast(name, brushes, "TextPrimaryBrush", "CardBackgroundBrush", 4.5);
            AssertContrastAtLeast(name, brushes, "TextSecondaryBrush", "CardBackgroundBrush", 3.0);
            AssertContrastAtLeast(name, brushes, "TextSecondaryBrush", "SurfaceBackgroundBrush", 3.0);
        }
    }

    /// <summary>The accent marks emphasis inside body text - a winning name, a section label, a
    /// link - so it has to look different from ordinary text on the same background. Either a real
    /// luminance step (a white accent over grey text, blue over near-black) or a strong hue/saturation
    /// difference (the Nineball Tour's yellow over off-white) counts; the same shade twice does not.
    /// </summary>
    [Fact]
    public void EveryPalette_AccentStandsApartFromBodyText()
    {
        foreach (var (name, brushes) in Palettes())
        {
            var accent = brushes["AccentPrimaryBrush"];
            var text = brushes["TextPrimaryBrush"];

            var contrast = ContrastRatio(accent, text);
            var saturationGap = Math.Abs(Saturation(accent) - Saturation(text));

            Assert.True(
                contrast >= 1.5 || saturationGap >= 0.3,
                $"Themes/Palette.{name}.xaml's accent and body text are too alike: contrast {contrast:0.00}:1 " +
                $"and saturation difference {saturationGap:0.00} (need 1.5:1 or 0.30).");
        }
    }

    /// <summary>Click-to-trace fades the boxes and connectors off a traced path to a per-palette
    /// opacity, which the templates take as a DynamicResource inside their IsDimmed trigger. An
    /// unresolvable key fails silently - the trigger resolves to nothing, the board simply stops
    /// dimming, and nothing throws - so guard that every palette defines both keys.
    ///
    /// The box value is then checked by arithmetic rather than by a range: the name an operator has
    /// to read on a dimmed box is <c>TextPrimaryBrush</c> composited over <c>CardBackgroundBrush</c>
    /// at that palette's opacity, and that blended colour still has to clear 3:1 against the card it
    /// sits on. This is the same bar the value was tuned to on screen in the Light and Slate schemes,
    /// now measured for every scheme - including the ones nobody has looked at. It is also why the
    /// dark schemes do not share one number: dimming pulls text <em>towards</em> the card, so how
    /// much a palette can afford depends on how far apart its own text and card colours already are.
    /// </summary>
    [Fact]
    public void EveryPalette_DimsTheBoardWithoutLosingTheNames()
    {
        foreach (var (name, brushes) in Palettes())
        {
            var path = Path.Combine(ThemeDirectory(), $"Palette.{name}.xaml");
            var doubles = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var element in XDocument.Load(path).Root!.Elements())
            {
                var key = element.Attribute(Xaml + "Key")?.Value;
                if (key is null || element.Name.LocalName != "Double")
                {
                    continue;
                }

                doubles[key] = double.Parse(element.Value.Trim(), System.Globalization.CultureInfo.InvariantCulture);
            }

            Assert.True(doubles.TryGetValue("BracketDimOpacity", out var dim),
                $"Themes/Palette.{name}.xaml does not define BracketDimOpacity, so the traced board would stop dimming in that scheme.");
            Assert.True(doubles.TryGetValue("BracketDimLineOpacity", out _),
                $"Themes/Palette.{name}.xaml does not define BracketDimLineOpacity, so the traced board's connectors would stop fading.");

            var card = brushes["CardBackgroundBrush"];
            var dimmed = Blend(brushes["TextPrimaryBrush"], card, dim);
            var ratio = ContrastRatio(dimmed, card);
            Assert.True(
                ratio >= 3.0,
                $"Themes/Palette.{name}.xaml dims off-path boxes to {dim:0.00}, which leaves the name at only {ratio:0.00}:1 against the card (needs 3:1).");
        }
    }

    private static void AssertContrastAtLeast(
        string palette,
        Dictionary<string, Rgb> brushes,
        string foregroundKey,
        string backgroundKey,
        double minimum)
    {
        var ratio = ContrastRatio(brushes[foregroundKey], brushes[backgroundKey]);
        Assert.True(
            ratio >= minimum,
            $"Themes/Palette.{palette}.xaml: {foregroundKey} on {backgroundKey} is only {ratio:0.00}:1 (needs {minimum}:1).");
    }

    private static Dictionary<string, Dictionary<string, Rgb>> Palettes()
    {
        var result = new Dictionary<string, Dictionary<string, Rgb>>(StringComparer.Ordinal);
        foreach (var path in Directory.GetFiles(ThemeDirectory(), "Palette.*.xaml"))
        {
            var file = Path.GetFileNameWithoutExtension(path); // "Palette.Slate"
            result[file["Palette.".Length..]] = LoadBrushes(path);
        }

        return result;
    }

    /// <summary>Every <c>x:Key</c> declared in a palette dictionary with the colour it paints.</summary>
    private static Dictionary<string, Rgb> LoadBrushes(string path)
    {
        var document = XDocument.Load(path);
        var brushes = new Dictionary<string, Rgb>(StringComparer.Ordinal);

        foreach (var element in document.Root!.Elements())
        {
            var key = element.Attribute(Xaml + "Key")?.Value;
            var color = element.Attribute("Color")?.Value;
            if (string.IsNullOrEmpty(key) || color is null)
            {
                continue;
            }

            brushes[key] = ParseColor(color);
        }

        return brushes;
    }

    /// <summary>"#RRGGBB" or "#AARRGGBB" (the alpha is ignored - every palette brush is opaque).</summary>
    private static Rgb ParseColor(string value)
    {
        var hex = value.TrimStart('#');
        Assert.True(hex.Length is 6 or 8, $"Unreadable colour value '{value}' in a palette dictionary.");

        var offset = hex.Length - 6;
        return new Rgb(
            Convert.ToByte(hex.Substring(offset, 2), 16),
            Convert.ToByte(hex.Substring(offset + 2, 2), 16),
            Convert.ToByte(hex.Substring(offset + 4, 2), 16));
    }

    /// <summary>The colour a foreground paints when its element sits at <paramref name="alpha"/>
    /// opacity over an opaque background: plain source-over compositing in sRGB, which is what WPF
    /// does for a uniform <c>Opacity</c>.</summary>
    private static Rgb Blend(Rgb fore, Rgb back, double alpha) => new(
        (byte)Math.Round((alpha * fore.R) + ((1 - alpha) * back.R)),
        (byte)Math.Round((alpha * fore.G) + ((1 - alpha) * back.G)),
        (byte)Math.Round((alpha * fore.B) + ((1 - alpha) * back.B)));

    private static double ContrastRatio(Rgb first, Rgb second)
    {
        var lighter = Math.Max(RelativeLuminance(first), RelativeLuminance(second));
        var darker = Math.Min(RelativeLuminance(first), RelativeLuminance(second));
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double RelativeLuminance(Rgb color) =>
        (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static double Saturation(Rgb color)
    {
        var max = Math.Max(color.R, Math.Max(color.G, color.B));
        var min = Math.Min(color.R, Math.Min(color.G, color.B));
        return max == 0 ? 0 : (max - min) / (double)max;
    }

    /// <summary>The palettes, copied next to the test binaries by this project's csproj (they are
    /// compiled Pages in the App project, so they wouldn't otherwise be here).</summary>
    private static string ThemeDirectory()
    {
        var themes = Path.Combine(AppContext.BaseDirectory, "Themes");
        Assert.True(Directory.Exists(themes), $"Expected the palette directory at {themes}.");
        return themes;
    }

    private readonly record struct Rgb(byte R, byte G, byte B);
}
