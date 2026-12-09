using System.Globalization;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// What the app says when it finds that its last run never closed: the run's start, everything the
/// record shows was in play, and the short list of things worth checking. Built from the database as
/// it is now, so it never claims more than the saved rows hold.
/// </summary>
public sealed record RestartNote(
    string Headline,
    IReadOnlyList<string> InPlay,
    IReadOnlyList<string> Check)
{
    /// <summary>True when no tournament was in play: the note then only says the run ended early.</summary>
    public bool NothingWasInPlay => InPlay.Count == 0;
}

/// <summary>
/// Builds the restart note from every tournament's saved state. Pure: no database, no clock of its
/// own - the caller passes the previous run's start and how to turn UTC into the director's local
/// time, so the words are testable on any machine.
/// </summary>
public static class RestartNoteBuilder
{
    /// <summary>
    /// The note for a run that started at <paramref name="previousRunStartedUtc"/> and did not shut
    /// down. Archived events are ignored: they are put away, so nothing about them was in play.
    /// </summary>
    public static RestartNote Build(
        IEnumerable<Tournament> tournaments,
        DateTime previousRunStartedUtc,
        Func<DateTime, DateTime>? toLocal = null)
    {
        toLocal ??= utc => utc.ToLocalTime();
        var started = toLocal(DateTime.SpecifyKind(previousRunStartedUtc, DateTimeKind.Utc));
        var inPlay = new List<string>();
        var hasMoneyRecord = false;
        var hasRunningMatch = false;

        foreach (var tournament in tournaments.Where(t => !t.IsArchived))
        {
            var running = tournament.Matches
                .Where(m => m.Status == MatchStatus.InProgress)
                .OrderBy(m => m.StartedAtUtc ?? DateTime.MaxValue)
                .ToList();
            var ringRunning = tournament.Status == TournamentStatus.InProgress
                && tournament.Format == TournamentFormat.RingGame
                && tournament.RingGame is not null;
            var chipRunning = tournament.Status == TournamentStatus.InProgress
                && tournament.Format == TournamentFormat.ChipTournament
                && tournament.ChipGame is not null;

            if (running.Count == 0 && !ringRunning && !chipRunning
                && tournament.Status != TournamentStatus.InProgress)
            {
                continue;
            }

            hasMoneyRecord |= tournament.Entrants.Any(e =>
                e.PrizePaid > 0m || e.PrizePaidClearedAtUtc is not null || e.EntryFeePaid > 0m);

            foreach (var match in running)
            {
                inPlay.Add(DescribeMatch(tournament, match));
                hasRunningMatch = true;
            }

            if (ringRunning)
            {
                var detail = tournament.RingGame!;
                var shooter = tournament.Entrants
                    .FirstOrDefault(e => e.Id == detail.CurrentShooterEntrantId)?.DisplayName;
                inPlay.Add(shooter is null
                    ? $"{tournament.Name}: rack {detail.CurrentRackNumber}, no shooter named."
                    : $"{tournament.Name}: rack {detail.CurrentRackNumber}, up: {shooter}.");
            }

            if (chipRunning)
            {
                var rows = ChipGameService.ComputeStandings(tournament);
                var active = rows.Count(r => !r.IsEliminated);
                inPlay.Add($"{tournament.Name}: {active} of {rows.Count} players left.");
            }

            if (running.Count == 0 && !ringRunning && !chipRunning)
            {
                inPlay.Add($"{tournament.Name} is still in progress, with no match running.");
            }
        }

        var check = new List<string>();
        if (inPlay.Count == 0)
        {
            check.Add("Nothing was in play, so there is nothing to check. Your copies are under Backups.");
            return new RestartNote(Headline(started), inPlay, check);
        }

        if (hasRunningMatch)
        {
            check.Add("Look at each score above against your paper sheet - the last point may not have reached the disk.");
        }

        if (hasMoneyRecord)
        {
            check.Add("Look at the money ticks too: a tick saves at once, so the last one may have been kept.");
        }

        check.Add("Check data… (under Backups) lists anything the early end left behind.");
        return new RestartNote(Headline(started), inPlay, check);
    }

    private static string Headline(DateTime started) =>
        $"The app did not shut down. It started on "
        + $"{started.ToString("d MMMM yyyy 'at' HH:mm", CultureInfo.InvariantCulture)}. "
        + "Here is what the record says was in play.";

    /// <summary>One match, e.g. "Cup: Ann Lee 3 - 1 Ben Ortiz on Table 2 (round 3)."</summary>
    private static string DescribeMatch(Tournament tournament, Match match)
    {
        var first = tournament.Entrants.FirstOrDefault(e => e.Id == match.Player1EntrantId)?.DisplayName
            ?? "?";
        var second = match.Player2EntrantId is { } secondId
            ? tournament.Entrants.FirstOrDefault(e => e.Id == secondId)?.DisplayName ?? "?"
            : null;

        var scores = match.Player1Score is { } one && match.Player2Score is { } two
            ? $"{one} - {two}"
            : "no score yet";

        var line = second is null
            ? $"{tournament.Name}: {first}, {scores}"
            : $"{tournament.Name}: {first} {scores} {second}";

        if (match.TableId is { } tableId)
        {
            var table = tournament.Tables.FirstOrDefault(t => t.Id == tableId)?.Label;
            line += table is null ? string.Empty : $" on {table}";
        }

        if (RoundOf(tournament, match) is { } round)
        {
            line += $" (round {round})";
        }

        return line + ".";
    }

    /// <summary>
    /// The round the match belongs to: its round-robin number, or the round of the bracket box that
    /// holds it. Null when neither is known.
    /// </summary>
    private static int? RoundOf(Tournament tournament, Match match)
    {
        if (match.RoundNumber is { } round)
        {
            return round;
        }

        return tournament.Bracket?.Nodes
            .FirstOrDefault(node => node.MatchId == match.Id)?.RoundNumber;
    }
}
