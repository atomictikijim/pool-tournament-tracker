using System.Threading;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Keeps the app to one running copy. Two processes against the same <c>tournaments.db</c> race each
/// other: SQLite takes one writer at a time, so the other copy's pick or Finish fails with "database
/// is locked", and work typed into the window the director isn't looking at looks lost.
///
/// The lock is a named mutex held for the app's lifetime. It is taken with <see cref="Mutex.WaitOne(TimeSpan)"/>
/// rather than <c>createdNew</c> so a mutex left behind by a killed or crashed copy - which still
/// exists but is unowned - is reclaimed instead of locking the app out of its own data.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    /// <summary>
    /// Session-local on purpose: tournament data sits in the signed-in user's LocalAppData, and a
    /// copy in another Windows session has its own database to write.
    /// </summary>
    public const string DefaultName = "PoolTournamentManager.SingleInstance";

    private Mutex? _mutex;

    /// <summary>
    /// Takes the lock if no other copy holds it. False means another copy is running (or is still
    /// finishing its exit) and the caller should bring that copy forward and quit.
    /// </summary>
    public bool TryAcquire(string name)
    {
        if (_mutex is not null)
        {
            return true;
        }

        var mutex = new Mutex(initiallyOwned: false, name);
        try
        {
            if (!mutex.WaitOne(TimeSpan.Zero))
            {
                mutex.Dispose();
                return false;
            }
        }
        catch (AbandonedMutexException)
        {
            // The previous copy died without releasing it. WaitOne has handed ownership to this
            // thread, which is exactly what this copy needs.
        }

        _mutex = mutex;
        return true;
    }

    public void Dispose()
    {
        if (_mutex is null)
        {
            return;
        }

        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not owned by this thread (a shutdown on a different thread). The OS releases it when
            // the process exits anyway.
        }

        _mutex.Dispose();
        _mutex = null;
    }
}
