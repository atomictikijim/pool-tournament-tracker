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
/// Matches are called by the number printed on the bracket, so the number has to travel to the two
/// places a director reads it from: the Display window's "Now Playing" cards (one per table) and the
/// live box on the Tournament tab, which names the table the match is running on.
/// </summary>
public class CallByNumberTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-callbynumber-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public CallByNumberTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private static async Task<(TournamentViewModel tournament, DisplayWindowViewModel display, TournamentStateService state)>
        BuildAsync(PoolTournamentDbContext ctx, TournamentFormat format, int entrants, int tables)
    {
        var tournamentRepo = new TournamentRepository(ctx);
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        var vm = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);
        var display = new DisplayWindowViewModel(state);

        for (var i = 1; i <= entrants; i++)
        {
            await playerRepo.AddAsync(new Player { FirstName = $"P{i:00}", LastName = "Seed" });
        }

        await vm.InitializeAsync();
        vm.NewTournamentName = "Call By Number";
        vm.NewTournamentFormat = format;
        vm.NewTournamentTableCount = tables;
        foreach (var candidate in vm.EntrantCandidates.Take(entrants))
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);
        return (vm, display, state);
    }

    [Fact]
    public async Task NowPlayingAndTheRunningBox_NameTheMatchByItsNumber()
    {
        using var ctx = NewContext();
        var (vm, display, state) = await BuildAsync(ctx, TournamentFormat.ModifiedSingleElimination, 16, 4);

        // Start the second grouping's first round-1 match (number 5) on the third table.
        var row = state.Rounds
            .Single(r => r.Side == BracketSide.Winners && r.RoundNumber == 1)
            .Matches.Single(m => m.ApaMatchNumber == 5);
        row.Match!.TableId = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 3").Id;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row);

        var card = display.TableAssignments.Single(c => c.Table.Label == "Table 3");
        Assert.True(card.HasMatchNumber);
        Assert.Equal("Match 5", card.MatchNumberText);
        Assert.Contains(" vs ", card.StatusText);

        // A free table shows no number at all.
        var free = display.TableAssignments.Single(c => c.Table.Label == "Table 1");
        Assert.False(free.HasMatchNumber);
        Assert.Equal(string.Empty, free.MatchNumberText);
        Assert.Equal("Open", free.StatusText);

        // The operator's live box names the table next to the clock, on the same card as the number.
        var running = state.Rounds
            .Single(r => r.Side == BracketSide.Winners && r.RoundNumber == 1)
            .Matches.Single(m => m.ApaMatchNumber == 5);
        Assert.True(running.IsInProgress);
        Assert.Equal("Table 3", running.TableLabel);
        Assert.True(running.HasTableLabel);
    }

    [Fact]
    public async Task FormatsWithoutANumberedBoard_ShowNoMatchNumber()
    {
        using var ctx = NewContext();
        var (vm, display, state) = await BuildAsync(ctx, TournamentFormat.SingleElimination, 4, 2);

        var row = state.Rounds.Single(r => r.RoundNumber == 1).Matches.First(m => m.IsStartable);
        row.Match!.TableId = state.ActiveTournament!.Tables[0].Id;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row);

        var card = display.TableAssignments.First(c => c.CurrentMatch is not null);
        Assert.False(card.HasMatchNumber);
        Assert.Equal(string.Empty, card.MatchNumberText);

        // The table line on the box still names the table - only the number is format-specific.
        Assert.Equal(state.ActiveTournament.Tables[0].Label, card.CurrentMatch!.TableLabel);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
