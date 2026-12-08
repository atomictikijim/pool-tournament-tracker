using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// How the event is tracking against the clock: how long a match is actually taking here, how many
/// are left across how many tables, when that projects to finish, and - for a round with a published
/// schedule - how far past that round's sudden-death time the projection lands.
/// </summary>
public sealed record PacingProjection(
    TimeSpan AverageMatchDuration,
    int MeasuredMatchCount,
    int RemainingMatchCount,
    int TableCount,
    int WavesRemaining,
    DateTime EstimatedFinish,
    DateTime? LiveRoundScheduledFinish,
    TimeSpan? BehindSchedule);

/// <summary>
/// The "are we running late?" projection. It needs no stored estimate: every match already carries
/// <see cref="Match.StartedAtUtc"/> and <see cref="Match.FinishedAtUtc"/>, and every published round
/// already carries its start, so the average is measured from this event rather than guessed from a
/// generic time limit - a room playing 8-Ball races is not the same as one playing 9-Ball.
///
/// Deliberately a projection, not a promise: it divides the matches still to play evenly across the
/// tables, which is what a director needs to answer "roughly when are we done?". It is pure and
/// takes the clock as an argument so the answer can be tested without waiting for one.
/// </summary>
public static class TournamentPaceService
{
    /// <summary>
    /// Matches shorter than this are left out of the average. A mis-started match stopped again, or
    /// a forfeit-like blip, is not a match length - counting it would drag the estimate down and make
    /// the board promise a finish it cannot keep.
    /// </summary>
    public static readonly TimeSpan MinimumCountedDuration = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The projection, or null when there is nothing to project from or to: no match has been played
    /// to a finish with a believable duration yet (the first few matches of an event), or nothing is
    /// left to play. With no measured match there is no honest average, and a made-up one would be
    /// worse than a blank line.
    /// </summary>
    public static PacingProjection? Project(Tournament? tournament, DateTime now)
    {
        if (tournament is null)
        {
            return null;
        }

        var durations = tournament.Matches
            .Where(m => m.Status == MatchStatus.Completed && !m.IsForfeit
                && m.StartedAtUtc is { } started && m.FinishedAtUtc is { } finished && finished > started)
            .Select(m => m.FinishedAtUtc!.Value - m.StartedAtUtc!.Value)
            .Where(duration => duration >= MinimumCountedDuration)
            .ToList();

        if (durations.Count == 0)
        {
            return null;
        }

        var average = TimeSpan.FromTicks((long)durations.Average(duration => duration.Ticks));

        // A bye is not a match anyone waits on, and a tournament with no tables can still be paced
        // (one match at a time) rather than dividing by zero.
        var remaining = tournament.Matches.Count(m => m.Status != MatchStatus.Completed && !m.IsBye);
        if (remaining == 0)
        {
            return null;
        }

        var tables = Math.Max(1, tournament.Tables.Count);
        var waves = (int)Math.Ceiling(remaining / (double)tables);
        var estimatedFinish = now + Scale(average, waves);

        var (scheduledFinish, behind) = ProjectLiveRound(tournament, now, average, tables);

        return new PacingProjection(
            average,
            durations.Count,
            remaining,
            tables,
            waves,
            estimatedFinish,
            scheduledFinish,
            behind);
    }

    /// <summary>
    /// The round under way projected against its own published finish (its official start plus the
    /// normal time limit, i.e. its sudden-death time). Null for a format with no round schedule, for a
    /// round that has not started yet (nothing has slipped until it does), and when sudden death is
    /// off - in all of those there is no published finish to be late for. Positive means the round's
    /// remaining matches project to finish past that time; negative means comfortably inside it.
    /// </summary>
    private static (DateTime? ScheduledFinish, TimeSpan? Behind) ProjectLiveRound(
        Tournament tournament, DateTime now, TimeSpan average, int tables)
    {
        if (tournament.SuddenDeathMinutes is not > 0)
        {
            return (null, null);
        }

        var stages = RoundScheduleService.StagesFor(tournament.Format);
        if (RoundScheduleService.FindLiveRound(tournament.Bracket, stages) is not { } live
            || RoundScheduleService.FindFor(
                tournament.RoundSchedule, live.Stage.Side, live.Stage.RoundNumber)?.StartsAtLocal is not { } startsAt
            || now < startsAt)
        {
            return (null, null);
        }

        var scheduledFinish = startsAt.AddMinutes(tournament.SuddenDeathMinutes.Value);
        var liveWaves = (int)Math.Ceiling(live.UnfinishedNodeIds.Count / (double)tables);
        var liveEstimate = now + Scale(average, liveWaves);

        return (scheduledFinish, liveEstimate - scheduledFinish);
    }

    private static TimeSpan Scale(TimeSpan duration, int waves) =>
        TimeSpan.FromTicks(duration.Ticks * waves);
}
