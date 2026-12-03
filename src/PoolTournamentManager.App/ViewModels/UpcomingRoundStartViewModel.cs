using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// One printed round still ahead of the live one, as edited on the Tournament tab: the stage's name,
/// its published start as typed, and whatever the last attempt to save it had to say. Saving goes
/// through the tab's own command (<see cref="TournamentViewModel.SaveUpcomingRoundStartCommand"/>),
/// which writes the start onto this stage's schedule entry so the round already knows its start when
/// it becomes live.
/// </summary>
public partial class UpcomingRoundStartViewModel : ObservableObject
{
    public RoundStage Stage { get; }

    /// <summary>Saves this row. It lives on the row rather than on the tab, so the row's own button
    /// and Enter key bind straight to it instead of reaching up the visual tree for the tab's view
    /// model - a lookup that fails silently, leaving a Save button that looks normal and does
    /// nothing.</summary>
    public IAsyncRelayCommand SaveCommand { get; }

    public string Title => Stage.Title;

    /// <summary>The published start as typed, e.g. "3/14 9:00 AM"; blank when the round has none.</summary>
    [ObservableProperty]
    private string _startText = string.Empty;

    /// <summary>"...is not a valid date/time" while the typed start cannot be parsed, empty otherwise.</summary>
    [ObservableProperty]
    private string _error = string.Empty;

    /// <summary>The start as last shown or saved, so a board rebuild refreshes the box without
    /// overwriting a start the director is part-way through typing.</summary>
    public string Loaded { get; set; } = string.Empty;

    public UpcomingRoundStartViewModel(
        RoundStage stage, string publishedText, Func<UpcomingRoundStartViewModel, Task> save)
    {
        Stage = stage;
        StartText = publishedText;
        Loaded = publishedText;
        SaveCommand = new AsyncRelayCommand(() => save(this));
    }
}
