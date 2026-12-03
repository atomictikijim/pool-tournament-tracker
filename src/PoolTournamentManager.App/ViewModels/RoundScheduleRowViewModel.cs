using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// One row of the official round schedule for the APA team format: a printed stage and the time the
/// APA publishes it starts, typed as any local date and time ("3/14 9:00 AM"). Both the operators'
/// bracket view and the Display window read from the same entries - the start is per round, never per
/// match - so a match that has not started when the round's normal time limit expires is played under
/// sudden death (see RoundScheduleService).
/// </summary>
public partial class RoundScheduleRowViewModel : ObservableObject
{
    public RoundStage Stage { get; }

    public string Title => Stage.Title;
    public BracketSide Side => Stage.Side;
    public int RoundNumber => Stage.RoundNumber;

    /// <summary>
    /// The published start, as typed. Accepted in any format the current culture parses
    /// (<see cref="TryGetStartsAt"/>), so the sheet and the window show the wall-clock time the
    /// director means rather than a UTC instant.
    /// </summary>
    [ObservableProperty]
    private string _startText = string.Empty;

    public bool HasStartText => !string.IsNullOrWhiteSpace(StartText);

    partial void OnStartTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasStartText));
        OnPropertyChanged(nameof(SuddenDeathDisplay));
    }

    private int? _suddenDeathMinutes;

    /// <summary>The tournament's normal time limit, pushed in by the settings form so the row can show
    /// its sudden-death time live as the director types a start.</summary>
    public int? SuddenDeathMinutes
    {
        get => _suddenDeathMinutes;
        set
        {
            if (SetProperty(ref _suddenDeathMinutes, value))
            {
                OnPropertyChanged(nameof(SuddenDeathDisplay));
            }
        }
    }

    /// <summary>
    /// The published start formats the row accepts: a date and a clock time, with or without a year
    /// (a start typed without one means the current year). Deliberately explicit rather than
    /// <see cref="DateTime.TryParse(string, out DateTime)"/>, which rejects the sheet's own "3/14
    /// 9:00 AM" form outright - see NOTES.md.
    /// </summary>
    private static readonly string[] StartFormats =
    {
        "M/d/yyyy h:mm tt", "M/d/yyyy H:mm", "M/d/yyyy h:mm",
        "M/d h:mm tt", "M/d H:mm", "M/d h:mm",
        "yyyy-MM-dd HH:mm", "yyyy-MM-dd h:mm tt"
    };

    public bool TryGetStartsAt(out DateTime startsAt) => TryParseStart(StartText, out startsAt);

    /// <summary>The same accepted formats, for a start typed somewhere other than this settings row -
    /// the Tournament tab's live-round editor publishes a start mid-tournament.</summary>
    public static bool TryParseStart(string? text, out DateTime startsAt)
    {
        text = (text ?? string.Empty).Trim();
        return DateTime.TryParseExact(text, StartFormats, CultureInfo.CurrentCulture, DateTimeStyles.None, out startsAt)
            || DateTime.TryParseExact(text, StartFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out startsAt);
    }

    /// <summary>The live preview of the round's APA sudden-death time: start plus the normal time
    /// limit. "—" while the row has no parsable start or sudden death is off.</summary>
    public string SuddenDeathDisplay =>
        TryGetStartsAt(out var startsAt) && RoundScheduleService.SuddenDeathAt(startsAt, SuddenDeathMinutes) is { } suddenDeath
            ? suddenDeath.ToString("M/d h:mm tt")
            : "—";

    public RoundScheduleRowViewModel(RoundStage stage)
    {
        Stage = stage;
    }
}
