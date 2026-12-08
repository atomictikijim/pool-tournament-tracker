using PoolTournamentManager.App.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The through-the-day backup cadence. It is the policy only - the timer and the copy live in
/// App.xaml.cs - so this pins down "a copy is due every interval, and a clock that goes backwards
/// never wedges it".
/// </summary>
public class BackupScheduleTests
{
    private static readonly DateTime Noon = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void ASessionThatHasNeverBackedUp_IsDueAtOnce()
    {
        var schedule = new BackupSchedule(TimeSpan.FromMinutes(10));

        Assert.True(schedule.ShouldTake(Noon));
        Assert.Null(schedule.LastTakenUtc);
    }

    [Fact]
    public void NoCopyIsDueUntilAFullIntervalHasPassed()
    {
        var schedule = new BackupSchedule(TimeSpan.FromMinutes(10));
        schedule.MarkTaken(Noon);

        Assert.False(schedule.ShouldTake(Noon.AddMinutes(9)));
        Assert.False(schedule.ShouldTake(Noon.AddMinutes(9).AddSeconds(59)));
        Assert.True(schedule.ShouldTake(Noon.AddMinutes(10)));
        Assert.True(schedule.ShouldTake(Noon.AddMinutes(45)));
    }

    [Fact]
    public void AClockThatGoesBackwards_WaitsInsteadOfBackingUpOnEveryTick()
    {
        var schedule = new BackupSchedule(TimeSpan.FromMinutes(10));
        schedule.MarkTaken(Noon);

        Assert.False(schedule.ShouldTake(Noon.AddMinutes(-5)));
        Assert.True(schedule.ShouldTake(Noon.AddMinutes(10)));
    }

    [Fact]
    public void AnIntervalHasToBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BackupSchedule(TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BackupSchedule(TimeSpan.FromMinutes(-1)));
    }
}
