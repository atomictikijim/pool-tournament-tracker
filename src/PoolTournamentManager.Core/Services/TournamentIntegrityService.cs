using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>The kinds of leftover a finished or half-run event can carry.</summary>
public enum IntegrityIssueKind
{
    /// <summary>One table is picked or in use by more than one unfinished match.</summary>
    TableDoubleBooked,

    /// <summary>A match was completed although the match that feeds it is still open - a result
    /// that cannot stand, because its entrants were not decided when it was played.</summary>
    FeederUnfinished,

    /// <summary>The tournament's own status does not match the matches it holds.</summary>
    StatusMismatch,
}

/// <summary>
/// One found problem, with the match ids a repair must touch and the words a button shows. Kept as
/// data rather than a delegate so the window, the repair and the tests all read the same thing.
/// </summary>
public sealed record IntegrityIssue(
    Guid TournamentId,
    string TournamentName,
    IntegrityIssueKind Kind,
    string Description,
    IReadOnlyList<Guid> MatchIds,
    string RepairLabel);

/// <summary>
/// Finds the leftovers that tables and brackets can keep when a rule bug let them through (the
/// v0.65-v0.67 table-rule bugs are the reason this exists): a table holding two unfinished matches,
/// a completed match whose feeder never finished, and a tournament status that disagrees with its
/// matches. Each check answers with the repair that is obvious and safe, not with a rewrite.
///
/// A locked tournament is not checked at all: its record is final by the director's own decision, and
/// a repair is an edit (unlock it first, then check again).
///
/// Ring Game and Chip Tournament keep no matches, so their status comes from their own game state and
/// is left alone; the table and feeder checks simply find nothing there.
///
/// A status that is AHEAD of its matches (In Progress with nothing played) is never reported: only a
/// status that has fallen behind is corrected, so a repair can never undo a status the director chose.
/// </summary>
public static class TournamentIntegrityService
{
    public static IReadOnlyList<IntegrityIssue> CheckAll(IEnumerable<Tournament> tournaments) =>
        tournaments.SelectMany(Check).ToList();

    /// <summary>Every problem in one tournament, in a stable order: tables, then feeders, then
    /// status. Empty for a clean (or locked) tournament.</summary>
    public static IReadOnlyList<IntegrityIssue> Check(Tournament tournament)
    {
        if (tournament.IsLocked)
        {
            return Array.Empty<IntegrityIssue>();
        }

        var issues = new List<IntegrityIssue>();
        issues.AddRange(CheckTables(tournament));
        issues.AddRange(CheckFeeders(tournament));
        if (CheckStatus(tournament) is { } statusIssue)
        {
            issues.Add(statusIssue);
        }

        return issues;
    }

    /// <summary>
    /// Applies one issue's repair to a loaded tournament. Returns false when nothing could be changed
    /// (the row is stale, the tournament is locked, or the repair no longer applies), so the caller
    /// can report what it actually did rather than assume.
    /// </summary>
    public static bool Repair(Tournament tournament, IntegrityIssue issue)
    {
        if (tournament.IsLocked)
        {
            return false;
        }

        switch (issue.Kind)
        {
            case IntegrityIssueKind.TableDoubleBooked:
            {
                var released = 0;
                foreach (var matchId in issue.MatchIds)
                {
                    var match = tournament.Matches.FirstOrDefault(m => m.Id == matchId);
                    if (match is not { TableId: not null })
                    {
                        continue;
                    }

                    match.TableId = null;
                    released++;
                }

                return released > 0;
            }

            case IntegrityIssueKind.FeederUnfinished:
            {
                if (issue.MatchIds.Count == 0)
                {
                    return false;
                }

                var match = tournament.Matches.FirstOrDefault(m => m.Id == issue.MatchIds[0]);
                if (match is not { Status: MatchStatus.Completed, Player2EntrantId: not null })
                {
                    return false;
                }

                // Reopening is the same correction the board offers: the score and the times stay,
                // the winner is cleared, and the match waits for a Finish it can actually have.
                new BracketGenerationService().ReopenMatch(tournament, match);
                return true;
            }

            case IntegrityIssueKind.StatusMismatch:
            {
                var expected = StatusFromMatches(tournament);
                if (!IsForward(expected, tournament.Status))
                {
                    return false;
                }

                tournament.Status = expected;
                return true;
            }

            default:
                return false;
        }
    }

    private static IEnumerable<IntegrityIssue> CheckTables(Tournament tournament)
    {
        var busyTables = tournament.Matches
            .Where(match => match.TableId is not null
                && match.Status != MatchStatus.Completed
                && !match.IsBye)
            .GroupBy(match => match.TableId!.Value)
            .Where(group => group.Count() > 1);

        foreach (var group in busyTables)
        {
            // The match already on the table keeps it: one in progress first, then the earliest
            // start, then the id, so the report is the same on every scan.
            var ordered = group
                .OrderBy(match => match.Status == MatchStatus.InProgress ? 0 : 1)
                .ThenBy(match => match.StartedAtUtc ?? DateTime.MaxValue)
                .ThenBy(match => match.Id)
                .ToList();
            var keeper = ordered[0];
            var released = ordered.Skip(1).ToList();
            var label = tournament.Tables.FirstOrDefault(table => table.Id == group.Key)?.Label ?? "A table";

            yield return new IntegrityIssue(
                tournament.Id,
                tournament.Name,
                IntegrityIssueKind.TableDoubleBooked,
                $"{label} is picked for {ordered.Count} unfinished matches: {Describe(tournament, keeper)} keeps it, "
                    + $"{string.Join(", ", released.Select(match => Describe(tournament, match)))} "
                    + $"{(released.Count == 1 ? "is" : "are")} released.",
                released.Select(match => match.Id).ToList(),
                released.Count == 1 ? "Release the table pick" : $"Release {released.Count} table picks");
        }
    }

    private static IEnumerable<IntegrityIssue> CheckFeeders(Tournament tournament)
    {
        if (tournament.Bracket is not { } bracket)
        {
            yield break;
        }

        foreach (var target in bracket.Nodes)
        {
            if (target.Match is not { Status: MatchStatus.Completed } completed)
            {
                continue;
            }

            var openFeeder = bracket.Nodes.FirstOrDefault(feeder =>
                (feeder.FeedsIntoWinnerNodeId == target.Id || feeder.FeedsIntoLoserNodeId == target.Id)
                && feeder.Match is { } feederMatch
                && !feederMatch.IsBye
                && feederMatch.Status != MatchStatus.Completed);

            if (openFeeder?.Match is not { } feederOpen)
            {
                continue;
            }

            yield return new IntegrityIssue(
                tournament.Id,
                tournament.Name,
                IntegrityIssueKind.FeederUnfinished,
                $"{Describe(tournament, completed)} was finished, but the match that feeds it "
                    + $"({Describe(tournament, feederOpen)}) is still open - the result cannot stand.",
                new[] { completed.Id },
                "Reopen the finished match");
        }
    }

    /// <summary>
    /// Flags a status that is BEHIND its matches, and never one that is ahead. The check may only
    /// move a status forward (Not Started -> In Progress -> Completed): a status ahead of the board is
    /// left alone, because the app cannot tell an old leftover from a director's own decision, and a
    /// repair that moved it back could undo that decision. This is why an event marked In Progress with
    /// nothing played, or Completed with a stray match still open, is no longer reported.
    /// </summary>
    private static IntegrityIssue? CheckStatus(Tournament tournament)
    {
        if (tournament.Format is TournamentFormat.RingGame or TournamentFormat.ChipTournament)
        {
            return null;
        }

        var expected = StatusFromMatches(tournament);
        if (!IsForward(expected, tournament.Status))
        {
            return null;
        }

        return new IntegrityIssue(
            tournament.Id,
            tournament.Name,
            IntegrityIssueKind.StatusMismatch,
            $"The tournament says {Label(tournament.Status)}, but its matches have moved on to "
                + $"{Label(expected)} - the status should be {Label(expected)}.",
            Array.Empty<Guid>(),
            $"Set the status to {Label(expected)}");
    }

    /// <summary>
    /// What the matches say about progress: Completed once every read match is in, In Progress once
    /// one is finished or running, Not Started before that. A finished match counts even when it has
    /// no timestamps (old rows were saved that way, and a bye can finish without them). For a bracket
    /// format only the matches the bracket still owns are read - a match left behind by an earlier
    /// bracket would otherwise make a finished event look unfinished.
    /// </summary>
    private static TournamentStatus StatusFromMatches(Tournament tournament)
    {
        var read = MatchesInUse(tournament);
        if (read.Count == 0)
        {
            return tournament.Status;
        }

        if (read.All(match => match.Status == MatchStatus.Completed))
        {
            return TournamentStatus.Completed;
        }

        if (read.Any(match => match.Status is MatchStatus.Completed or MatchStatus.InProgress
                || match.StartedAtUtc is not null))
        {
            return TournamentStatus.InProgress;
        }

        return TournamentStatus.NotStarted;
    }

    private static List<Match> MatchesInUse(Tournament tournament)
    {
        var played = tournament.Matches.Where(match => !match.IsBye);
        if (tournament.Bracket is not { } bracket)
        {
            return played.ToList();
        }

        var inBracket = bracket.Nodes
            .Where(node => node.MatchId is not null)
            .Select(node => node.MatchId!.Value)
            .ToHashSet();
        return played.Where(match => inBracket.Contains(match.Id)).ToList();
    }

    /// <summary>True when <paramref name="next"/> is later in the normal flow than <paramref name="current"/>.</summary>
    private static bool IsForward(TournamentStatus next, TournamentStatus current) => Rank(next) > Rank(current);

    private static int Rank(TournamentStatus status) => status switch
    {
        TournamentStatus.NotStarted => 0,
        TournamentStatus.InProgress => 1,
        TournamentStatus.Completed => 2,
        _ => 0,
    };

    private static string Describe(Tournament tournament, Match match)
    {
        string Name(Guid entrantId) => tournament.Entrants
            .FirstOrDefault(entrant => entrant.Id == entrantId)?.DisplayName ?? "an unknown entrant";

        return match.Player2EntrantId is { } second
            ? $"{Name(match.Player1EntrantId)} vs {Name(second)}"
            : Name(match.Player1EntrantId);
    }

    private static string Label(TournamentStatus status) => status switch
    {
        TournamentStatus.NotStarted => "Not Started",
        TournamentStatus.InProgress => "In Progress",
        TournamentStatus.Completed => "Completed",
        _ => status.ToString(),
    };
}
