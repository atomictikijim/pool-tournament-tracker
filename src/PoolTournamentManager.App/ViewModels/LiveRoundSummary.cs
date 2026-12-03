using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// The round being played on the Display window: the printed stage the board is up to, the official
/// start published for it, and the sudden-death time that follows from the tournament's normal time
/// limit. The Display only counts down to that deadline - the operators' Tournament tab publishes the
/// times - and the unfinished matches in the round are the ones the board flags once it passes.
/// </summary>
public sealed record LiveRoundSummary(
    string Title, DateTime? StartsAtLocal, DateTime? SuddenDeathAt, IReadOnlyList<Guid> UnfinishedNodeIds)
{
    public string StartDisplay => StartsAtLocal?.ToString("M/d h:mm tt") ?? "not published";

    public string SuddenDeathDisplay => SuddenDeathAt?.ToString("M/d h:mm tt") ?? "—";

    /// <summary>True from the round's sudden-death time on - what turns the countdown red.</summary>
    public bool IsSuddenDeath(DateTime now) => SuddenDeathAt is { } suddenDeath && now >= suddenDeath;

    /// <summary>
    /// True while the round's official start is still in the future. The round has been published
    /// but has not begun, so its normal time limit is not running yet: the panel waits for the start
    /// instead of counting down to a sudden-death time that is not yet live.
    /// </summary>
    public bool IsWaitingForStart(DateTime now) => StartsAtLocal is { } startsAt && now < startsAt;

    /// <summary>
    /// The countdown: hours:minutes:seconds to sudden death, "SUDDEN DEATH" once the round's normal
    /// time limit has run out, and an em dash when no deadline is published (no start, or sudden
    /// death off). Hours are not capped at 24 - a round's limit can be hours long.
    /// </summary>
    public string CountdownDisplay(DateTime now)
    {
        if (IsWaitingForStart(now))
        {
            return "Waiting for start";
        }

        if (SuddenDeathAt is not { } suddenDeath)
        {
            return "—";
        }

        var remaining = suddenDeath - now;
        if (remaining <= TimeSpan.Zero)
        {
            return "SUDDEN DEATH";
        }

        var seconds = (long)remaining.TotalSeconds;
        return $"{seconds / 3600}:{seconds % 3600 / 60:00}:{seconds % 60:00}";
    }

    /// <summary>The line under the countdown, saying what the number measures - or, before the
    /// round has begun, the official start it is waiting for.</summary>
    public string CountdownCaption(DateTime now) => IsWaitingForStart(now)
        ? $"official start {StartDisplay}"
        : SuddenDeathAt is null
            ? "no sudden-death time published"
            : IsSuddenDeath(now)
                ? "time limit reached"
                : "until sudden death";
}
