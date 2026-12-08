using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.Data.Tests;

/// <summary>
/// The lock on a finished tournament is a flag on the tournament row, so it must survive a reload -
/// otherwise the protection would last only until the app is closed. Unlocking writes the flag back
/// and clears the stamp, and neither touches the event's matches or entrants.
/// </summary>
public class TournamentLockPersistenceTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-lock-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public TournamentLockPersistenceTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    [Fact]
    public async Task ALockedTournament_ReloadsLocked_AndUnlockingClearsIt()
    {
        var tournamentId = Guid.NewGuid();
        var lockedAt = new DateTime(2026, 12, 8, 21, 30, 0, DateTimeKind.Utc);

        using (var ctx = NewContext())
        {
            var tournament = new Tournament
            {
                Id = tournamentId,
                Name = "Locked night",
                Format = TournamentFormat.SingleElimination,
                Status = TournamentStatus.Completed,
                IsLocked = true,
                LockedAtUtc = lockedAt,
            };
            await new TournamentRepository(ctx).AddAsync(tournament);
        }

        using (var ctx = NewContext())
        {
            var repo = new TournamentRepository(ctx);
            var reloaded = (await repo.GetByIdAsync(tournamentId))!;
            Assert.True(reloaded.IsLocked);
            Assert.Equal(lockedAt, reloaded.LockedAtUtc);
            Assert.Equal("Completed  ·  Locked", reloaded.StatusLabel);

            // The list rows carry the flag too, so the picker can say a tournament is locked without
            // loading its whole graph.
            var row = Assert.Single(await repo.GetAllAsync());
            Assert.True(row.IsLocked);
            Assert.Contains("Locked", row.StatusLabel);

            reloaded.IsLocked = false;
            reloaded.LockedAtUtc = null;
            await repo.SaveChangesAsync();
        }

        using (var ctx = NewContext())
        {
            var reloaded = (await new TournamentRepository(ctx).GetByIdAsync(tournamentId))!;
            Assert.False(reloaded.IsLocked);
            Assert.Null(reloaded.LockedAtUtc);
            Assert.Equal("Completed", reloaded.StatusLabel);
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(file))
            {
                try { File.Delete(file); } catch { }
            }
        }
    }
}
