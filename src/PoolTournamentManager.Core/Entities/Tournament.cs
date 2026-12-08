using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Entities;

public class Tournament
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>When the tournament was created (UTC). The picker lists newest first, so this - not
    /// the random <see cref="Id"/> GUID - is what orders the list (see
    /// TournamentRepository.GetAllAsync).</summary>
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// The day the event is actually played - what a printed result sheet or round sheet has to say,
    /// since <see cref="CreatedAtUtc"/> is when the tournament was set up (often a week earlier).
    /// Null for tournaments created before this was recorded; exports then fall back to the creation
    /// date and say so.
    /// </summary>
    public DateOnly? EventDate { get; set; }

    public required string Name { get; set; }
    public GameType GameType { get; set; }
    public TournamentFormat Format { get; set; }
    public TournamentStatus Status { get; set; } = TournamentStatus.NotStarted;

    /// <summary>
    /// True once the director has archived this tournament instead of deleting it: everything it owns
    /// - bracket, matches, tables, entrants and results - stays exactly where it is, but the
    /// tournament is hidden from the working list until it is restored. Archiving is a flag on the
    /// row, not a move or a copy, so restoring is instantaneous and cannot lose a result.
    /// </summary>
    public bool IsArchived { get; set; }

    /// <summary>When it was archived (UTC), so an archived event can be told how long it has been put
    /// away. Null while the tournament is not archived.</summary>
    public DateTime? ArchivedAtUtc { get; set; }

    /// <summary>
    /// True once the director has locked this finished tournament: its results and its record are
    /// read-only until the lock is explicitly removed. Locking is a flag on the row, not a copy or a
    /// move, and archiving is separate - an archived event can be locked or not, exactly as it was.
    /// </summary>
    public bool IsLocked { get; set; }

    /// <summary>When it was locked (UTC). Null while the tournament is not locked.</summary>
    public DateTime? LockedAtUtc { get; set; }

    /// <summary>The status as the tournament list shows it - "Completed · Locked" once locked.</summary>
    public string StatusLabel => IsLocked ? $"{Status}  ·  Locked" : Status.ToString();
    public RatingSystem? SeedingRatingSystem { get; set; }
    public bool UsesTeams { get; set; }

    /// <summary>Per-entrant entry fee. Not used by Ring Game, which has its own buy-in.</summary>
    public decimal EntryFee { get; set; }

    /// <summary>Percentage of total entry fees kept by the tournament host, taken off the top
    /// before the remaining prize pool is split across <see cref="PrizePlaces"/>.</summary>
    public decimal HostFeePercentage { get; set; }

    public List<TournamentEntrant> Entrants { get; set; } = new();
    public List<Table> Tables { get; set; } = new();
    public List<Match> Matches { get; set; } = new();
    public List<TournamentPrizePlace> PrizePlaces { get; set; } = new();

    /// <summary>
    /// Official start time for each published round, for the APA team format that schedules by
    /// round rather than by individual match (Modified Single Elimination). Empty for every other
    /// format, which has no round-level start to publish.
    /// </summary>
    public List<RoundScheduleEntry> RoundSchedule { get; set; } = new();

    /// <summary>
    /// The normal time limit for a round, in minutes: how long a round's matches may run before the
    /// round's sudden-death time (see RoundScheduleService). Null turns the sudden-death deadline
    /// off. The APA's defaults are 225 minutes (3 h 45 m) for 8-Ball and 180 (3 h) for 9-Ball, and a
    /// Tournament Director may publish a different limit for the event.
    /// </summary>
    public int? SuddenDeathMinutes { get; set; }
    public BracketDetail? Bracket { get; set; }
    public RingGameDetail? RingGame { get; set; }
    public ChipGameDetail? ChipGame { get; set; }
}
