using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>Where a published round sits relative to its official sudden-death time.</summary>
public enum RoundTimeStatus
{
    /// <summary>No official start has been published for this round.</summary>
    NotScheduled,

    /// <summary>The round has started (or is due to) and is still inside its normal time limit.</summary>
    WithinTimeLimit,

    /// <summary>The round's normal time limit is up: APA sudden death applies to any of its matches
    /// still on a table.</summary>
    SuddenDeath
}

/// <summary>One published stage of a printed board - e.g. modified single elimination's "Tournament
/// Start" or "Losers Round 1".</summary>
public sealed record RoundStage(BracketSide Side, int RoundNumber, string Title);

/// <summary>
/// APA team-tournament timing, reduced to the part a tournament manager can actually enforce: a
/// round is a single scheduled stage (not an individual match), so it has one official start time
/// and one normal time limit, and the moment that limit expires is the round's sudden-death time.
///
/// The APA's published limits are on the <em>team match</em> (five individual matches):
/// 8-Ball goes to sudden death 3 hours 45 minutes in, 9-Ball 3 hours in, and the Tournament Director
/// may publish a different time for the event. From the sudden-death mark, whoever has not started
/// their next individual match by then plays it under the APA's sudden-death rules - for 8-Ball a
/// rack worth two team points (then a one-point rack if that did not decide the team match), for
/// 9-Ball every point earned doubled. Those are scoring rules applied at the table; what this
/// service publishes is the deadline itself, so the director and the Display board agree on it.
/// </summary>
public static class RoundScheduleService
{
    /// <summary>APA 8-Ball team-match sudden-death mark: 3 hours 45 minutes after the match starts.</summary>
    public const int EightBallSuddenDeathMinutes = 225;

    /// <summary>APA 9-Ball team-match sudden-death mark: 3 hours after the match starts.</summary>
    public const int NineBallSuddenDeathMinutes = 180;

    /// <summary>
    /// The APA's default normal time limit for the game, used to prefill a new tournament's sudden
    /// death setting. 10-Ball has no published APA sudden-death limit, so it returns null and the
    /// director supplies their own (or leaves sudden death off).
    /// </summary>
    public static int? ApaDefaultSuddenDeathMinutes(GameType gameType) => gameType switch
    {
        GameType.EightBall => EightBallSuddenDeathMinutes,
        GameType.NineBall => NineBallSuddenDeathMinutes,
        _ => null
    };

    /// <summary>The APA rule in one sentence, shown next to the timing fields so the director knows
    /// what the deadline means for the game they picked.</summary>
    public static string ApaGuideline(GameType gameType) => gameType switch
    {
        GameType.EightBall =>
            "APA 8-Ball: sudden death at 3 h 45 m into the match. From then, each remaining individual "
            + "match starts with a rack worth two team points (then a one-point rack if that did not decide it).",
        GameType.NineBall =>
            "APA 9-Ball: sudden death at 3 h into the match. From then, every point earned is doubled "
            + "(each ball two points, the 9-ball four).",
        _ =>
            "The APA publishes sudden-death limits for 8-Ball (3 h 45 m) and 9-Ball (3 h); set your own "
            + "normal time limit for this game, or leave it blank to turn sudden death off."
    };

    /// <summary>
    /// The printed stages of an APA modified single elimination board, in the order the sheet runs
    /// them - the same order and names the bracket view uses: round 1, the round-1 losers' round,
    /// winners round 2, the crossed drops, the Final Four and the pod's Bracket Final. Each pod runs
    /// this same six-stage ladder regardless of whether it holds 6, 7 or 8 entrants, so the schedule
    /// is known before any bracket exists.
    /// </summary>
    public static IReadOnlyList<RoundStage> ModifiedSingleEliminationStages { get; } = new[]
    {
        new RoundStage(BracketSide.Winners, 1, "Tournament Start"),
        new RoundStage(BracketSide.Losers, 1, "Losers Round 1"),
        new RoundStage(BracketSide.Winners, 2, "Winners Round 2"),
        new RoundStage(BracketSide.Losers, 2, "Losers Round 2"),
        new RoundStage(BracketSide.Final, 1, "Final Four"),
        new RoundStage(BracketSide.Final, 2, "Bracket Final")
    };

    /// <summary>The stages a tournament format publishes round times for. Only Modified Single
    /// Elimination is run to the APA's printed round schedule; every other format is match-driven
    /// and has no round-level official start.</summary>
    public static IReadOnlyList<RoundStage> StagesFor(TournamentFormat format) =>
        format == TournamentFormat.ModifiedSingleElimination
            ? ModifiedSingleEliminationStages
            : Array.Empty<RoundStage>();

    /// <summary>The round's sudden-death time: its official start plus the normal time limit. Null
    /// when the round has no published start, or sudden death is off (no positive limit).</summary>
    public static DateTime? SuddenDeathAt(DateTime? startsAtLocal, int? suddenDeathMinutes) =>
        startsAtLocal is { } start && suddenDeathMinutes is > 0
            ? start.AddMinutes(suddenDeathMinutes.Value)
            : null;

    /// <summary>
    /// Where the round stands at <paramref name="nowLocal"/>. A round is in sudden death from its
    /// sudden-death time onwards - the deadline is inclusive, because the APA mark is the moment
    /// the next rack must be struck by.
    /// </summary>
    public static RoundTimeStatus StatusAt(DateTime? startsAtLocal, int? suddenDeathMinutes, DateTime nowLocal)
    {
        if (startsAtLocal is null)
        {
            return RoundTimeStatus.NotScheduled;
        }

        return SuddenDeathAt(startsAtLocal, suddenDeathMinutes) is { } suddenDeath && nowLocal >= suddenDeath
            ? RoundTimeStatus.SuddenDeath
            : RoundTimeStatus.WithinTimeLimit;
    }

    /// <summary>The published start for one stage, or null when the director hasn't set one.</summary>
    public static RoundScheduleEntry? FindFor(
        IEnumerable<RoundScheduleEntry>? schedule, BracketSide side, int roundNumber) =>
        schedule?.FirstOrDefault(r => r.Side == side && r.RoundNumber == roundNumber);
}
