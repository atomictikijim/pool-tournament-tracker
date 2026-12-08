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
/// The bracket Display's "Next Up" list: the matches actually ready to start (both players known,
/// nothing played), in the order the board plays them, following the board as matches start, finish
/// and get given tables. Placeholder boxes for later rounds must stay off it, and the ring/chip boards
/// (which have their own Next Up) must not get a second one. Real view-model/state wiring over SQLite,
/// like BracketAutoClearTests.
/// </summary>
public class DisplayNextUpTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-nextup-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public DisplayNextUpTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private sealed class Fixture : IDisposable
    {
        public required PoolTournamentDbContext Context { get; init; }
        public required TournamentStateService State { get; init; }
        public required TournamentViewModel ViewModel { get; init; }
        public required DisplayWindowViewModel Display { get; init; }
        public void Dispose() => Context.Dispose();
    }

    private async Task<Fixture> BuildAsync(int playerCount = 4)
    {
        var ctx = NewContext();
        var tournamentRepo = new TournamentRepository(ctx);
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        var vm = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);
        var display = new DisplayWindowViewModel(state);

        for (var i = 1; i <= playerCount; i++)
        {
            await playerRepo.AddAsync(new Player { FirstName = "Player", LastName = i.ToString() });
        }

        await vm.InitializeAsync();
        return new Fixture { Context = ctx, State = state, ViewModel = vm, Display = display };
    }

    private static async Task<Tournament> CreateAsync(
        Fixture f, string name, TournamentFormat format = TournamentFormat.SingleElimination, int tables = 4)
    {
        f.ViewModel.NewTournamentName = name;
        f.ViewModel.NewTournamentFormat = format;
        f.ViewModel.NewTournamentTableCount = tables;
        foreach (var candidate in f.ViewModel.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)f.ViewModel.CreateTournamentCommand).ExecuteAsync(null);
        return f.State.ActiveTournament!;
    }

    [Fact]
    public async Task NextUpListsTheBoardsReadyMatches_InPlayOrder_AndFollowsThem()
    {
        using var f = await BuildAsync();
        var state = f.State;
        var vm = f.ViewModel;
        var display = f.Display;
        var tournament = await CreateAsync(f, "Next up singles");

        // A four-player bracket: both semifinals are ready, the final is still a TBD box.
        Assert.True(display.HasNextUp);
        Assert.Equal(2, display.NextUpCount);
        Assert.Equal(2, display.NextUp.Count);
        Assert.All(display.NextUp, row => Assert.False(row.HasNumber)); // no numbered board
        Assert.All(display.NextUp, row => Assert.Equal("Semifinals", row.RoundTitle));
        Assert.All(display.NextUp, row => Assert.Equal("table to pick", row.TableText));
        Assert.Equal(
            state.Rounds.SelectMany(r => r.Matches).Where(m => m.IsStartable).Select(m => $"{m.Player1Name} vs {m.Player2Name}"),
            display.NextUp.Select(r => r.Description));

        // A table picked (but not started) shows on the call: "Round 1 · Table 2".
        var first = state.Rounds.First().Matches[0];
        var table2 = tournament.Tables.Single(t => t.Label == "Table 2");
        first.SelectedTableId = table2.Id;
        await state.TableAssignmentSave;

        var picked = display.NextUp.Single(r => r.Description == $"{first.Player1Name} vs {first.Player2Name}");
        Assert.Equal("Table 2", picked.TableLabel);
        Assert.Equal("Semifinals  ·  Table 2", picked.Detail);

        // Starting it takes it off Next Up; finishing it leaves one semifinal, then the final.
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first);
        Assert.Equal(1, display.NextUpCount);

        first.Match!.Player1Score = 5;
        first.Match.Player2Score = 1;
        await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(first);

        var second = state.Rounds.First().Matches.Single(m => m.IsStartable);
        second.Match!.TableId = tournament.Tables[0].Id;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(second);
        Assert.Equal(0, display.NextUpCount);
        Assert.False(display.HasNextUp);

        second.Match.Player1Score = 5;
        second.Match.Player2Score = 3;
        await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(second);

        // Both semifinals are in: the final is the only match left, and it is now ready to call.
        Assert.Equal(1, display.NextUpCount);
        var final = Assert.Single(display.NextUp);
        Assert.Equal("Final", final.RoundTitle);
        Assert.DoesNotContain("TBD", final.Description);
    }

    [Fact]
    public async Task OnANumberedBoard_NextUpIsInPrintedMatchNumberOrder()
    {
        using var f = await BuildAsync(playerCount: 8);
        var display = f.Display;

        await CreateAsync(f, "Next up modified", TournamentFormat.ModifiedSingleElimination);

        Assert.Equal(4, display.NextUpCount); // the four first-round boxes
        Assert.All(display.NextUp, row => Assert.True(row.HasNumber));
        Assert.Equal(new int?[] { 1, 2, 3, 4 }, display.NextUp.Select(row => row.Number));
        Assert.Equal(new[] { "M1", "M2", "M3", "M4" }, display.NextUp.Select(row => row.NumberLabel));
        // All four are the opening stage of the bracket, whatever the board calls that round.
        Assert.Single(display.NextUp.Select(row => row.RoundTitle).Distinct());
        Assert.All(display.NextUp, row => Assert.StartsWith(row.RoundTitle + "  ·  ", row.Detail));
    }

    [Fact]
    public async Task NextUpIsHiddenForBoardsThatHaveTheirOwn()
    {
        using var f = await BuildAsync();
        var display = f.Display;

        await CreateAsync(f, "Next up ring", TournamentFormat.RingGame, tables: 0);

        Assert.False(display.HasNextUp);
        Assert.Equal(0, display.NextUpCount);
        Assert.Empty(display.NextUp);
    }

    [Fact]
    public async Task MoreReadyMatchesThanTheStripShows_AreCountedInTheMoreLine()
    {
        using var f = await BuildAsync(playerCount: 16);
        var display = f.Display;

        await CreateAsync(f, "Next up overflow");

        // A sixteen-player bracket opens with eight ready matches; the projector strip shows six
        // cards and says how many more are waiting.
        Assert.Equal(8, display.NextUpCount);
        Assert.Equal(6, display.NextUp.Count);
        Assert.True(display.HasNextUpMore);
        Assert.Equal("and 2 more waiting", display.NextUpMoreLine);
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
