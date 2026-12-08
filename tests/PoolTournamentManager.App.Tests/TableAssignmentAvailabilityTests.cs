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

    [Fact]
    public async Task StartingAMatch_OnATableAnotherUnstartedMatchHasPicked_IsRefused()
    {
        using var f = await BuildTournamentAsync("Test Start Exclusivity");
        var state = f.State;
        var vm = f.ViewModel;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var first = round1.Matches[0];
        var second = round1.Matches[1];
        var table1 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 1");

        // A duplicate pick of the kind v0.65 could leave behind: both boxes hold Table 1 even
        // though only one of them can play on it.
        first.Match!.TableId = table1.Id;
        second.Match!.TableId = table1.Id;

        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first);

        Assert.Equal(MatchStatus.Scheduled, first.Match.Status);
        Assert.Null(first.Match.StartedAtUtc);
        Assert.Equal(TournamentStatus.NotStarted, state.ActiveTournament.Status);
        Assert.Contains("Table 1", vm.StatusMessage);
        Assert.Contains("already picked for", vm.StatusMessage);

        // Releasing the other box's pick frees the table, and the same Start then goes through -
        // so the refusal is the rule, not a broken command.
        await ((IAsyncRelayCommand)vm.ClearTableAssignmentCommand).ExecuteAsync(second);
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first);

        Assert.Equal(MatchStatus.InProgress, first.Match.Status);
        Assert.NotNull(first.Match.StartedAtUtc);
    }

    [Fact]
    public async Task StartingAMatch_OnATableAMatchInProgressHolds_IsRefused()
    {
        using var f = await BuildTournamentAsync("Test Start In Use");
        var state = f.State;
        var vm = f.ViewModel;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var first = round1.Matches[0];
        var second = round1.Matches[1];
        var table2 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 2");

        first.SelectedTableId = table2.Id;
        await state.TableAssignmentSave;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first);
        Assert.Equal(MatchStatus.InProgress, first.Match!.Status);

        second.Match!.TableId = table2.Id; // imposed directly, as an old or hand-edited board could
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(second);

        Assert.Equal(MatchStatus.Scheduled, second.Match.Status);
        Assert.Null(second.Match.StartedAtUtc);
        Assert.Equal("Table 2 is already in use by another match.", vm.StatusMessage);
    }

    [Fact]
    public async Task ClearingAPreRoundPick_ReleasesTheTableToEveryOtherBox()
    {
        using var f = await BuildTournamentAsync("Test Clear Table Pick");
        var state = f.State;
        var vm = f.ViewModel;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var first = round1.Matches[0];
        var second = round1.Matches[1];
        var table2 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 2");

        first.SelectedTableId = table2.Id;
        await state.TableAssignmentSave;
        Assert.DoesNotContain(second.AvailableTables, t => t.Id == table2.Id);

        await ((IAsyncRelayCommand)vm.ClearTableAssignmentCommand).ExecuteAsync(first);

        Assert.Null(first.Match!.TableId);
        Assert.False(first.HasSelectedTable);
        Assert.Contains(second.AvailableTables, t => t.Id == table2.Id);
        Assert.Contains("Table 2 cleared", vm.StatusMessage);

        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(state.ActiveTournament.Id);
        Assert.Null(reloaded!.Matches.Single(m => m.Id == first.Match.Id).TableId);
    }

    [Fact]
    public async Task MovingAMatchThatIsAlreadyRunning_ChangesItsTable_AndFreesTheOldOne()
    {
        using var f = await BuildTournamentAsync("Test Move Running Match");
        var state = f.State;
        var vm = f.ViewModel;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var first = round1.Matches[0];
        var table1 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 1");
        var table2 = state.ActiveTournament.Tables.Single(t => t.Label == "Table 2");

        first.SelectedTableId = table1.Id;
        await state.TableAssignmentSave;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first);

        var running = state.Rounds.SelectMany(r => r.Matches).Single(m => m.IsInProgress);
        var startedAt = running.Match!.StartedAtUtc;
        Assert.Equal("Table 1", running.TableLabel);

        // What the in-progress picker does when the director moves the match.
        running.SelectedTableId = table2.Id;
        await state.TableAssignmentSave;

        Assert.Equal(table2.Id, running.Match.TableId);
        Assert.Equal("Table 2", running.TableLabel);
        Assert.Equal(MatchStatus.InProgress, running.Match.Status);
        Assert.Equal(startedAt, running.Match.StartedAtUtc);

        var waiting = state.Rounds.SelectMany(r => r.Matches).Single(m => m.IsStartable);
        Assert.Contains(waiting.AvailableTables, t => t.Id == table1.Id);
        Assert.DoesNotContain(waiting.AvailableTables, t => t.Id == table2.Id);

        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(state.ActiveTournament.Id);
        var reloadedMatch = reloaded!.Matches.Single(m => m.Id == running.Match.Id);
        Assert.Equal(table2.Id, reloadedMatch.TableId);
        Assert.Equal(MatchStatus.InProgress, reloadedMatch.Status);
    }

    [Fact]
    public async Task ReopeningAFinishedMatch_ReleasesATableAnotherMatchHasPickedSince()
    {
        using var f = await BuildTournamentAsync("Test Reopen Releases Table");
        var state = f.State;
        var vm = f.ViewModel;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var first = round1.Matches[0];
        var table1 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 1");

        first.SelectedTableId = table1.Id;
        await state.TableAssignmentSave;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first);
        first.Match!.Player1Score = 5;
        first.Match.Player2Score = 3;
        await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(first);
        Assert.Equal(MatchStatus.Completed, first.Match.Status);

        // Finishing freed Table 1, and the other first-round box was given it before the correction.
        var other = state.Rounds.Single(r => r.RoundNumber == 1)
            .Matches.Single(m => m.Match is not null && m.Match.Id != first.Match.Id);
        Assert.True(other.IsStartable);
        other.Match!.TableId = table1.Id;

        await ((IAsyncRelayCommand)vm.ReopenMatchCommand).ExecuteAsync(first);

        Assert.Null(first.Match.TableId);
        Assert.Equal(table1.Id, other.Match.TableId);
        Assert.Contains("back without one", vm.StatusMessage);

        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(state.ActiveTournament.Id);
        Assert.Null(reloaded!.Matches.Single(m => m.Id == first.Match.Id).TableId);
        Assert.Equal(table1.Id, reloaded.Matches.Single(m => m.Id == other.Match.Id).TableId);
    }

    [Fact]
    public async Task ReopeningAFinishedMatch_KeepsItsTable_WhenNoOtherMatchHoldsIt()
    {
        using var f = await BuildTournamentAsync("Test Reopen Keeps Table");
        var state = f.State;
        var vm = f.ViewModel;

        var round1 = state.Rounds.Single(r => r.RoundNumber == 1);
        var first = round1.Matches[0];
        var table3 = state.ActiveTournament!.Tables.Single(t => t.Label == "Table 3");

        first.SelectedTableId = table3.Id;
        await state.TableAssignmentSave;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(first);
        first.Match!.Player1Score = 5;
        first.Match.Player2Score = 2;
        await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(first);

        await ((IAsyncRelayCommand)vm.ReopenMatchCommand).ExecuteAsync(first);

        // The table was free, so the reopened match keeps the table it played on as its history.
        Assert.Equal(table3.Id, first.Match.TableId);
        Assert.DoesNotContain("back without one", vm.StatusMessage);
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
