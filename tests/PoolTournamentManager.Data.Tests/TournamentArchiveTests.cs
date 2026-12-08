using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.Data.Tests;

/// <summary>
/// Proves archiving is a flag on the tournament row, not a move or a copy: every owned row
/// (entrants, tables, matches, bracket nodes) is still there afterwards, so restoring brings the
/// exact same results back. The archive call is exercised on a shared DbContext that has already
/// eager-loaded the tournament graph, which is the state the running app is in when a tournament is
/// selected - the write must not trip over the tracked graph or detach anything from it.
/// </summary>
public class TournamentArchiveTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-archivetest-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public TournamentArchiveTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private async Task<Guid> SeedBracketTournamentAsync()
    {
        var tournamentId = Guid.NewGuid();
        using var ctx = NewContext();
        var repo = new TournamentRepository(ctx);
        var t = new Tournament { Id = tournamentId, Name = "Archive night", Format = TournamentFormat.SingleElimination };
        for (var i = 0; i < 4; i++)
        {
            var player = new Player { FirstName = $"P{i}", LastName = "Player", FargoRate = 500 + i };
            ctx.Add(player);
            t.Entrants.Add(new TournamentEntrant { TournamentId = t.Id, PlayerId = player.Id, Player = player });
        }
        t.Tables.Add(new Table { TournamentId = t.Id, Label = "Table 1" });
        SeedingService.AssignSeeds(t.Entrants, RatingSystem.Fargo);
        new BracketGenerationService().GenerateSingleElimination(t);
        await repo.AddAsync(t);
        return tournamentId;
    }

    [Fact]
    public async Task Archiving_KeepsTheBracketAndEveryOwnedRow_AndStampsTheTime()
    {
        var tournamentId = await SeedBracketTournamentAsync();

        // Archive on a context that has selected the tournament, like the app when the button is
        // clicked: the whole graph is tracked while the flag is written.
        using (var ctx = NewContext())
        {
            var repo = new TournamentRepository(ctx);
            await repo.GetByIdAsync(tournamentId);
            await repo.SetArchivedAsync(tournamentId, true);
        }

        using (var ctx = NewContext())
        {
            var archived = await new TournamentRepository(ctx).GetByIdAsync(tournamentId);

            Assert.NotNull(archived);
            Assert.True(archived!.IsArchived);
            Assert.NotNull(archived.ArchivedAtUtc);

            // Nothing was cleared: still four entrants, a table, a bracket with its matches/nodes.
            Assert.Equal(4, archived.Entrants.Count);
            Assert.Single(archived.Tables);
            Assert.NotEmpty(archived.Matches);
            Assert.NotEmpty(archived.Bracket!.Nodes);
            Assert.Equal(4, await ctx.Players.CountAsync());
        }
    }

    [Fact]
    public async Task Restoring_ClearsTheFlag_AndBringsBackTheSameBracket()
    {
        var tournamentId = await SeedBracketTournamentAsync();
        var matchIdsBefore = new List<Guid>();

        using (var ctx = NewContext())
        {
            var repo = new TournamentRepository(ctx);
            var original = await repo.GetByIdAsync(tournamentId);
            matchIdsBefore = original!.Matches.Select(m => m.Id).OrderBy(id => id).ToList();

            await repo.SetArchivedAsync(tournamentId, true);
            await repo.SetArchivedAsync(tournamentId, false);
        }

        using (var ctx = NewContext())
        {
            var restored = await new TournamentRepository(ctx).GetByIdAsync(tournamentId);

            Assert.False(restored!.IsArchived);
            Assert.Null(restored.ArchivedAtUtc);
            Assert.Equal(matchIdsBefore, restored.Matches.Select(m => m.Id).OrderBy(id => id).ToList());
            Assert.NotEmpty(restored.Bracket!.Nodes);
        }
    }

    [Fact]
    public async Task ArchivedTournaments_AreStillListed_SoTheListCanOfferToRestoreThem()
    {
        var tournamentId = await SeedBracketTournamentAsync();
        using (var ctx = NewContext())
        {
            await new TournamentRepository(ctx).SetArchivedAsync(tournamentId, true);
        }

        using (var ctx = NewContext())
        {
            var all = await new TournamentRepository(ctx).GetAllAsync();

            // GetAllAsync deliberately does not filter: hiding archived rows is the Tournament tab's
            // job (its Archived status filter), and restore needs the row to still be loaded.
            var listed = Assert.Single(all);
            Assert.Equal(tournamentId, listed.Id);
            Assert.True(listed.IsArchived);
        }
    }

    [Fact]
    public async Task SetArchivedAsync_IsNoOp_ForUnknownId()
    {
        using var ctx = NewContext();
        var repo = new TournamentRepository(ctx);

        await repo.SetArchivedAsync(Guid.NewGuid(), true); // must not throw
        Assert.Equal(0, await ctx.Tournaments.CountAsync());
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(f)) { try { File.Delete(f); } catch { } }
        }
    }
}
