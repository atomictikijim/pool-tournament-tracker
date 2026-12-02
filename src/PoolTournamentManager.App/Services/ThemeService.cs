using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Win32;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Keeps the app's color palette (one Palette.*.xaml per scheme) in sync with the operator's
/// appearance choice: "Match Windows" (the default, which live-tracks the Windows light/dark
    /// setting) or one of the fixed schemes - Light, Dark, Slate and the five league-inspired
    /// palettes. The choice is remembered
/// between runs in %LOCALAPPDATA%\PoolTournamentManager\appearance.txt, beside the database. Every
/// themed brush is a DynamicResource, so a change repaints the whole app instantly with no restart,
/// and every window - main, modal dialogs and the Display window - shares this one palette entry.
/// Also colors each window's native title bar to match (WPF resources can't reach the title bar
/// itself - see TitleBarColorizer), reapplying to every open window on any change and exposing
/// ApplyTitleBar for a newly-created window to call once its HWND exists.
/// </summary>
public partial class ThemeService : ObservableObject
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string PreferencesFileName = "appearance.txt";

    private readonly string _preferencesPath;

    private bool _started;
    private bool _suppressPersist;
    private bool _lightChrome = true;

    public ThemeService()
        : this(preferencesPath: null)
    {
    }

    /// <summary>Takes the preferences file's path so a test can round-trip a scheme without touching
    /// the operator's real setting; production resolves it to the app's data folder.</summary>
    public ThemeService(string? preferencesPath)
    {
        _preferencesPath = preferencesPath ?? DefaultPreferencesPath;
    }

    /// <summary>The rows of the header's appearance picker.</summary>
    public IReadOnlyList<ThemeOption> ThemeOptions => ThemeOption.All;

    /// <summary>The operator's current choice; two-way bound to the header picker, so setting it from
    /// the UI is the only thing that changes the app's scheme.</summary>
    [ObservableProperty]
    private ThemeOption _selectedOption = ThemeOption.MatchWindows;

    public ThemeMode Mode => SelectedOption.Mode;

    partial void OnSelectedOptionChanged(ThemeOption value)
    {
        // Before Start (a test, or DI resolving the service early) there is no Application to repaint
        // and nothing should be written to disk; Start loads the saved choice and applies it instead.
        if (!_started)
        {
            return;
        }

        ApplyTheme();
        SavePreferredMode(value.Mode);
    }

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;

        if (LoadPreferredMode() is { } saved && saved != SelectedOption.Mode)
        {
            _suppressPersist = true; // Re-saving the value we just read would be pointless churn.
            try
            {
                SelectedOption = ThemeOption.For(saved);
            }
            finally
            {
                _suppressPersist = false;
            }
        }

        ApplyTheme();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public void Stop()
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    /// <summary>Colors one window's title bar to match the currently-active theme. Call this once
    /// the window's HWND exists (e.g. on SourceInitialized) - needed because a window opened after
    /// startup (like the Display window) won't have been included in the last theme application.</summary>
    public void ApplyTitleBar(Window window)
    {
        if (_lightChrome)
        {
            // Let the system draw the default light caption - it already matches a light app.
            TitleBarColorizer.Apply(window, captionColor: null, textColor: null);
        }
        else
        {
            var resources = Application.Current.Resources;
            var captionColor = ((SolidColorBrush)resources["WindowChromeBrush"]).Color;
            var textColor = ((SolidColorBrush)resources["TextPrimaryBrush"]).Color;
            TitleBarColorizer.Apply(window, captionColor, textColor);
        }
    }

    /// <summary>Which palette file a given choice means. "Match Windows" resolves through the OS
    /// setting; the fixed schemes ignore it. Public so the mapping is testable without a running
    /// Application (swapping the dictionary itself needs one) - and so PaletteDictionaryTests can
    /// check that every mode's file exists and defines the same brushes.</summary>
    public static string ResolvePaletteSource(ThemeMode mode, bool windowsIsLight) =>
        $"Themes/Palette.{mode switch
        {
            ThemeMode.Light => "Light",
            ThemeMode.Dark => "Dark",
            ThemeMode.Slate => "Slate",
            ThemeMode.Apa => "Apa",
            ThemeMode.UsaPoolLeague => "UsaPoolLeague",
            ThemeMode.Bca => "Bca",
            ThemeMode.NineballTour => "NineballTour",
            ThemeMode.Tap => "Tap",
            _ => windowsIsLight ? "Light" : "Dark",
        }}.xaml";

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color))
        {
            return;
        }

        // A pinned scheme must not flip when Windows does; only "Match Windows" follows the OS.
        if (SelectedOption.Mode != ThemeMode.System)
        {
            return;
        }

        ApplyCurrentWindowsTheme();
    }

    private void ApplyCurrentWindowsTheme()
    {
        if (Application.Current is null)
        {
            return;
        }

        Application.Current.Dispatcher.Invoke(ApplyTheme);
    }

    private void ApplyTheme()
    {
        _lightChrome = ResolveLightChrome();

        if (Application.Current is null)
        {
            return; // No Application yet (unit tests): the scheme is remembered and applied on Start.
        }

        var targetUri = ResolvePaletteSource(SelectedOption.Mode, IsWindowsAppsLightTheme());
        var dictionaries = Application.Current.Resources.MergedDictionaries;

        var current = dictionaries.Count > 0 ? dictionaries[0] : null;
        if (current?.Source?.OriginalString != targetUri)
        {
            dictionaries[0] = new ResourceDictionary { Source = new Uri(targetUri, UriKind.Relative) };
        }

        foreach (Window window in Application.Current.Windows)
        {
            ApplyTitleBar(window);
        }
    }

    /// <summary>Whether the native title bar should keep the system's light caption. Only the two
    /// light schemes qualify - everything else is dark in practice even when its name doesn't say so
    /// (Slate, the navy USA Pool League, the monochrome BCA and the black Nineball Tour all need the
    /// custom caption; the white TAP League pages take the system's).</summary>
    private bool ResolveLightChrome() => SelectedOption.Mode switch
    {
        ThemeMode.Light or ThemeMode.Apa or ThemeMode.Tap => true,
        ThemeMode.System => IsWindowsAppsLightTheme(),
        _ => false,
    };

    private static bool IsWindowsAppsLightTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath);
        var value = key?.GetValue("AppsUseLightTheme");
        return value is int intValue ? intValue != 0 : true;
    }

    private static string DefaultPreferencesPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PoolTournamentManager",
        PreferencesFileName);

    private ThemeMode? LoadPreferredMode()
    {
        try
        {
            if (!File.Exists(_preferencesPath))
            {
                return null;
            }

            var text = File.ReadAllText(_preferencesPath).Trim();
            return Enum.TryParse<ThemeMode>(text, ignoreCase: true, out var mode) && Enum.IsDefined(mode)
                ? mode
                : null;
        }
        catch
        {
            // A missing, locked or garbled preferences file must never block startup - fall back to
            // following Windows.
            return null;
        }
    }

    private void SavePreferredMode(ThemeMode mode)
    {
        if (_suppressPersist)
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(_preferencesPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_preferencesPath, mode.ToString());
        }
        catch
        {
            // Remembering the scheme is a convenience; failing to write it must not surface to the
            // operator or interrupt the repaint.
        }
    }
}
