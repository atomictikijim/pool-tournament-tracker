namespace PoolTournamentManager.App.Tests;

using PoolTournamentManager.App.Services;

/// <summary>
/// The lock is a named mutex, so these use a per-test name and hold it from another thread: a mutex
/// is re-entrant for the thread that owns it, which is how the app takes it in OnStartup.
/// </summary>
public class SingleInstanceGuardTests
{
    [Fact]
    public async Task ASecondCopyIsRefusedWhileTheFirstHoldsIt_AndCanTakeItOnceTheFirstExits()
    {
        var name = $"PoolTournamentManager.SingleInstance.Tests.{Guid.NewGuid():N}";
        using var firstHasIt = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();

        var first = Task.Run(() =>
        {
            using var guard = new SingleInstanceGuard();
            Assert.True(guard.TryAcquire(name));
            firstHasIt.Set();
            releaseFirst.Wait(TimeSpan.FromSeconds(10));
        });

        Assert.True(firstHasIt.Wait(TimeSpan.FromSeconds(10)), "the first copy did not take the lock in time");

        using (var second = new SingleInstanceGuard())
        {
            Assert.False(second.TryAcquire(name));
        }

        releaseFirst.Set();
        await first;

        using var later = new SingleInstanceGuard();
        Assert.True(later.TryAcquire(name));
    }

    [Fact]
    public void TakingTheLockTwiceOnTheOwningCopyIsStillOneLock_AndReleasesCleanly()
    {
        var name = $"PoolTournamentManager.SingleInstance.Tests.{Guid.NewGuid():N}";
        var guard = new SingleInstanceGuard();

        Assert.True(guard.TryAcquire(name));
        Assert.True(guard.TryAcquire(name));

        guard.Dispose();

        using var next = new SingleInstanceGuard();
        Assert.True(next.TryAcquire(name));
    }
}
