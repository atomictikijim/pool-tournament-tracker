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
/// The round table sheet's "Assign tables" action: every match still to start in the round gets a
/// free table in match order, in one go, through the same boxes the pickers work on - saved once, kept
/// when the tournament is reloaded, and leaving a pick the director already made alone. Uses the real
/// view-model/state-service wiring over SQLite, like RoundTableSheetTests.
/// </summary>
public class AssignRoundTablesTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-assignround-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public AssignRoundTablesTests()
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

    private async Task<Fixture> BuildTournamentAsync(string name, int tables = 4)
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
        vm.NewTournamentFormat = TournamentFormat.SingleElimination;
        vm.NewTournamentTableCount = tables;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);

        return new Fixture { Context = ctx, State = state, ViewModel = vm };
    }

    private static Task AssignAsync(TournamentViewModel vm) =>
        ((IAsyncRelayCommand)vm.AssignRoundTablesCommand).ExecuteAsync(null);

    [Fact]
    public async Task AssignTables_GivesEveryMatchOnTheSheetAFreeTable_InMatchOrder_AndSavesThem()
    {
        using var f = await BuildTournamentAsync("Assign round");
        var state = f.State;
        var vm = f.ViewModel;
        var sheet = vm.RoundSheet!;
        var tournament = state.ActiveTournament!;

        Assert.Equal(2, sheet.Matches.Count); // a four-player bracket's semifinals

        await AssignAsync(vm);

        var table1 = tournament.Tables.Single(t => t.Label == "Table 1");
        var table2 = tournament.Tables.Single(t => t.Label == "Table 2");
        Assert.Equal(table1.Id, sheet.Matches[0].Match.Match!.TableId);
        Assert.Equal(table2.Id, sheet.Matches[1].Match.Match!.TableId);
        Assert.Equal("Table 1", sheet.Matches[0].Match.TableLabel);
        Assert.Equal("Table 2", sheet.Matches[1].Match.TableLabel);
        Assert.All(sheet.Matches, r => Assert.True(r.Match.HasSelectedTable));
        Assert.Contains("Assigned a table to every match", vm.StatusMessage);

        // The sheet's strip follows the assignment: both tables now read as picked, two remain free.
        Assert.True(vm.RoundSheet!.Tables.Single(t => t.Label == "Table 1").IsPicked);
        Assert.False(vm.RoundSheet.Tables.Single(t => t.Label == "Table 1").IsLive);
        Assert.Contains("2 tables free", vm.RoundSheet.Summary);

        // And each pick is in the database, not just on the board.
        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(tournament.Id);
        Assert.Equal(table1.Id, reloaded!.Matches.Single(m => m.Id == sheet.Matches[0].Match.Match!.Id).TableId);
        Assert.Equal(table2.Id, reloaded.Matches.Single(m => m.Id == sheet.Matches[1].Match.Match!.Id).TableId);
    }

    [Fact]
    public async Task APickAlreadyMade_IsKept_AndTheRestFillTheTablesLeft()
    {
        using var f = await BuildTournamentAsync("Assign round keeps picks");
        var state = f.State;
        var vm = f.ViewModel;

        var table3 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 3");
        var picked = vm.RoundSheet!.Matches[0];
        picked.Match.SelectedTableId = table3.Id; // what the row's own picker does
        await state.TableAssignmentSave;

        await AssignAsync(vm);

        Assert.Equal(table3.Id, picked.Match.Match!.TableId);
        Assert.Equal("Table 3", picked.Match.TableLabel);
        // The next free table in order, not one that would shuffle the existing pick.
        Assert.Equal("Table 1", vm.RoundSheet!.Matches[1].Match.TableLabel);
    }

    [Fact]
    public async Task WhenThereAreFewerTablesThanMatches_TheRestWait_AndTheStatusSaysSo()
    {
        using var f = await BuildTournamentAsync("Assign round overflow", tables: 1);
        var vm = f.ViewModel;
        var sheet = vm.RoundSheet!;
        Assert.Equal(2, sheet.Matches.Count);

        await AssignAsync(vm);

        Assert.Single(sheet.Matches, r => r.Match.SelectedTableId is not null);
        Assert.Contains("still waiting for a free table", vm.StatusMessage);
        Assert.Contains("1 still waiting", vm.StatusMessage);
    }

    [Fact]
    public async Task WhenEveryTableIsTaken_NothingIsAssigned_AndTheStatusSaysWhy()
    {
        using var f = await BuildTournamentAsync("Assign round full", tables: 1);
        var vm = f.ViewModel;

        await AssignAsync(vm);       // Table 1 to the first match
        await AssignAsync(vm);       // nothing free for the second

        Assert.Contains("No table assigned", vm.StatusMessage);
        Assert.All(vm.RoundSheet!.Tables, t => Assert.True(t.IsPicked || t.IsLive));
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
