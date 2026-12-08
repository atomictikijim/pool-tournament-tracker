using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.Data.Tests;

/// <summary>
/// The season read behind the Players tab: every event, archived ones included, with its entrants
/// and both sides of its matches loaded enough to show a name - and read without change tracking, so
/// the tournament already open on the board is left exactly as it was.
/// </summary>
public class PlayerHistoryQueryTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-playerhistory-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public PlayerHistoryQueryTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private async Task<(Guid Monday, Guid Tuesday)> SeedAsync()
    {
        using var ctx = NewContext();

        var alice = new Player { FirstName = "Alice", LastName = "Anderson" };
        var bob = new Player { FirstName = "Bob", LastName = "Baker" };
        ctx.AddRange(alice, bob);

        async Task<Guid> AddEventAsync(string name, bool archived, bool aliceWins)
        {
            var tournament = new Tournament
            {
                Name = name,
                Status = TournamentStatus.Completed,
                IsArchived = archived,
                EventDate = new DateOnly(2026, 12, 7)
            };

            var aliceEntrant = new TournamentEntrant
            {
                TournamentId = tournament.Id,
                PlayerId = alice.Id,
                Player = alice
            };
            var bobEntrant = new TournamentEntrant
            {
                TournamentId = tournament.Id,
                PlayerId = bob.Id,
                Player = bob
            };
            tournament.Entrants.Add(aliceEntrant);
            tournament.Entrants.Add(bobEntrant);
            tournament.Matches.Add(new Match
            {
                TournamentId = tournament.Id,
                Player1EntrantId = aliceEntrant.Id,
                Player2EntrantId = bobEntrant.Id,
                WinnerEntrantId = aliceWins ? aliceEntrant.Id : bobEntrant.Id,
                Status = MatchStatus.Completed
            });

            await new TournamentRepository(ctx).AddAsync(tournament);
            return tournament.Id;
        }

        return (await AddEventAsync("Monday", archived: false, aliceWins: true),
            await AddEventAsync("Tuesday", archived: true, aliceWins: false));
    }

    [Fact]
    public async Task LoadsBothSidesAndEntrants_WithoutTrackingThem()
    {
        var (mondayId, _) = await SeedAsync();

        using var ctx = NewContext();
        var repository = new TournamentRepository(ctx);

        // The tournament on the board is tracked; the season read must not add to that graph.
        var open = await repository.GetByIdAsync(mondayId);
        Assert.NotNull(open);
        Assert.Single(ctx.ChangeTracker.Entries<Tournament>());

        var history = await repository.GetHistoryAsync();

        Assert.Equal(2, history.Count);
        Assert.Single(ctx.ChangeTracker.Entries<Tournament>()); // still only the open event
        Assert.NotSame(open, history.Single(t => t.Id == mondayId));

        var monday = history.Single(t => t.Name == "Monday");
        Assert.All(monday.Entrants, entrant => Assert.NotNull(entrant.Player));
        var match = Assert.Single(monday.Matches);
        Assert.Equal("Alice Anderson", match.Player1Entrant!.Player!.FullName);
        Assert.Equal("Bob Baker", match.Player2Entrant!.Player!.FullName);
    }

    [Fact]
    public async Task ArchivedEventsCountTowardsTheSeason()
    {
        await SeedAsync();

        using var ctx = NewContext();
        var history = await new TournamentRepository(ctx).GetHistoryAsync();

        Assert.Contains(history, tournament => tournament.Name == "Tuesday" && tournament.IsArchived);

        var standings = PlayerHistoryService.BuildStandings(history);
        var alice = standings.Single(row => row.Name == "Alice Anderson");

        Assert.Equal(2, alice.EventsEntered);
        Assert.Equal(2, alice.EventsAttended);
        Assert.Equal(1, alice.MatchesWon);
        Assert.Equal(1, alice.MatchesLost);
        Assert.Equal(2, alice.FieldSize);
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
