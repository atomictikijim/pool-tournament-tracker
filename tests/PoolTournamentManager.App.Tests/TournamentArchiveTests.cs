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
/// Archiving from the Tournament tab: the tournament leaves the worked list (and the board) but
/// keeps its bracket and every result, only shows up under the Archived status filter, and restores
/// to exactly the rows it had. These use the real SQLite-backed view model, like the status-filter
/// tests, because the point is the persisted flag plus the live collection view - not a fake.
/// </summary>
public class TournamentArchiveTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-archive-vm-{Guid.NewGuid():N}.db");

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

    private sealed class Fixture : IDisposable
    {
        public required PoolTournamentDbContext Context { get; init; }
        public required TournamentRepository Repository { get; init; }
        public required TournamentStateService State { get; init; }
        public required TournamentViewModel ViewModel { get; init; }
        public void Dispose() => Context.Dispose();
    }

    private async Task<Fixture> NewViewModelAsync()
    {
        var context = NewContext();
        var repository = new TournamentRepository(context);
        var state = new TournamentStateService(repository);
        var vm = new TournamentViewModel(
            repository, new PlayerRepository(context), new TeamRepository(context),
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);

        foreach (var fullName in new[] { "Alice Anderson", "Ben Baker" })
        {
            var parts = fullName.Split(' ');
            await new PlayerRepository(context).AddAsync(new Player { FirstName = parts[0], LastName = parts[1] });
        }

        await vm.InitializeAsync();
        return new Fixture { Context = context, Repository = repository, State = state, ViewModel = vm };
    }

    private static async Task<Tournament> CreateAsync(TournamentViewModel vm, string name)
    {
        vm.NewTournamentName = name;
        vm.NewTournamentTableCount = 1;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);
        return vm.State.ActiveTournament!;
    }

    [Fact]
    public async Task ArchivingTheTournamentOnTheBoard_PutsItAway_ButKeepsEveryResult()
    {
        using var f = await NewViewModelAsync();
        var tournament = await CreateAsync(f.ViewModel, "Archive night");
        var matchIds = tournament.Matches.Select(m => m.Id).OrderBy(id => id).ToList();
        var entrantIds = tournament.Entrants.Select(e => e.Id).OrderBy(id => id).ToList();

        await f.ViewModel.ArchiveTournamentAsync(f.ViewModel.SelectedTournamentSummary!);

        // Off the board (and therefore off the Display), and out of the selection.
        Assert.Null(f.ViewModel.State.ActiveTournament);
        Assert.Empty(f.ViewModel.State.Rounds);
        Assert.Null(f.ViewModel.SelectedTournamentSummary);
        Assert.Contains("Archived", f.ViewModel.StatusMessage);

        // Still in the database, with the same bracket and entrants - nothing was deleted or rebuilt.
        using var fresh = NewContext();
        var archived = await new TournamentRepository(fresh).GetByIdAsync(tournament.Id);
        Assert.NotNull(archived);
        Assert.True(archived!.IsArchived);
        Assert.NotNull(archived.ArchivedAtUtc);
        Assert.Equal(matchIds, archived.Matches.Select(m => m.Id).OrderBy(id => id).ToList());
        Assert.Equal(entrantIds, archived.Entrants.Select(e => e.Id).OrderBy(id => id).ToList());
        Assert.NotEmpty(archived.Bracket!.Nodes);
    }

    [Fact]
    public async Task ArchivedTournaments_AreLeftOutOfAllAndStatus_AndShownUnderArchived()
    {
        using var f = await NewViewModelAsync();
        var kept = await CreateAsync(f.ViewModel, "Kept");
        var putAway = await CreateAsync(f.ViewModel, "Put away");

        var row = f.ViewModel.State.Tournaments.Single(t => t.Id == putAway.Id);
        await f.ViewModel.ArchiveTournamentAsync(row);

        f.ViewModel.TournamentStatusFilter = TournamentViewModel.StatusFilterAll;
        var all = f.ViewModel.TournamentsView.Cast<Tournament>().Select(t => t.Name).ToList();
        Assert.Equal(new[] { "Kept" }, all);

        // A status filter excludes archived rows too - they are only ever under Archived.
        f.ViewModel.TournamentStatusFilter = TournamentViewModel.StatusFilterNotStarted;
        Assert.Equal(new[] { "Kept" }, f.ViewModel.TournamentsView.Cast<Tournament>().Select(t => t.Name));

        f.ViewModel.TournamentStatusFilter = TournamentViewModel.StatusFilterArchived;
        var archived = f.ViewModel.TournamentsView.Cast<Tournament>().ToList();
        Assert.Single(archived);
        Assert.Equal(putAway.Id, archived[0].Id);
        Assert.Equal("Put away", archived[0].Name);

        // Both rows are still loaded; the filter is only a view over the one list.
        Assert.Equal(2, f.ViewModel.State.Tournaments.Count);
        Assert.Equal(kept.Id, f.ViewModel.State.Tournaments.Single(t => !t.IsArchived).Id);
    }

    [Fact]
    public async Task Restoring_BringsItBackIntoTheWorkingList_WithTheSameBracketAndNoRebuild()
    {
        using var f = await NewViewModelAsync();
        var tournament = await CreateAsync(f.ViewModel, "Back again");
        var matchIds = tournament.Matches.Select(m => m.Id).OrderBy(id => id).ToList();

        await f.ViewModel.ArchiveTournamentAsync(f.ViewModel.State.Tournaments.Single(t => t.Id == tournament.Id));

        f.ViewModel.TournamentStatusFilter = TournamentViewModel.StatusFilterArchived;
        var archived = f.ViewModel.TournamentsView.Cast<Tournament>().Single();

        await f.ViewModel.RestoreTournamentAsync(archived);

        // Restored straight back into view: the Archived filter would hide it the moment it came back.
        Assert.Equal(TournamentViewModel.StatusFilterAll, f.ViewModel.TournamentStatusFilter);
        Assert.Same(f.ViewModel.State.Tournaments.Single(t => t.Id == tournament.Id), f.ViewModel.SelectedTournamentSummary);
        Assert.Contains("Restored", f.ViewModel.StatusMessage);

        // The selection it re-armed loads it back onto the board (the setter's board load is async).
        for (var i = 0; i < 100 && f.ViewModel.State.ActiveTournament?.Id != tournament.Id; i++)
        {
            await Task.Delay(10);
        }

        Assert.Equal(tournament.Id, f.ViewModel.State.ActiveTournament?.Id);
        Assert.Equal(matchIds, f.ViewModel.State.ActiveTournament!.Matches.Select(m => m.Id).OrderBy(id => id).ToList());

        using var fresh = NewContext();
        var restored = await new TournamentRepository(fresh).GetByIdAsync(tournament.Id);
        Assert.False(restored!.IsArchived);
        Assert.Null(restored.ArchivedAtUtc);
        Assert.Equal(matchIds, restored.Matches.Select(m => m.Id).OrderBy(id => id).ToList());
        Assert.NotEmpty(restored.Bracket!.Nodes);
    }

    [Fact]
    public async Task TheArchiveAndRestoreActionsFollowTheSelection()
    {
        using var f = await NewViewModelAsync();
        Assert.False(f.ViewModel.CanArchiveSelectedTournament);
        Assert.False(f.ViewModel.CanRestoreSelectedTournament);

        var tournament = await CreateAsync(f.ViewModel, "Actions");
        Assert.True(f.ViewModel.CanArchiveSelectedTournament);
        Assert.False(f.ViewModel.CanRestoreSelectedTournament);

        await f.ViewModel.ArchiveTournamentAsync(f.ViewModel.SelectedTournamentSummary!);
        Assert.False(f.ViewModel.CanArchiveSelectedTournament);

        var archived = f.ViewModel.State.Tournaments.Single(t => t.Id == tournament.Id);
        f.ViewModel.SelectedTournamentSummary = archived;

        Assert.False(f.ViewModel.CanArchiveSelectedTournament);
        Assert.True(f.ViewModel.CanRestoreSelectedTournament);
        // An archived event is out of the working list, so it can't be reopened for a settings
        // rebuild either - restore it first.
        Assert.False(f.ViewModel.CanEditSelectedTournament);

        await Task.Delay(50); // let the selection's async board load settle before the context goes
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
