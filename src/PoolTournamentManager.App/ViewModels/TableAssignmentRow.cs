using PoolTournamentManager.Core.Entities;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>One table's card in the Display window's "Now Playing" board: the table, and the match
/// currently assigned to it (if any) so its number and players can be shown together.</summary>
public record TableAssignmentRow(Table Table, MatchRowViewModel? CurrentMatch)
{
    public int? MatchNumber => CurrentMatch?.ApaMatchNumber;

    /// <summary>The number to call this match by ("Match 12"); empty when the table is free or the
    /// format has no numbered board - see BracketGenerationService.ApaMatchNumber.</summary>
    public string MatchNumberText => MatchNumber is { } number ? $"Match {number}" : string.Empty;

    public bool HasMatchNumber => MatchNumber is not null;

    public string StatusText => CurrentMatch is null
        ? "Open"
        : $"{CurrentMatch.Player1Name} vs {CurrentMatch.Player2Name}";
}
