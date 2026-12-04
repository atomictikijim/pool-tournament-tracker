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
/// Proves the table-picker ComboBox's ItemsSource (MatchRowViewModel.AvailableTables) excludes
/// whichever tables another unfinished match already holds - the one an in-progress match is
/// occupying, and the one a scheduled match has been picked for before its round started - and
/// always lists the rest in numerical order regardless of how the tables happen to come back from
/// the database. Also proves a pick reaches the database as soon as it is made, instead of waiting
/// for Start. Uses the same real-SQLite pattern as BracketFullVisibilityTests since this depends on
/// the real TournamentViewModel/TournamentStateService/RebuildRounds wiring, not just an isolated
/// unit.
public class TableAssignmentAvailabilityTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-tableavail-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public TableAssignmentAvailabilityTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    /// <summary>One context's worth of the app wired up over a fresh four-player, four-table
    /// single-elimination tournament, which gives two first-round matches to assign tables to.</summary>
    private sealed class Fixture : IDisposable
    {
        public required PoolTournamentDbContext Context { get; init; }
        public required TournamentRepository Tournaments { get; init; }
        public required TournamentStateService State { get; init; }
        public required TournamentViewModel ViewModel { get; init; }

        public void Dispose() => Context.Dispose();
    }

    private async Task<Fixture> BuildTournamentAsync(string name)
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
        vm.NewTournamentTableCount = 4;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);

        return new Fixture { Context = ctx, Tournaments = tournamentRepo, State = state, ViewModel = vm };
    }

    [Fact]
    public async Task StartingAMatch_HidesItsTable_AndLeavesTheRestInNumericalOrder()
    {
        using var f = await BuildTournamentAsync("Test Table Availability");
        var state = f.State;
        var vm = f.ViewModel;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        Assert.Equal(2, round1.Matches.Count);

        // Every table is open before anything starts, and already listed in numerical order.
        var firstRow = round1.Matches[0];
        Assert.Equal(
            new[] { "Table 1", "Table 2", "Table 3", "Table 4" },
            firstRow.AvailableTables.Select(t => t.Label));

        // Start the first match on "Table 3" specifically (not first or last in the list), so a
        // naive "hide whatever was last assigned" bug wouldn't accidentally pass this check.
        var table3 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 3");
        firstRow.SelectedTableId = table3.Id;
        await state.TableAssignmentSave;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(firstRow);

        var secondRow = state.Rounds.Single(r => r.RoundNumber == 1).Matches.Single(m => m.IsStartable);
        Assert.Equal(
            new[] { "Table 1", "Table 2", "Table 4" },
            secondRow.AvailableTables.Select(t => t.Label));
    }

    [Fact]
    public async Task PickingATableBeforeTheRoundStarts_SavesItAtOnce_AndHidesItFromTheOtherBox()
    {
        using var f = await BuildTournamentAsync("Test Table Pick Saving");
        var state = f.State;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var firstRow = round1.Matches[0];
        var secondRow = round1.Matches[1];
        var table2 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 2");

        // What the picker's SelectedValue binding does the moment the director chooses a table -
        // no Start, and nothing else on the box touched.
        firstRow.SelectedTableId = table2.Id;
        await state.TableAssignmentSave;

        Assert.Equal(table2.Id, firstRow.Match!.TableId);
        Assert.Equal(string.Empty, state.TableAssignmentError);

        // The table just taken is gone from the other box's picker...
        Assert.DoesNotContain(secondRow.AvailableTables, t => t.Id == table2.Id);
        // ...and still there on the box that took it, which is how its picker shows the pick.
        Assert.Contains(firstRow.AvailableTables, t => t.Id == table2.Id);

        // And the pick is in the database, so reselecting the tournament (which reloads it) keeps
        // it - the whole point of saving on pick rather than on Start.
        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(state.ActiveTournament.Id);
        Assert.Equal(table2.Id, reloaded!.Matches.Single(m => m.Id == firstRow.Match.Id).TableId);
    }

    [Fact]
    public async Task RefreshingThePickers_LeavesTheBoxThatIsStillCommittingItsPick_Alone()
    {
        using var f = await BuildTournamentAsync("Test Table Picker Refresh");
        var state = f.State;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var pickingRow = round1.Matches[0];
        var otherRow = round1.Matches[1];
        var table2 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 2");

        // The picking box's own list as its ComboBox is still holding it mid-pick.
        var pickingListBefore = pickingRow.AvailableTables;

        // Another box takes Table 2 behind the row's back, so a refresh has something to change.
        state.ActiveTournament.Matches.Single(m => m.Id == otherRow.Match!.Id).TableId = table2.Id;

        state.RefreshAvailableTables(pickingRow);

        // The box that is still committing a pick keeps the very list its ComboBox is working
        // with - a new one would make it re-resolve the selection and write the result back.
        Assert.Same(pickingListBefore, pickingRow.AvailableTables);
        Assert.Contains(pickingRow.AvailableTables, t => t.Id == table2.Id);

        // A refresh that is free to touch it does drop the table the other box has taken, so the
        // skip above is sparing the committing box rather than the rule being broken.
        state.RefreshAvailableTables();
        Assert.DoesNotContain(pickingRow.AvailableTables, t => t.Id == table2.Id);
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
