using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// State of the Merge players window: pick the row to keep and the row to merge away. It only builds
/// the words the window shows; the database work stays in the repository through
/// <see cref="MainWindowViewModel.MergePlayersAsync"/>. Two entries for one person in the same event
/// would be that person playing themselves, so such an event is reported, not changed.
/// </summary>
public sealed partial class PlayerMergeViewModel : ObservableObject
{
    public PlayerMergeViewModel(IReadOnlyList<Player> players, Player? suggestedDuplicate = null)
    {
        Players = players;
        DuplicatePlayer = suggestedDuplicate is null
            ? null
            : players.FirstOrDefault(p => p.Id == suggestedDuplicate.Id);
    }

    /// <summary>The roster the window picks from, in the grid's own order.</summary>
    public IReadOnlyList<Player> Players { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMerge))]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private Player? _keepPlayer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMerge))]
    [NotifyPropertyChangedFor(nameof(Summary))]
    private Player? _duplicatePlayer;

    public bool CanMerge =>
        KeepPlayer is not null && DuplicatePlayer is not null && KeepPlayer.Id != DuplicatePlayer.Id;

    /// <summary>Plain words for what the button will do, including what does not change.</summary>
    public string Summary
    {
        get
        {
            if (KeepPlayer is null || DuplicatePlayer is null)
            {
                return "Pick the row to keep and the row to merge away.";
            }

            if (KeepPlayer.Id == DuplicatePlayer.Id)
            {
                return "Pick two different rows.";
            }

            return $"Every tournament entry of \"{DuplicatePlayer.FullName}\" moves to "
                + $"\"{KeepPlayer.FullName}\". Scores, tables and results stay as they are. "
                + $"The \"{DuplicatePlayer.FullName}\" row is then deleted, and a blank rating on "
                + "the kept row is filled from it.";
        }
    }
}
