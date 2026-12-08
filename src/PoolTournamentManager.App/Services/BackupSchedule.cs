namespace PoolTournamentManager.App.Services;

/// <summary>
/// Decides when the running app takes its next safety copy of the database. A copy taken only at
/// startup protects the state that existed when the app opened: a crash, a power cut or a Windows
/// restart in the middle of a tournament would lose the whole day's results, and the restore that
/// recovered them would also throw away everything recorded since. A copy every few minutes bounds
/// that loss to the last few minutes.
///
/// Pure policy - the timer and the backup itself live in App.xaml.cs - so the cadence can be tested
/// without waiting ten minutes for a tick.
/// </summary>
public sealed class BackupSchedule
{
    /// <summary>Ten minutes: often enough that a lost copy is a handful of results, rare enough that a
    /// day's session keeps well inside the backups folder's retained copies.</summary>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMinutes(10);

    private DateTime? _lastTakenUtc;

    public BackupSchedule(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), "The backup interval has to be positive.");
        }

        Interval = interval;
    }

    public TimeSpan Interval { get; }

    /// <summary>When the last copy was taken, or null for a session that hasn't taken one yet.</summary>
    public DateTime? LastTakenUtc => _lastTakenUtc;

    /// <summary>True once the interval has elapsed since the last copy. A clock that goes backwards
    /// (a time-zone or daylight change) simply waits for the interval again rather than looping.</summary>
    public bool ShouldTake(DateTime nowUtc) =>
        _lastTakenUtc is null || nowUtc - _lastTakenUtc.Value >= Interval;

    /// <summary>Records a copy that was actually written, so the next one is due a full interval later.</summary>
    public void MarkTaken(DateTime nowUtc) => _lastTakenUtc = nowUtc;
}
