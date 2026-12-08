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
/// Locking a finished tournament through the real view-model: the lock is offered only once the event
/// is Completed, it survives a reload, it hides and refuses the corrections a finished board still
/// offers (a reopened result, a corrected date), and only an explicitly confirmed Unlock lifts it.
/// </summary>
public class TournamentLockTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-lock-vm-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public TournamentLockTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private sealed class RecordingConfirmation : IUserConfirmation
    {
        public bool Answer { get; set; } = true;
        public List<(string Message, string Title)> Prompts { get; } = new();

        public bool Confirm(string message, string title)
        {
            Prompts.Add((message, title));
            return Answer;
        }
    }

    private sealed class Fixture : IDisposable
    {
        public required PoolTournamentDbContext Context { get; init; }
        public required TournamentViewModel ViewModel { get; init; }
        public required RecordingConfirmation Confirmation { get; init; }
        public void Dispose() => Context.Dispose();
    }

    /// <summary>Creates a two-player event and plays its only match, so the tournament is Completed
    /// and its single match is one a director could normally reopen.</summary>
    private async Task<Fixture> CreateFinishedFinalAsync()
    {
        var context = NewContext();
        var repo = new TournamentRepository(context);
        var players = new PlayerRepository(context);
        var teams = new TeamRepository(context);
        var state = new TournamentStateService(repo);
        var confirmation = new RecordingConfirmation();

        foreach (var name in new[] { "Alice Anderson", "Ben Baker" })
        {
            var parts = name.Split(' ');
            await players.AddAsync(new Player { FirstName = parts[0], LastName = parts[1] });
        }

        var vm = new TournamentViewModel(
            repo, players, teams,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state, confirmation);

        await vm.InitializeAsync();
        vm.NewTournamentName = "Lock test";
        vm.NewTournamentTableCount = 1;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);

        var row = state.Rounds.SelectMany(r => r.Matches).Single(m => m.Match is { IsBye: false });
        row.Match!.TableId = state.ActiveTournament!.Tables[0].Id;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row);
        row.Match.Player1Score = 5;
        row.Match.Player2Score = 2;
        await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(row);

        Assert.Equal(TournamentStatus.Completed, state.ActiveTournament!.Status);
        return new Fixture { Context = context, ViewModel = vm, Confirmation = confirmation };
    }

    private static MatchRowViewModel PlayedRow(TournamentStateService state) =>
        state.Rounds.SelectMany(r => r.Matches).Single(m => m.Match is not null && !m.Match.IsBye);

    [Fact]
    public async Task LockingAFinishedTournament_MakesItsResultAndDateReadOnly()
    {
        using var f = await CreateFinishedFinalAsync();
        var vm = f.ViewModel;
        var tournament = vm.State.ActiveTournament!;

        Assert.True(vm.CanLockActiveTournament);
        Assert.False(vm.CanUnlockActiveTournament);

        await ((IAsyncRelayCommand)vm.LockTournamentCommand).ExecuteAsync(null);

        Assert.True(tournament.IsLocked);
        Assert.NotNull(tournament.LockedAtUtc);
        Assert.True(vm.IsActiveTournamentLocked);
        Assert.False(vm.CanChangeActiveTournament);
        Assert.True(vm.CanUnlockActiveTournament);
        Assert.False(vm.CanLockActiveTournament);
        Assert.Contains("Locked", vm.SelectedTournamentSummary!.StatusLabel);
        Assert.False(PlayedRow(vm.State).CanReopen);

        // The lock is on the row, not in memory only.
        using (var ctx = NewContext())
        {
            var reloaded = (await new TournamentRepository(ctx).GetByIdAsync(tournament.Id))!;
            Assert.True(reloaded.IsLocked);
            Assert.NotNull(reloaded.LockedAtUtc);
        }

        // The event date is a record of the finished event too: it stays as it was. (The create form
        // fills in today's date, so a different day is what proves the save did not land.)
        Assert.Same(tournament, vm.State.ActiveTournament);
        Assert.True(vm.State.ActiveTournament!.IsLocked);
        var dateBefore = tournament.EventDate;
        vm.ActiveTournamentEventDateText = "12/9/2026";
        await ((IAsyncRelayCommand)vm.SaveEventDateCommand).ExecuteAsync(null);
        Assert.Equal(dateBefore, tournament.EventDate);
        Assert.Contains("locked", vm.StatusMessage!);
    }

    [Fact]
    public async Task Unlock_AsksFirst_AndOnlyAConfirmedAnswerRestoresEditing()
    {
        using var f = await CreateFinishedFinalAsync();
        var vm = f.ViewModel;
        var tournament = vm.State.ActiveTournament!;

        await ((IAsyncRelayCommand)vm.LockTournamentCommand).ExecuteAsync(null);
        Assert.Single(f.Confirmation.Prompts);

        f.Confirmation.Answer = false;
        await ((IAsyncRelayCommand)vm.UnlockTournamentCommand).ExecuteAsync(null);
        Assert.True(tournament.IsLocked);
        Assert.Equal(2, f.Confirmation.Prompts.Count);

        f.Confirmation.Answer = true;
        await ((IAsyncRelayCommand)vm.UnlockTournamentCommand).ExecuteAsync(null);

        Assert.False(tournament.IsLocked);
        Assert.Null(tournament.LockedAtUtc);
        Assert.False(vm.IsActiveTournamentLocked);
        Assert.True(vm.CanChangeActiveTournament);
        Assert.True(PlayedRow(vm.State).CanReopen);

        // The date can be written again now, which is the point of an explicit unlock.
        vm.ActiveTournamentEventDateText = "12/9/2026";
        await ((IAsyncRelayCommand)vm.SaveEventDateCommand).ExecuteAsync(null);
        Assert.Equal(new DateOnly(2026, 12, 9), tournament.EventDate);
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
