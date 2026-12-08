using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.Core.Entities;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// The live round as one working sheet: every unfinished match in it, in match-number order, with
/// the table it is on or may be given, plus a strip of every table and whether it is free, picked
/// for a match still to start, or being played on. This is the round-level view the board is not -
/// on the board a round's matches sit in a column (or across a whole canvas), so assigning tables to
/// a whole round and starting the ones that are ready means hunting for boxes in match order.
///
/// Only the matches still to play are listed, since a finished match has nothing left to assign or
/// start; the numbers stay each match's own, so finishing one never renumbers the rest.
/// </summary>
public sealed class RoundTableSheetViewModel : ObservableObject
{
    public RoundTableSheetViewModel(
        string title,
        IReadOnlyList<RoundTableRowViewModel> matches,
        IReadOnlyList<RoundTableChipViewModel> tables)
    {
        Title = title;
        Matches = matches;
        Tables = new ObservableCollection<RoundTableChipViewModel>(tables);
        Summary = RoundTableSheetBuilder.Summarize(matches, tables);
    }

    /// <summary>The printed round's own title ("Tournament Start", "Round 2"), so the sheet says
    /// which round the director is assigning tables for.</summary>
    public string Title { get; }

    /// <summary>"3 to play · 1 on a table · 2 tables free" - the round and the room in one line.</summary>
    public string Summary { get; private set; }

    /// <summary>The round's unfinished matches, in the order the round prints them.</summary>
    public IReadOnlyList<RoundTableRowViewModel> Matches { get; }

    /// <summary>Every table, free or held. Replaced in place on a pick or a start, so the sheet's
    /// rows (and an open picker in one of them) are never torn down by a chip refresh.</summary>
    public ObservableCollection<RoundTableChipViewModel> Tables { get; }

    /// <summary>Re-reads the table strip. Called when a pick changes which unfinished match holds a
    /// table: the rows already follow their own match, so only the strip and the summary go stale.</summary>
    public void UpdateTables(Tournament tournament)
    {
        var chips = RoundTableSheetBuilder.BuildChips(tournament);
        Tables.Clear();
        foreach (var chip in chips)
        {
            Tables.Add(chip);
        }

        Summary = RoundTableSheetBuilder.Summarize(Matches, chips);
        OnPropertyChanged(nameof(Summary));
    }
}

/// <summary>One match on the round table sheet: its number, who plays, and either the table picker
/// and Start button (still to play) or the table and clock (already on a table).</summary>
public sealed class RoundTableRowViewModel : ObservableObject
{
    public RoundTableRowViewModel(MatchRowViewModel match, int number)
    {
        Match = match;
        Number = number;

        // The board's own second-hand Tick refreshes ElapsedLabel on this same row, and a table pick
        // or move refreshes TableLabel - the sheet's one line is made of both.
        match.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(MatchRowViewModel.ElapsedLabel) or nameof(MatchRowViewModel.TableLabel))
            {
                OnPropertyChanged(nameof(TableAndClock));
            }
        };
    }

    /// <summary>The bracket row this sheet row works through - the same instance the board shows, so
    /// a pick here lands on the board's box too, and the picker's table list is the one rule.</summary>
    public MatchRowViewModel Match { get; }

    /// <summary>The match's own number in the round, in match order: its APA printed number on a
    /// modified board, otherwise its position in the round (1, 2, 3...).</summary>
    public int Number { get; }

    public string NumberLabel => $"M{Number}";

    public string Description => $"{Match.Player1Name} vs {Match.Player2Name}";

    public bool IsStartable => Match.IsStartable;

    public bool IsInProgress => Match.IsInProgress;

    /// <summary>"Table 2 · 07:12" for a match on a table; a reopened match reads its recorded
    /// duration instead of a running clock, as its own box does.</summary>
    public string TableAndClock => IsInProgress
        ? $"{Match.TableLabel ?? "no table"}  ·  {Match.ElapsedLabel}"
        : string.Empty;
}

/// <summary>One table in the sheet's strip, with what it is doing right now.</summary>
public sealed class RoundTableChipViewModel
{
    public RoundTableChipViewModel(string label, string detail, bool isLive, bool isPicked)
    {
        Label = label;
        Detail = detail;
        IsLive = isLive;
        IsPicked = isPicked;
    }

    public string Label { get; }

    /// <summary>"free", "Ann Lee vs Ben Baker · live", or "... · picked".</summary>
    public string Detail { get; }

    /// <summary>True while a match is being played on the table.</summary>
    public bool IsLive { get; }

    /// <summary>True while a match still to start has the table picked.</summary>
    public bool IsPicked { get; }
}
