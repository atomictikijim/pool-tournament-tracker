namespace PoolTournamentManager.Core.Entities;

public class TournamentEntrant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TournamentId { get; set; }
    public Guid? PlayerId { get; set; }
    public Player? Player { get; set; }
    public Guid? TeamId { get; set; }
    public Team? Team { get; set; }
    public int? SeedNumber { get; set; }
    public bool IsEliminated { get; set; }

    /// <summary>
    /// True when the entrant has pulled out (or never showed). Their unfinished matches are recorded
    /// as forfeits to the opponent (see EntrantWithdrawalService), and every list that shows the field
    /// marks them so the placement list doesn't read as though they were beaten on a table.
    /// </summary>
    public bool IsWithdrawn { get; set; }

    /// <summary>
    /// The entry fee actually collected from this entrant, in the tournament's currency. 0 means
    /// nothing has been taken yet; the roster's Paid tick writes the tournament's full fee here.
    /// The prize pool is still budgeted from the published fee times the field (see
    /// PrizePayoutService.TotalEntryFees), so a comped or unpaid entrant shows up as an outstanding
    /// amount rather than silently shrinking the advertised prizes.
    /// </summary>
    public decimal EntryFeePaid { get; set; }

    /// <summary>
    /// The prize money recorded as handed to this entrant, in the tournament's currency. 0 means
    /// nothing has been paid out yet. The place it was paid for is read from the finishing order (see
    /// PrizePayoutService), so a corrected result never invents a payment that was not made.
    /// </summary>
    public decimal PrizePaid { get; set; }

    /// <summary>When the prize was recorded as paid (UTC). Null while nothing has been paid.</summary>
    public DateTime? PrizePaidAtUtc { get; set; }

    /// <summary>
    /// When the recorded prize payment was taken back (UTC). Null while the record stands. The amount
    /// and the date stay on the entrant, so taking a tick back never erases the fact that money
    /// changed hands - it only says the record was withdrawn.
    /// </summary>
    public DateTime? PrizePaidClearedAtUtc { get; set; }

    /// <summary>
    /// True while the recorded prize payment stands: money is on the entrant and nobody has taken the
    /// record back. This is what the board's "(paid)" note and the money window's tick read.
    /// </summary>
    public bool IsPrizePaid => PrizePaid > 0m && PrizePaidClearedAtUtc is null;

    /// <summary>Double elimination only: true when this entrant is currently on the waitlist rather
    /// than in the playing bracket. The bracket always runs at a power of two, so any entrants above
    /// the largest power of two that fits sit here (the lowest seeds) until enough more join to reach
    /// the next power of two, at which point the whole field is admitted. Recomputed on every bracket
    /// regeneration (see BracketGenerationService.GenerateDoubleElimination); always false for other
    /// formats, which never waitlist.</summary>
    public bool IsWaitlisted { get; set; }

    /// <summary>Chip tournaments only: the chips this entrant was given at the start, snapshotted
    /// when the tournament was created/edited (see ChipGameDetail / ChipGameService). Null for
    /// non-chip formats and for chip tournaments created before per-player chips existed, in which
    /// case the flat ChipGameDetail.StartingChips applies.</summary>
    public int? StartingChips { get; set; }

    /// <summary>Chip tournaments only: the tournament director's running adjustment to this
    /// entrant's chip count while the tournament is in progress (a penalty is negative, a bought
    /// chip is positive). Folded into the entrant's chip total on top of <see cref="StartingChips"/>
    /// minus game losses. 0 = no adjustment.</summary>
    public int ChipAdjustment { get; set; }

    public string DisplayName => Player?.FullName ?? Team?.Name ?? "TBD";
}
