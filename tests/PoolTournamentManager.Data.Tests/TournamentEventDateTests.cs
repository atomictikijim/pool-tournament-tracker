using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.Data.Tests;

/// <summary>
/// The event date is a real column on Tournaments, not a display-only value: a tournament set up in
/// November and played in December has to come back from the database with the December date, and a
/// tournament that never recorded one has to come back null (exports then say so).
/// </summary>
public class TournamentEventDateTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-eventdate-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() => new(
        new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public TournamentEventDateTests()
    {
        using var context = NewContext();
        context.Database.Migrate();
    }

    [Fact]
    public async Task EventDate_RoundTrips_AndACompetitionWithoutOneStaysNull()
    {
        var dated = new Tournament
        {
            Name = "December night",
            Format = TournamentFormat.SingleElimination,
            CreatedAtUtc = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc),
            EventDate = new DateOnly(2026, 12, 8)
        };
        var undated = new Tournament { Name = "Old one", Format = TournamentFormat.RoundRobin };

        using (var context = NewContext())
        {
            var repository = new TournamentRepository(context);
            await repository.AddAsync(dated);
            await repository.AddAsync(undated);
        }

        using (var context = NewContext())
        {
            var repository = new TournamentRepository(context);
            var reloaded = await repository.GetAllAsync();

            var datedBack = reloaded.Single(t => t.Id == dated.Id);
            var undatedBack = reloaded.Single(t => t.Id == undated.Id);

            Assert.Equal(new DateOnly(2026, 12, 8), datedBack.EventDate);
            Assert.Equal(new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc), datedBack.CreatedAtUtc);
            Assert.Null(undatedBack.EventDate);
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
