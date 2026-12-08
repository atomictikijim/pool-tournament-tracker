using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// What a withdrawal did to the board: the entrant, every match recorded as a forfeit, and the
/// matches/nodes a bracket created or discarded as a result (so the caller can persist them).
/// </summary>
public sealed class WithdrawalOutcome
{
    /// <summary>The entrant the sweep was started for; null when it swept every withdrawn entrant.</summary>
    public TournamentEntrant? Entrant { get; init; }

    public List<Match> Forfeited { get; } = new();
    public List<Match> NewMatches { get; } = new();
    public List<Match> RemovedMatches { get; } = new();
    public List<BracketNode> NewNodes { get; } = new();
    public List<BracketNode> RemovedNodes { get; } = new();

    public bool ChangedAnything => Forfeited.Count > 0 || RemovedMatches.Count > 0;
}

/// <summary>
/// Turns "this entrant has pulled out" into results. A withdrawal is not a deletion: the entrant keeps
/// their place in the field (and their entry fee), and every match they had left to play is recorded as
/// a forfeit to the opponent, so the bracket advances, the round robin fills in and the standings and
/// placement list stay honest.
///
/// A withdrawal can free more than one match: forfeiting a winners-bracket match drops the withdrawn
/// entrant into the losers bracket, which is a second match they cannot play. The sweep therefore keeps
/// going until no unfinished match holds a withdrawn entrant. It is also run after every recorded
/// result, because an opponents' later result can materialize a match with a withdrawn entrant in it.
/// </summary>
public static class EntrantWithdrawalService
{
    // A field can't produce more matches than this many forfeits (32 entrants at most in this app),
    // so hitting the cap means something is wrong and the sweep should stop rather than loop.
    private const int MaxForfeitsPerSweep = 64;

    /// <summary>
    /// Marks the entrant withdrawn and forfeits every match they still had to play. Rejects a
    /// completed tournament: its results decide prizes and placements, so it is reopened first.
    /// </summary>
    public static WithdrawalOutcome Withdraw(
        Tournament tournament, Guid entrantId, BracketGenerationService bracketService)
    {
        var entrant = tournament.Entrants.FirstOrDefault(e => e.Id == entrantId)
            ?? throw new InvalidOperationException("That entrant is not in this tournament.");

        if (tournament.Status == TournamentStatus.Completed)
        {
            throw new InvalidOperationException(
                "This tournament is complete. Reopen the deciding match before withdrawing an entrant.");
        }

        entrant.IsWithdrawn = true;
        return Sweep(tournament, bracketService, entrant);
    }

    /// <summary>
    /// Puts a withdrawn entrant back in the field. Matches already recorded as forfeits stay recorded;
    /// reopening one (the box's Reopen) is what puts it back on a table.
    /// </summary>
    public static WithdrawalOutcome Reinstate(Tournament tournament, Guid entrantId)
    {
        var entrant = tournament.Entrants.FirstOrDefault(e => e.Id == entrantId)
            ?? throw new InvalidOperationException("That entrant is not in this tournament.");

        entrant.IsWithdrawn = false;
        return new WithdrawalOutcome { Entrant = entrant };
    }

    /// <summary>
    /// Forfeits every unfinished match that holds a withdrawn entrant, across the whole tournament.
    /// Safe to call after any result: it changes nothing when no withdrawn entrant has a match left.
    /// </summary>
    public static WithdrawalOutcome ForfeitOutstanding(Tournament tournament, BracketGenerationService bracketService) =>
        Sweep(tournament, bracketService, subject: null);

    private static WithdrawalOutcome Sweep(
        Tournament tournament, BracketGenerationService bracketService, TournamentEntrant? subject)
    {
        var outcome = new WithdrawalOutcome { Entrant = subject };
        var withdrawnIds = tournament.Entrants
            .Where(e => e.IsWithdrawn)
            .Select(e => e.Id)
            .ToHashSet();
        if (withdrawnIds.Count == 0)
        {
            return outcome;
        }

        for (var i = 0; i < MaxForfeitsPerSweep; i++)
        {
            var pending = tournament.Matches.FirstOrDefault(m =>
                m.Status != MatchStatus.Completed
                && m.Player2EntrantId is not null
                && (withdrawnIds.Contains(m.Player1EntrantId) || withdrawnIds.Contains(m.Player2EntrantId.Value)));
            if (pending is null)
            {
                break;
            }

            var player1Out = withdrawnIds.Contains(pending.Player1EntrantId);
            var player2Out = withdrawnIds.Contains(pending.Player2EntrantId!.Value);

            // The side still in the field takes it. When both have withdrawn nobody can play it, so it
            // is settled to player 1 and the remaining side is out at its next match.
            var winner = player1Out && !player2Out
                ? pending.Player2EntrantId.Value
                : pending.Player1EntrantId;

            var result = pending.BracketNodeId is not null
                ? bracketService.ApplyForfeit(tournament, pending, winner)
                : CompleteUnplayedMatch(pending, winner);

            outcome.Forfeited.Add(pending);
            outcome.NewMatches.AddRange(result.NewMatches);
            outcome.RemovedMatches.AddRange(result.RemovedMatches);
            outcome.NewNodes.AddRange(result.NewNodes);
            outcome.RemovedNodes.AddRange(result.RemovedNodes);
        }

        // Round robin has no bracket to advance, so a field that can no longer play every match only
        // finishes when the last one is settled here.
        if (tournament.Format == TournamentFormat.RoundRobin
            && tournament.Status != TournamentStatus.Completed
            && tournament.Matches.Count > 0
            && tournament.Matches.All(m => m.Status == MatchStatus.Completed))
        {
            tournament.Status = TournamentStatus.Completed;
        }

        return outcome;
    }

    /// <summary>
    /// A round-robin walkover: a winner and no scores, exactly like a bracket forfeit. Standings count
    /// the win and the loss but add no games, which is what an unplayed match contributes.
    /// </summary>
    private static MatchRecordResult CompleteUnplayedMatch(Match match, Guid winnerEntrantId)
    {
        match.Player1Score = null;
        match.Player2Score = null;
        match.WinnerEntrantId = winnerEntrantId;
        match.Status = MatchStatus.Completed;
        match.IsForfeit = true;
        match.FinishedAtUtc = DateTime.UtcNow;
        return new MatchRecordResult();
    }
}
