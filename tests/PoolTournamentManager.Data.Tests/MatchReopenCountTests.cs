using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.Data.Tests;

/// <summary>
/// A reopened result is only told apart from a normal finish by <c>Match.ReopenCount</c>, so it has
/// to survive the round trip: the count is written when the correction is saved, and it is still
/// there (with the match's table) when the tournament is loaded again - that is what the per-table
/// history reads.
/// </summary>
public class MatchReopenCountTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-reopen-count-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public MatchReopenCountTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private async Task<Guid> SeedPlayedMatchAsync()
    {
        var tournamentId = Guid.NewGuid();
        using var ctx = NewContext();
        var tournament = new Tournament
        {
            Id = tournamentId,
            Name = "Reopen count",
            Format = TournamentFormat.SingleElimination,
            Status = TournamentStatus.Completed,
        };
        for (var i = 0; i < 2; i++)
        {
            var player = new Player { FirstName = $"P{i}", LastName = "Player" };
            ctx.Add(player);
            tournament.Entrants.Add(new TournamentEntrant { TournamentId = tournament.Id, PlayerId = player.Id, Player = player });
        }

        tournament.Tables.Add(new Table { TournamentId = tournament.Id, Label = "Table 1" });
        SeedingService.AssignSeeds(tournament.Entrants, RatingSystem.Fargo);
        var service = new BracketGenerationService();
        service.GenerateSingleElimination(tournament);

        var match = tournament.Matches.Single(m => !m.IsBye);
        match.TableId = tournament.Tables[0].Id;
        match.Status = MatchStatus.InProgress;
        match.StartedAtUtc = DateTime.UtcNow.AddMinutes(-20);
        service.RecordMatchResult(tournament, match, 5, 1);

        await new TournamentRepository(ctx).AddAsync(tournament);
        return tournamentId;
    }

    [Fact]
    public async Task AReopenedResult_ReloadsWithItsCount_AndTheSameTable()
    {
        var tournamentId = await SeedPlayedMatchAsync();

        Guid matchId;
        using (var ctx = NewContext())
        {
            var repo = new TournamentRepository(ctx);
            var tournament = (await repo.GetByIdAsync(tournamentId))!;
            var match = tournament.Matches.Single(m => !m.IsBye);
            matchId = match.Id;

            var service = new BracketGenerationService();
            service.ReopenMatch(tournament, match);

            // The correction is what puts the match back to Completed - only then is it a disputed
            // result in the record, not a match still waiting for its score.
            service.RecordMatchResult(tournament, match, 3, 5);
            Assert.Equal(1, match.ReopenCount);
            await repo.SaveChangesAsync();
        }

        using (var ctx = NewContext())
        {
            var reloaded = (await new TournamentRepository(ctx).GetByIdAsync(tournamentId))!;
            var match = reloaded.Matches.Single(m => m.Id == matchId);

            Assert.Equal(1, match.ReopenCount);
            Assert.Equal(reloaded.Tables[0].Id, match.TableId); // the history still points at its table

            var table = Assert.Single(TableHistoryService.Build(reloaded));
            Assert.Equal(1, table.Disputes);
        }
    }

    [Fact]
    public async Task AFinishedMatchThatWasNeverReopened_ReloadsAtZero()
    {
        var tournamentId = await SeedPlayedMatchAsync();

        using var ctx = NewContext();
        var reloaded = (await new TournamentRepository(ctx).GetByIdAsync(tournamentId))!;

        Assert.All(reloaded.Matches.Where(m => !m.IsBye), match => Assert.Equal(0, match.ReopenCount));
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
