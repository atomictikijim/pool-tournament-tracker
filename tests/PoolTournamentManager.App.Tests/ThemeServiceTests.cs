using PoolTournamentManager.App.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Covers the appearance picker's logic without a running Application: which palette file each
/// choice maps to (Match Windows resolving through the OS setting, the pinned schemes ignoring it),
/// and that a chosen scheme is remembered between runs. Swapping the palette dictionary and
/// repainting windows needs a live Application and is exercised by running the app.
/// </summary>
public class ThemeServiceTests
{
    [Theory]
    [InlineData(ThemeMode.System, true, "Themes/Palette.Light.xaml")]
    [InlineData(ThemeMode.System, false, "Themes/Palette.Dark.xaml")]
    [InlineData(ThemeMode.Light, true, "Themes/Palette.Light.xaml")]
    [InlineData(ThemeMode.Light, false, "Themes/Palette.Light.xaml")]
    [InlineData(ThemeMode.Dark, true, "Themes/Palette.Dark.xaml")]
    [InlineData(ThemeMode.Dark, false, "Themes/Palette.Dark.xaml")]
    [InlineData(ThemeMode.Slate, true, "Themes/Palette.Slate.xaml")]
    [InlineData(ThemeMode.Slate, false, "Themes/Palette.Slate.xaml")]
    [InlineData(ThemeMode.Tap, true, "Themes/Palette.Tap.xaml")]
    [InlineData(ThemeMode.Tap, false, "Themes/Palette.Tap.xaml")]
    public void ResolvePaletteSource_FollowsWindowsOnlyForMatchWindows(
        ThemeMode mode, bool windowsIsLight, string expected)
    {
        Assert.Equal(expected, ThemeService.ResolvePaletteSource(mode, windowsIsLight));
    }

    [Fact]
    public void Start_AppliesTheSchemeChosenLastRun()
    {
        var path = TempPreferencesPath();
        try
        {
            var first = new ThemeService(path);
            first.Start();
            Assert.Equal(ThemeMode.System, first.Mode);
            first.SelectedOption = ThemeOption.For(ThemeMode.Slate);
            first.Stop();

            var second = new ThemeService(path);
            second.Start();
            Assert.Equal(ThemeMode.Slate, second.Mode);
            second.Stop();
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void Start_FallsBackToMatchWindows_WhenTheSavedValueIsUnrecognised()
    {
        var path = TempPreferencesPath();
        try
        {
            File.WriteAllText(path, "chartreuse");

            var service = new ThemeService(path);
            service.Start();

            Assert.Equal(ThemeMode.System, service.Mode);
            service.Stop();
        }
        finally
        {
            Delete(path);
        }
    }

    [Fact]
    public void SelectingAScheme_BeforeStart_WritesNothing()
    {
        var path = TempPreferencesPath();
        try
        {
            // A view-model built in a test (or DI resolving the service early) must not persist a
            // scheme the operator never chose.
            var service = new ThemeService(path);
            service.SelectedOption = ThemeOption.For(ThemeMode.Dark);

            Assert.False(File.Exists(path));
        }
        finally
        {
            Delete(path);
        }
    }

    private static string TempPreferencesPath()
        => Path.Combine(Path.GetTempPath(), $"ptm-appearance-{Guid.NewGuid():N}.txt");

    private static void Delete(string path)
    {
        if (File.Exists(path))
        {
            try { File.Delete(path); } catch { }
        }
    }
}
