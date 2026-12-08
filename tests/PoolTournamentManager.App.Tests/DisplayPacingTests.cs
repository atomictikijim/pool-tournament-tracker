using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Display's running-late line: it reads this event's own played matches (so the average is the
/// room's, not a generic time limit), projects across the tables, and - for a round with a published
/// schedule - says how far past that round's sudden-death time the projection lands.
/// </summary>
public class DisplayPacingTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-pacing-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() => new(
        new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public DisplayPacingTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private static async Task<TournamentStateService> BuildAsync(PoolTournamentDbContext ctx, int entrants)
    {
        var tournamentRepo = new TournamentRepository(ctx);
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        var vm = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);

        for (var i = 1; i <= entrants; i++)
        {
            await playerRepo.AddAsync(new Player { FirstName = $"P{i:00}", LastName = "Pace" });
        }

        await vm.InitializeAsync();
        vm.NewTournamentName = "Pace night";
        vm.NewTournamentFormat = TournamentFormat.ModifiedSingleElimination;
        vm.NewTournamentTableCount = 4;
        foreach (var candidate in vm.EntrantCandidates.Take(entrants))
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);
        return state;
    }

    [Fact]
    public async Task TheDisplayProjectsAFinishFromTheGamesActuallyPlayed()
    {
        using var ctx = NewContext();
        var state = await BuildAsync(ctx, 8);

        var tournament = state.ActiveTournament!;
        var startsAt = new DateTime(2026, 3, 14, 9, 0, 0);
        tournament.SuddenDeathMinutes = 120;
        tournament.RoundSchedule.Add(new RoundScheduleEntry
        {
            TournamentId = tournament.Id,
            Side = BracketSide.Winners,
            RoundNumber = 1,
            StartsAtLocal = startsAt
        });

        // Two of the four first-round matches have been played: 20 and 40 minutes, so 30 a match. The
        // other two are still to play across four tables.
        var roundOne = tournament.Bracket!.Nodes
            .Where(n => n.Side == BracketSide.Winners && n.RoundNumber == 1)
            .Select(n => n.Match!)
            .ToList();
        roundOne[0].Status = MatchStatus.Completed;
        roundOne[0].StartedAtUtc = startsAt;
        roundOne[0].FinishedAtUtc = startsAt.AddMinutes(20);
        roundOne[1].Status = MatchStatus.Completed;
        roundOne[1].StartedAtUtc = startsAt.AddMinutes(20);
        roundOne[1].FinishedAtUtc = startsAt.AddMinutes(60);
        state.RebuildRounds();

        // 11:10 - two matches left, one wave on four tables (30 minutes), so 11:40. The round's sudden
        // death is 11:00, so the board is projecting 40 minutes late.
        var now = new DateTime(2026, 3, 14, 11, 10, 0);
        var display = new DisplayWindowViewModel(state, () => now);

        Assert.True(display.HasPacing);
        Assert.True(display.IsPacingLate);
        Assert.Contains("30 min a match", display.PacingLine);
        Assert.Contains("2 matches left on 4 tables", display.PacingLine);
        Assert.Contains("11:40 AM", display.PacingLine);
        Assert.Contains("running 40 min late", display.PacingLine);
    }

    [Fact]
    public async Task BeforeAnythingHasBeenPlayed_ThereIsNoPaceLine()
    {
        using var ctx = NewContext();
        var state = await BuildAsync(ctx, 8);

        var display = new DisplayWindowViewModel(state, () => new DateTime(2026, 3, 14, 9, 30, 0));

        Assert.False(display.HasPacing);
        Assert.False(display.IsPacingLate);
        Assert.Equal(string.Empty, display.PacingLine);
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
