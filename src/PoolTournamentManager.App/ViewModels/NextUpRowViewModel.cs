namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// One match on the bracket Display's "Next Up" list: who plays, which round it belongs to, and the
/// table it has been picked for (or that none is picked yet). These are the matches that are actually
/// ready to start - both players known, nothing played - in the order the board plays them, so the room
/// knows who to call next instead of reading the whole bracket.
/// </summary>
public sealed class NextUpRowViewModel
{
    public NextUpRowViewModel(int? number, string roundTitle, string description, string? tableLabel)
    {
        Number = number;
        RoundTitle = roundTitle;
        Description = description;
        TableLabel = tableLabel;
    }

    /// <summary>The printed APA match number on a numbered board; null for the formats that have no
    /// global numbering, where the list keeps the board's own order.</summary>
    public int? Number { get; }

    public bool HasNumber => Number is not null;

    /// <summary>"M12" on a numbered board, otherwise empty (and hidden by the view).</summary>
    public string NumberLabel => Number is { } number ? $"M{number}" : string.Empty;

    /// <summary>The round it belongs to ("Semifinals", "Losers Round 2"), so the call can say where
    /// the match sits as well as who is in it.</summary>
    public string RoundTitle { get; }

    /// <summary>"Alice Anderson vs Ben Baker".</summary>
    public string Description { get; }

    /// <summary>The picked table's label, or null while none is picked.</summary>
    public string? TableLabel { get; }

    /// <summary>"Table 3" once a table is picked for it, otherwise "table to pick" - a match can be
    /// ready to call before a table has been given to it.</summary>
    public string TableText => TableLabel is null ? "table to pick" : TableLabel;

    /// <summary>"Semifinals  ·  Table 3" - the second line of the card.</summary>
    public string Detail => $"{RoundTitle}  ·  {TableText}";
}
