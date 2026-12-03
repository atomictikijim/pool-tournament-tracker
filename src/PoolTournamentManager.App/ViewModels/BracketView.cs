namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// Which part of a bracket is on screen. A double-elimination board runs two bands - the winners side
/// and, below it, the losers side - and each is worth reading on its own once the field gets big; a
/// single-elimination board has only the one band, so it offers the whole bracket and nothing else.
/// </summary>
public enum BracketView
{
    All,
    Winners,
    Losers
}

/// <summary>
/// One entry in the bracket view picker. The lists are static because both windows offer the same
/// choices, and equality is by value, so a picker re-bound after a rebuild keeps its selection (the
/// option object it holds and the one in the new list are equal even though they are not the same
/// instance).
/// </summary>
public sealed record BracketViewOption(BracketView View, string Label)
{
    /// <summary>The picker for a one-band board - single elimination, Modified Single Elimination's
    /// bracket, or a round-robin schedule, where the whole board already is the winners side.</summary>
    public static IReadOnlyList<BracketViewOption> SingleBand { get; } = new[]
    {
        new BracketViewOption(BracketView.All, "Whole bracket")
    };

    /// <summary>The picker for a two-band board: the whole bracket, the winners side or the losers
    /// side. A band view is that band alone; the Grand Final, where the two meet, is in the whole
    /// bracket view.</summary>
    public static IReadOnlyList<BracketViewOption> TwoBands { get; } = new[]
    {
        new BracketViewOption(BracketView.All, "Whole bracket"),
        new BracketViewOption(BracketView.Winners, "Winners bracket"),
        new BracketViewOption(BracketView.Losers, "Losers bracket")
    };
}
