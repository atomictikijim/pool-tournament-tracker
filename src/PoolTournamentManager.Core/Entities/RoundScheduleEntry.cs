using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Entities;

/// <summary>
/// An official start time published for one whole round of an APA team tournament, rather than for
/// each individual match. The APA schedules the event by round: every grouping (pod) plays its
/// winners round 1 at the same published time, then the round-1 losers' round, and so on, which is
/// what makes a single sudden-death deadline per round meaningful - the whole round started
/// together, so the whole round's normal time limit runs out together (see
/// <see cref="Services.RoundScheduleService"/>). This is the printed stage, identified by the
/// bracket side and round number the board already uses, so a row survives a bracket regeneration
/// as long as the field keeps the same shape.
/// </summary>
public class RoundScheduleEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TournamentId { get; set; }

    /// <summary>Which side of the printed board this stage is on (winners, losers, or the final
    /// stages), together with <see cref="RoundNumber"/> identifying the stage.</summary>
    public BracketSide Side { get; set; }

    public int RoundNumber { get; set; }

    /// <summary>
    /// The official start, as a local wall-clock time - this is what the tournament sheet and the
    /// players' clocks show. Not stored as UTC: a published start is a time of day on the day of
    /// the event, not an instant that should shift with the machine's time zone.
    /// </summary>
    public DateTime StartsAtLocal { get; set; }
}
