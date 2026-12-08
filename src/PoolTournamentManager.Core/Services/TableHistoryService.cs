using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// What one table has done in this event: how many matches it has run, how long they took, and how
/// many of them had their result reopened. Kept as numbers rather than formatted text so the export
/// and any other reader share one rule.
/// </summary>
public sealed record TableHistory(
    string TableLabel,
    int MatchesRun,
    TimeSpan? AverageDuration,
    int MeasuredMatchCount,
    int Disputes);

/// <summary>
/// The per-table record of an event, taken from the <see cref="Match.TableId"/> every finished match
/// keeps. It answers the questions a director gets asked after the fact - which table got through the
/// most matches, where the slow matches were, and which table the disputed results came from - without
/// a second store: the matches already carry their table and their start and finish times.
///
/// A "dispute" is a match whose result was reopened to correct it (<see cref="Match.ReopenCount"/>).
/// Reopening keeps the score and the timestamps, so after a correction nothing else about the match
/// says it was ever in question - this count is the only record of it.
///
/// The average deliberately uses the same rule as the pacing projection: completed played matches
/// only, at least <see cref="TournamentPaceService.MinimumCountedDuration"/> long. A forfeit never
/// went on a table, and a match stopped a few seconds after it started is not a match length; counting
/// either would make a table look faster than it is.
/// </summary>
public static class TableHistoryService
{
    /// <summary>
    /// Every table the tournament has, in board order (Table 2 before Table 10), including one that
    /// has not run a match yet - a blank table is information. Empty for a tournament with no tables.
    /// </summary>
    public static IReadOnlyList<TableHistory> Build(Tournament tournament) =>
        tournament.Tables
            .OrderBy(table => BoardOrder(table.Label))
            .ThenBy(table => table.Label, StringComparer.OrdinalIgnoreCase)
            .Select(table => Summarize(tournament, table))
            .ToList();

    private static TableHistory Summarize(Tournament tournament, Table table)
    {
        var finished = tournament.Matches
            .Where(m => m.TableId == table.Id
                && m.Status == MatchStatus.Completed
                && !m.IsBye)
            .ToList();

        var durations = finished
            .Where(m => !m.IsForfeit
                && m.StartedAtUtc is { } started
                && m.FinishedAtUtc is { } finishedAt
                && finishedAt > started)
            .Select(m => m.FinishedAtUtc!.Value - m.StartedAtUtc!.Value)
            .Where(duration => duration >= TournamentPaceService.MinimumCountedDuration)
            .ToList();

        var average = durations.Count == 0
            ? (TimeSpan?)null
            : TimeSpan.FromTicks((long)durations.Average(duration => duration.Ticks));

        return new TableHistory(
            table.Label,
            finished.Count,
            average,
            durations.Count,
            finished.Count(m => m.ReopenCount > 0));
    }

    /// <summary>
    /// The trailing number in a label, so "Table 2" sorts before "Table 10" - the order a director
    /// reads the room in. A label with no number sorts after the numbered ones, by the label itself.
    /// </summary>
    private static int BoardOrder(string label)
    {
        var start = label.Length;
        while (start > 0 && char.IsDigit(label[start - 1]))
        {
            start--;
        }

        return start < label.Length && int.TryParse(label[start..], out var number)
            ? number
            : int.MaxValue;
    }
}
