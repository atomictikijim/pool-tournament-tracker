using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>One published stage of a printed board - e.g. modified single elimination's "Tournament
/// Start" or "Losers Round 1".</summary>
public sealed record RoundStage(BracketSide Side, int RoundNumber, string Title);

/// <summary>The round a board is up to, and the matches in it that are still outstanding.</summary>
public sealed record LiveRound(RoundStage Stage, IReadOnlyList<Guid> UnfinishedNodeIds);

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
    /// The limit text to show for a game, so picking a format or game never silently leaves sudden
    /// death off: a custom limit the director typed is kept, but a blank box or a limit that still
    /// reads another game's APA default is swapped for this game's published default (8-Ball 225,
    /// 9-Ball 180). A 10-Ball has no published default, so whatever is there stays. A limit that
    /// happens to match another game's default is treated as not yet customised.
    /// </summary>
    public static string PrefillSuddenDeathText(string? currentText, GameType gameType)
    {
        if (ApaDefaultSuddenDeathMinutes(gameType) is not { } apaDefault)
        {
            return currentText ?? string.Empty;
        }

        var readsAnApaDefault = int.TryParse(currentText, out var current)
            && (current == EightBallSuddenDeathMinutes || current == NineBallSuddenDeathMinutes);

        return string.IsNullOrWhiteSpace(currentText) || readsAnApaDefault
            ? apaDefault.ToString()
            : currentText;
    }

    /// <summary>
    /// The round a board is up to - the printed stage being played - together with the nodes in it
    /// that are still outstanding. A stage with a match on a table is the round being played, even
    /// when an earlier printed stage still has matches waiting; with nothing under way, the stage
    /// whose matches have not all finished in sheet order is the one the board is up to. Returns
    /// null once every printed stage has played out, and for a bracket with no nodes at all.
    /// </summary>
    /// <remarks>
    /// A printed stage with no nodes (a bracket that was never generated, or a stage this pod does
    /// not have) is skipped rather than treated as live, so a missing round cannot be announced as
    /// the one under way.
    /// </remarks>
    public static LiveRound? FindLiveRound(BracketDetail? bracket, IReadOnlyList<RoundStage> stages)
    {
        if (bracket is null || stages.Count == 0)
        {
            return null;
        }

        // A round being played is the one with a match on a table, wherever it sits on the sheet: a
        // director may start a Winners Round 2 match while the round-1 losers are still waiting, and
        // the board then has to call that match's round, not the earlier stage that merely has work
        // left to do. When two stages are under way the earlier one is still the round being played,
        // so the answer doesn't jump between them.
        foreach (var stage in stages)
        {
            var nodes = NodesFor(bracket, stage);
            if (nodes.Any(n => n.Match is { Status: MatchStatus.InProgress }))
            {
                return new LiveRound(stage, nodes.Where(n => !IsDecided(n)).Select(n => n.Id).ToList());
            }
        }

        // Nothing is on a table, so the round the sheet is up to is the first printed stage with a
        // match still to play.
        foreach (var stage in stages)
        {
            var nodes = NodesFor(bracket, stage);
            if (nodes.Count == 0)
            {
                continue;
            }

            var unfinished = nodes.Where(n => !IsDecided(n)).Select(n => n.Id).ToList();
            if (unfinished.Count > 0)
            {
                return new LiveRound(stage, unfinished);
            }
        }

        return null;
    }

    /// <summary>
    /// The printed stages still ahead of the live one that have matches left to play, in sheet order -
    /// the rounds whose start can still be published or moved before they arrive. A later stage that
    /// has already been played out early is left out, since it has nothing left to schedule, as is a
    /// stage this bracket doesn't have.
    /// </summary>
    public static IReadOnlyList<RoundStage> UpcomingStages(
        BracketDetail? bracket, IReadOnlyList<RoundStage> stages, RoundStage? liveStage)
    {
        if (bracket is null || liveStage is null)
        {
            return Array.Empty<RoundStage>();
        }

        var liveIndex = -1;
        for (var i = 0; i < stages.Count; i++)
        {
            if (stages[i] == liveStage)
            {
                liveIndex = i;
                break;
            }
        }

        if (liveIndex < 0)
        {
            return Array.Empty<RoundStage>();
        }

        return stages
            .Skip(liveIndex + 1)
            .Where(stage => NodesFor(bracket, stage) is { Count: > 0 } nodes && nodes.Any(n => !IsDecided(n)))
            .ToList();
    }

    /// <summary>
    /// Moves every round after <paramref name="movedStage"/> that already has a published start by
    /// the same amount the moved round just shifted, so a sheet laid out with fixed gaps between its
    /// rounds keeps them: pushing Losers Round 2 back an hour pushes Final Four and the Bracket Final
    /// back an hour too. Without this the Display would keep announcing the sudden-death times the
    /// later rounds used to run to, and the rooms would be told two different deadlines. Only stages
    /// after the moved one are touched, and a later round with no published start stays unscheduled -
    /// moving a time isn't an invitation to invent one. Returns the entries that moved.
    /// </summary>
    public static IReadOnlyList<RoundScheduleEntry> ShiftLaterStarts(
        IEnumerable<RoundScheduleEntry>? schedule, IReadOnlyList<RoundStage> stages, RoundStage movedStage, TimeSpan shift)
    {
        if (schedule is null || shift == TimeSpan.Zero || stages.Count == 0)
        {
            return Array.Empty<RoundScheduleEntry>();
        }

        var movedIndex = -1;
        for (var i = 0; i < stages.Count; i++)
        {
            if (stages[i] == movedStage)
            {
                movedIndex = i;
                break;
            }
        }

        if (movedIndex < 0)
        {
            return Array.Empty<RoundScheduleEntry>();
        }

        var shifted = new List<RoundScheduleEntry>();
        for (var i = movedIndex + 1; i < stages.Count; i++)
        {
            if (FindFor(schedule, stages[i].Side, stages[i].RoundNumber) is not { } entry)
            {
                continue;
            }

            entry.StartsAtLocal = entry.StartsAtLocal.Add(shift);
            shifted.Add(entry);
        }

        return shifted;
    }

    private static List<BracketNode> NodesFor(BracketDetail bracket, RoundStage stage) =>
        bracket.Nodes
            .Where(n => n.Side == stage.Side && n.RoundNumber == stage.RoundNumber)
            .ToList();

    /// <summary>
    /// True when a node has nothing left to play: its match has been completed, or it never needed a
    /// match because both slots are settled and at least one is a permanent bye. A node still waiting
    /// for a player, or holding a scheduled or in-progress match, is not decided.
    /// </summary>
    public static bool IsDecided(BracketNode node) =>
        node.Match is { Status: MatchStatus.Completed }
        || (node.Match is null && node.Slot1Resolved && node.Slot2Resolved
            && (node.Slot1IsBye || node.Slot2IsBye));

    /// <summary>The published start for one stage, or null when the director hasn't set one.</summary>
    public static RoundScheduleEntry? FindFor(
        IEnumerable<RoundScheduleEntry>? schedule, BracketSide side, int roundNumber) =>
        schedule?.FirstOrDefault(r => r.Side == side && r.RoundNumber == roundNumber);
}
