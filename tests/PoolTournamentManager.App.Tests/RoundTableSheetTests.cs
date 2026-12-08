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
/// The Tournament tab's round table sheet: the live round's unfinished matches in match order, with
/// a table picker and Start on each, and a strip of every table's free/picked/live state. Uses the
/// real TournamentViewModel/StateService wiring over real SQLite (the same pattern as
/// TableAssignmentAvailabilityTests), because the sheet is derived from the rebuilt board and has to
/// follow it - a pick, a start and a finished round all have to change what the sheet shows.
/// </summary>
public class RoundTableSheetTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-roundsheet-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public RoundTableSheetTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private sealed class Fixture : IDisposable
    {
        public required PoolTournamentDbContext Context { get; init; }
        public required TournamentStateService State { get; init; }
        public required TournamentViewModel ViewModel { get; init; }

        public void Dispose() => Context.Dispose();
    }

    private async Task<Fixture> BuildTournamentAsync(
        string name, TournamentFormat format = TournamentFormat.SingleElimination, int tables = 4)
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

        foreach (var fullName in new[] { "Alice Anderson", "Ben Baker", "Cara Chen", "Dan Diaz" })
        {
            var parts = fullName.Split(' ');
            await playerRepo.AddAsync(new Player { FirstName = parts[0], LastName = parts[1] });
        }

        await vm.InitializeAsync();

        vm.NewTournamentName = name;
        vm.NewTournamentFormat = format;
        vm.NewTournamentTableCount = tables;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);

        return new Fixture { Context = ctx, State = state, ViewModel = vm };
    }

    [Fact]
    public async Task TheSheetListsTheLiveRoundsMatchesInMatchOrder_AndFollowsAPick()
    {
        using var f = await BuildTournamentAsync("Test Round Sheet");
        var state = f.State;
        var vm = f.ViewModel;
        var sheet = vm.RoundSheet;

        Assert.NotNull(sheet);
        Assert.Equal("Semifinals", sheet.Title); // a four-player bracket's first round, as the board names it
        Assert.Equal(new[] { "M1", "M2" }, sheet.Matches.Select(r => r.NumberLabel));
        Assert.All(sheet.Matches, r => Assert.True(r.IsStartable));
        Assert.Equal(4, sheet.Tables.Count);
        Assert.All(sheet.Tables, t => Assert.False(t.IsLive || t.IsPicked));
        Assert.Contains("2 to play", sheet.Summary);
        Assert.Contains("4 tables free", sheet.Summary);

        // What the sheet's picker does: the same row the board holds, so it saves on pick as always.
        var table2 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 2");
        var first = sheet.Matches[0];
        first.Match.SelectedTableId = table2.Id;
        await state.TableAssignmentSave;

        var chip = vm.RoundSheet!.Tables.Single(t => t.Label == "Table 2");
        Assert.True(chip.IsPicked);
        Assert.False(chip.IsLive);
        Assert.Contains("picked", chip.Detail);
        Assert.Contains($"{first.Match.Player1Name} vs {first.Match.Player2Name}", chip.Detail);
        Assert.Contains("3 tables free", vm.RoundSheet.Summary);

        // And the pick holds the table against the round's other match, as the board's picker does.
        Assert.DoesNotContain(vm.RoundSheet.Matches[1].Match.AvailableTables, t => t.Id == table2.Id);
    }

    [Fact]
    public async Task StartingFromASheetRow_PutsTheMatchOnItsTable_AndItsChipTurnsLive()
    {
        using var f = await BuildTournamentAsync("Test Round Sheet Start");
        var state = f.State;
        var vm = f.ViewModel;

        var table1 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 1");
        var first = vm.RoundSheet!.Matches[0];
        first.Match.SelectedTableId = table1.Id;
        await state.TableAssignmentSave;

        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first.Match);

        var sheet = vm.RoundSheet!;
        var started = sheet.Matches.Single(r => r.Match.Match!.Id == first.Match.Match!.Id);
        Assert.True(started.IsInProgress);
        Assert.False(started.IsStartable);
        Assert.Equal("Table 1", started.Match.TableLabel);
        Assert.Contains("Table 1", started.TableAndClock);

        var chip = sheet.Tables.Single(t => t.Label == "Table 1");
        Assert.True(chip.IsLive);
        Assert.False(chip.IsPicked);
        Assert.Contains("live", chip.Detail);
        Assert.Contains("1 on a table", sheet.Summary);

        // The table in play is gone from the waiting match's picker, on the sheet as on the board.
        var waiting = sheet.Matches.Single(r => r.IsStartable);
        Assert.DoesNotContain(waiting.Match.AvailableTables, t => t.Id == table1.Id);
    }

    [Fact]
    public async Task TheSheetMovesOnToTheNextRound_OnceTheLiveRoundHasPlayedOut()
    {
        using var f = await BuildTournamentAsync("Test Round Sheet Moves On");
        var state = f.State;
        var vm = f.ViewModel;

        foreach (var tableLabel in new[] { "Table 1", "Table 2" })
        {
            var row = vm.RoundSheet!.Matches.First(r => r.IsStartable);
            var table = state.ActiveTournament!.Tables.Single(t => t.Label == tableLabel);
            row.Match.SelectedTableId = table.Id;
            await state.TableAssignmentSave;
            await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row.Match);
            row.Match.Match!.Player1Score = 5;
            row.Match.Match.Player2Score = 1;
            await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(row.Match);
        }

        var nextRound = state.Rounds.Single(r => r.RoundNumber == 2);
        Assert.NotNull(vm.RoundSheet);
        Assert.Equal(nextRound.Title, vm.RoundSheet!.Title);
        var only = Assert.Single(vm.RoundSheet.Matches);
        Assert.True(only.IsStartable);
        Assert.Equal("M1", only.NumberLabel);
    }

    [Fact]
    public async Task ARoundRobin_GetsASheetForTheRoundTheBoardIsUpTo()
    {
        using var f = await BuildTournamentAsync("Test RR Sheet", TournamentFormat.RoundRobin);
        var vm = f.ViewModel;

        Assert.True(vm.HasRoundSheet);
        Assert.Equal("Round 1", vm.RoundSheet!.Title);
        Assert.Equal(2, vm.RoundSheet.Matches.Count);
        Assert.All(vm.RoundSheet.Matches, r => Assert.True(r.IsStartable));
    }

    [Fact]
    public async Task NoTournament_MeansNoSheet()
    {
        using var ctx = NewContext();
        var repo = new TournamentRepository(ctx);
        var vm = new TournamentViewModel(
            repo, new PlayerRepository(ctx), new TeamRepository(ctx),
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), new TournamentStateService(repo));

        await vm.InitializeAsync();

        Assert.False(vm.HasRoundSheet);
        Assert.Null(vm.RoundSheet);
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
