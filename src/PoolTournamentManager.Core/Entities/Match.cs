using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Entities;

public class Match
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TournamentId { get; set; }
    public Guid? BracketNodeId { get; set; }
    public Guid? TableId { get; set; }

    /// <summary>Round-robin round number this match belongs to. Unused by bracket formats, which
    /// track round via BracketNode.RoundNumber instead.</summary>
    public int? RoundNumber { get; set; }

    public Guid Player1EntrantId { get; set; }
    public Guid? Player2EntrantId { get; set; }
    public int? Player1Score { get; set; }
    public int? Player2Score { get; set; }
    public Guid? WinnerEntrantId { get; set; }
    public MatchStatus Status { get; set; } = MatchStatus.Scheduled;

    /// <summary>
    /// True when this match was decided without being played - the entrant withdrew or didn't show,
    /// so their opponent was given the win (see EntrantWithdrawalService). A forfeit is a real
    /// result: the winner advances through the bracket exactly as a played win does, but no scores
    /// are recorded, and the box says so instead of showing a "Finished in ..." time.
    /// </summary>
    public bool IsForfeit { get; set; }

    public DateTime? StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }

    /// <summary>
    /// How many times this match's result has been reopened to correct it. Reopening keeps the scores
    /// and timestamps, so after a correction the match looks like any other finished match - this is
    /// the only lasting record that its result was ever in question. It is what the per-table history
    /// counts as a dispute (see TableHistoryService).
    /// </summary>
    public int ReopenCount { get; set; }

    public TournamentEntrant? Player1Entrant { get; set; }
    public TournamentEntrant? Player2Entrant { get; set; }
    public Table? Table { get; set; }

    public bool IsBye => Player2EntrantId is null;
}
