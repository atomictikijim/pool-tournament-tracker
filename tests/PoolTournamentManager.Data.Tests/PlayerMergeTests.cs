using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.Data.Tests;

/// <summary>
/// Covers merging two roster rows for one person: every tournament entry moves to the kept row and
/// the results stay where they are (a match points at the entrant, and the entrant keeps its id), a
/// blank rating on the kept row is filled from the duplicate, and an event that already holds both
/// rows is left alone instead of putting one person in against themselves.
/// </summary>
public class PlayerMergeTests : IDisposable
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"ptm-merge-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public PlayerMergeTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private async Task<Player> AddPlayerAsync(Player player)
    {
        using var ctx = NewContext();
        ctx.Players.Add(player);
        await ctx.SaveChangesAsync();
        return player;
    }

    private Task<Player> AddPlayerAsync(string firstName, string lastName) =>
        AddPlayerAsync(new Player { FirstName = firstName, LastName = lastName });

    private async Task<Guid> AddTournamentAsync(string name, params Player[] players)
    {
        using var ctx = NewContext();
        var tournament = new Tournament { Name = name, Format = TournamentFormat.RoundRobin };
        foreach (var player in players)
        {
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                PlayerId = player.Id,
            });
        }

        ctx.Tournaments.Add(tournament);
        await ctx.SaveChangesAsync();
        return tournament.Id;
    }

    [Fact]
    public async Task Merge_MovesEveryEntry_AndLeavesTheResultsWhereTheyAre()
    {
        var keep = await AddPlayerAsync("John", "Smith");
        var duplicate = await AddPlayerAsync("Jon", "Smith");
        var opponent = await AddPlayerAsync("Ann", "Other");
        var league = await AddTournamentAsync("League night", duplicate, opponent);
        var cup = await AddTournamentAsync("Cup", duplicate);

        Guid entrantId;
        Guid matchId;
        using (var ctx = NewContext())
        {
            var tournament = ctx.Tournaments
                .Include(t => t.Entrants)
                .Single(t => t.Id == league);
            var duplicateEntry = tournament.Entrants.Single(e => e.PlayerId == duplicate.Id);
            var opponentEntry = tournament.Entrants.Single(e => e.PlayerId == opponent.Id);
            var match = new Match
            {
                TournamentId = league,
                Player1EntrantId = duplicateEntry.Id,
                Player2EntrantId = opponentEntry.Id,
                Status = MatchStatus.Completed,
                Player1Score = 3,
                Player2Score = 1,
            };
            ctx.Matches.Add(match);
            await ctx.SaveChangesAsync();
            entrantId = duplicateEntry.Id;
            matchId = match.Id;
        }

        using (var ctx = NewContext())
        {
            var result = await new PlayerRepository(ctx).MergeAsync(keep.Id, duplicate.Id);

            Assert.Equal("John Smith", result.KeptPlayerName);
            Assert.Equal("Jon Smith", result.RemovedPlayerName);
            Assert.Equal(2, result.EntriesMoved);
            Assert.True(result.RemovedRowDeleted);
            Assert.Empty(result.TournamentsHoldingBoth);
        }

        using (var ctx = NewContext())
        {
            Assert.Null(await ctx.Players.FindAsync(duplicate.Id));

            // The same entrant row (same id), now on the kept player: the match it plays in is
            // untouched, which is why a finished result cannot be disturbed by a merge.
            var leagueEntrants = ctx.TournamentEntrants.Where(e => e.TournamentId == league).ToList();
            Assert.Equal(2, leagueEntrants.Count);
            var moved = Assert.Single(leagueEntrants, e => e.Id == entrantId);
            Assert.Equal(keep.Id, moved.PlayerId);

            var cupEntrant = Assert.Single(ctx.TournamentEntrants.Where(e => e.TournamentId == cup));
            Assert.Equal(keep.Id, cupEntrant.PlayerId);

            var match = ctx.Matches.Single(m => m.Id == matchId);
            Assert.Equal(entrantId, match.Player1EntrantId);
            Assert.Equal(MatchStatus.Completed, match.Status);
            Assert.Equal(3, match.Player1Score);
            Assert.Equal(1, match.Player2Score);
        }
    }

    [Fact]
    public async Task Merge_FillsTheKeptRowsBlankRatings_ButKeepsTheValuesItAlreadyHas()
    {
        var keep = await AddPlayerAsync(new Player
        {
            FirstName = "John",
            LastName = "Smith",
            ApaEightBallSkill = 5,
        });
        var duplicate = await AddPlayerAsync(new Player
        {
            FirstName = "Jon",
            LastName = "Smith",
            Email = "jon@example.com",
            FargoRate = 612,
            TapRating = "6",
            ApaEightBallSkill = 3,
            ApaNineBallSkill = 7,
        });

        using (var ctx = NewContext())
        {
            await new PlayerRepository(ctx).MergeAsync(keep.Id, duplicate.Id);
        }

        using (var ctx = NewContext())
        {
            var merged = await ctx.Players.FindAsync(keep.Id);

            Assert.NotNull(merged);
            Assert.Equal(612, merged!.FargoRate);
            Assert.Equal("6", merged.TapRating);
            Assert.Equal(7, merged.ApaNineBallSkill);
            Assert.Equal("jon@example.com", merged.Email);
            // The kept row's own value wins: a merge is not an edit of a rating the director chose.
            Assert.Equal(5, merged.ApaEightBallSkill);
        }
    }

    [Fact]
    public async Task Merge_LeavesAnEventThatHoldsBothRowsAlone_AndKeepsTheDuplicateRow()
    {
        var keep = await AddPlayerAsync("John", "Smith");
        var duplicate = await AddPlayerAsync("Jon", "Smith");
        var cup = await AddTournamentAsync("Cup", keep, duplicate);
        var league = await AddTournamentAsync("League night", duplicate);

        using (var ctx = NewContext())
        {
            var result = await new PlayerRepository(ctx).MergeAsync(keep.Id, duplicate.Id);

            Assert.Equal(1, result.EntriesMoved);
            Assert.False(result.RemovedRowDeleted);
            Assert.Equal(new[] { "Cup" }, result.TournamentsHoldingBoth);
        }

        using (var ctx = NewContext())
        {
            // The row stays, because one event still needs it: two entries for one person in one
            // event would be that person playing themselves.
            Assert.NotNull(await ctx.Players.FindAsync(duplicate.Id));
            Assert.Equal(2, ctx.TournamentEntrants.Count(e => e.TournamentId == cup));
            var leagueEntrant = Assert.Single(ctx.TournamentEntrants.Where(e => e.TournamentId == league));
            Assert.Equal(keep.Id, leagueEntrant.PlayerId);
        }
    }

    [Fact]
    public async Task Merge_OfOneRowOntoItself_IsRejected()
    {
        var player = await AddPlayerAsync("John", "Smith");

        using var ctx = NewContext();

        await Assert.ThrowsAsync<ArgumentException>(
            () => new PlayerRepository(ctx).MergeAsync(player.Id, player.Id));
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
