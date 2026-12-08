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
/// The Tournament tab's entry roster: what each entrant has paid, and what happens to the board when
/// one of them leaves. Runs through the real view model and a real SQLite database, because both
/// actions write straight through - a Paid tick is saved on the tick, and a withdrawal records
/// forfeits that have to survive a reload.
/// </summary>
public class EntrantRosterTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-roster-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public EntrantRosterTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private sealed class RecordingConfirmation : IUserConfirmation
    {
        public bool Answer { get; set; }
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
        public required TournamentStateService State { get; init; }
        public required TournamentViewModel ViewModel { get; init; }
        public required RecordingConfirmation Confirmation { get; init; }

        public void Dispose() => Context.Dispose();
    }

    private async Task<Fixture> BuildTournamentAsync(
        string name, TournamentFormat format = TournamentFormat.SingleElimination, decimal entryFee = 10m)
    {
        var ctx = NewContext();
        var tournamentRepo = new TournamentRepository(ctx);
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        var confirmation = new RecordingConfirmation { Answer = true };
        var vm = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state, confirmation);

        foreach (var fullName in new[] { "Alice Anderson", "Ben Baker", "Cara Chen", "Dan Diaz" })
        {
            var parts = fullName.Split(' ');
            await playerRepo.AddAsync(new Player { FirstName = parts[0], LastName = parts[1] });
        }

        await vm.InitializeAsync();

        vm.NewTournamentName = name;
        vm.NewTournamentFormat = format;
        vm.NewTournamentTableCount = 2;
        vm.NewEntryFee = entryFee;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);

        return new Fixture { Context = ctx, State = state, ViewModel = vm, Confirmation = confirmation };
    }

    private async Task<Tournament> ReloadAsync(Guid tournamentId)
    {
        using var ctx = NewContext();
        var stored = await new TournamentRepository(ctx).GetByIdAsync(tournamentId);
        Assert.NotNull(stored);
        return stored!;
    }

    private static async Task StartAsync(Fixture f, MatchRowViewModel row)
    {
        row.SelectedTableId ??= f.State.ActiveTournament!.Tables[0].Id;
        await f.State.TableAssignmentSave;
        await ((IAsyncRelayCommand)f.ViewModel.StartMatchCommand).ExecuteAsync(row);
    }

    [Fact]
    public async Task TheRosterListsTheField_WithWhatIsStillToCollect()
    {
        using var f = await BuildTournamentAsync("Test Roster");

        Assert.True(f.ViewModel.HasEntrantRoster);
        Assert.Equal(4, f.ViewModel.Entrants.Count);
        Assert.Equal(
            new[] { "Alice Anderson", "Ben Baker", "Cara Chen", "Dan Diaz" },
            f.ViewModel.Entrants.Select(r => r.DisplayName).OrderBy(n => n));
        Assert.All(f.ViewModel.Entrants, r => Assert.True(r.CanMarkPaid));
        Assert.All(f.ViewModel.Entrants, r => Assert.False(r.IsPaid));
        Assert.Contains("collected", f.ViewModel.EntrantRosterSummary);
        Assert.Contains("4 unpaid", f.ViewModel.EntrantRosterSummary);
        Assert.Contains("Entries & entry fees", f.ViewModel.EntrantRosterHeader);
    }

    [Fact]
    public async Task TickingPaid_RecordsTheFeeOnTheEntrant_AndSavesItStraightAway()
    {
        using var f = await BuildTournamentAsync("Test Roster Paid");
        var row = f.ViewModel.Entrants[0];

        row.IsPaid = true;
        await f.ViewModel.EntryFeeSave;

        Assert.True(row.IsPaid);
        Assert.Contains("3 unpaid", f.ViewModel.EntrantRosterSummary);
        Assert.Contains("recorded as paid", f.ViewModel.StatusMessage);

        var stored = await ReloadAsync(f.State.ActiveTournament!.Id);
        Assert.Equal(10m, stored.Entrants.Single(e => e.Id == row.Entrant.Id).EntryFeePaid);

        row.IsPaid = false;
        await f.ViewModel.EntryFeeSave;
        stored = await ReloadAsync(f.State.ActiveTournament!.Id);
        Assert.Equal(0m, stored.Entrants.Single(e => e.Id == row.Entrant.Id).EntryFeePaid);
    }

    [Fact]
    public async Task AFreeTournament_HasNothingToMarkPaid()
    {
        using var f = await BuildTournamentAsync("Test Free Roster", entryFee: 0m);

        Assert.All(f.ViewModel.Entrants, r => Assert.False(r.CanMarkPaid));
        Assert.Contains("4 entrants", f.ViewModel.EntrantRosterSummary);
        Assert.DoesNotContain("collected", f.ViewModel.EntrantRosterSummary);
    }

    [Fact]
    public async Task WithdrawingAnEntrant_RecordsTheirMatchesAsForfeits_AndSavesThem()
    {
        using var f = await BuildTournamentAsync("Test Roster Withdraw");
        var row = f.ViewModel.Entrants.Single(r => r.DisplayName == "Alice Anderson");
        Assert.True(row.CanWithdraw);

        await ((IAsyncRelayCommand)f.ViewModel.WithdrawEntrantCommand).ExecuteAsync(row);

        Assert.Contains(f.Confirmation.Prompts, p => p.Message.Contains("recorded as forfeits"));
        Assert.Contains("1 match recorded as forfeit", f.ViewModel.StatusMessage);

        var walkover = f.State.Rounds.SelectMany(r => r.Matches).Single(m => m.IsForfeit);
        Assert.True(walkover.IsComplete);
        Assert.Null(walkover.Match!.Player1Score);
        Assert.Equal("Dan Diaz", walkover.WinnerName); // Alice's first-round opponent takes the walkover

        // The roster came back with the withdrawal on it, and the button that would withdraw again is gone.
        var refreshed = f.ViewModel.Entrants.Single(r => r.Entrant.Id == row.Entrant.Id);
        Assert.True(refreshed.IsWithdrawn);
        Assert.False(refreshed.CanWithdraw);
        Assert.Contains("1 withdrawn", f.ViewModel.EntrantRosterSummary);

        var stored = await ReloadAsync(f.State.ActiveTournament!.Id);
        Assert.True(stored.Entrants.Single(e => e.Id == row.Entrant.Id).IsWithdrawn);
        Assert.True(stored.Matches.Single(m => m.Status == MatchStatus.Completed).IsForfeit);

        // Nothing can be started for them afterwards.
        var attempted = f.State.Rounds.SelectMany(r => r.Matches)
            .FirstOrDefault(m => m.Match is { Status: MatchStatus.Scheduled } && m.Player1Name == "Alice Anderson");
        Assert.Null(attempted);
    }

    [Fact]
    public async Task ReinstatingAnEntrant_PutsThemBackInTheField()
    {
        using var f = await BuildTournamentAsync("Test Roster Reinstate");
        var row = f.ViewModel.Entrants.Single(r => r.DisplayName == "Alice Anderson");
        await ((IAsyncRelayCommand)f.ViewModel.WithdrawEntrantCommand).ExecuteAsync(row);

        var withdrawn = f.ViewModel.Entrants.Single(r => r.Entrant.Id == row.Entrant.Id);
        await ((IAsyncRelayCommand)f.ViewModel.ReinstateEntrantCommand).ExecuteAsync(withdrawn);

        var reinstated = f.ViewModel.Entrants.Single(r => r.Entrant.Id == row.Entrant.Id);
        Assert.False(reinstated.IsWithdrawn);
        Assert.True(reinstated.CanWithdraw);
        Assert.DoesNotContain("withdrawn", f.ViewModel.EntrantRosterSummary);
        Assert.False(
            (await ReloadAsync(f.State.ActiveTournament!.Id)).Entrants.Single(e => e.Id == row.Entrant.Id).IsWithdrawn);
    }

    [Fact]
    public async Task ATie_IsRefusedBeforeItCanBecomeAResult()
    {
        using var f = await BuildTournamentAsync("Test Roster Tie");
        var row = f.State.Rounds.SelectMany(r => r.Matches).First(m => m.IsStartable);
        await StartAsync(f, row);

        row.Match!.Player1Score = 5;
        row.Match.Player2Score = 5;
        await ((IAsyncRelayCommand)f.ViewModel.FinishMatchCommand).ExecuteAsync(row);

        Assert.Equal("A match cannot end in a tie; one player must win.", f.ViewModel.StatusMessage);
        Assert.Equal(MatchStatus.InProgress, row.Match.Status);
    }

    [Fact]
    public async Task ANegativeScore_IsRefused()
    {
        using var f = await BuildTournamentAsync("Test Roster Negative");
        var row = f.State.Rounds.SelectMany(r => r.Matches).First(m => m.IsStartable);
        await StartAsync(f, row);

        row.Match!.Player1Score = -1;
        row.Match.Player2Score = 5;
        await ((IAsyncRelayCommand)f.ViewModel.FinishMatchCommand).ExecuteAsync(row);

        Assert.Equal("A score can't be negative.", f.ViewModel.StatusMessage);
        Assert.Equal(MatchStatus.InProgress, row.Match.Status);
    }

    [Fact]
    public async Task AScoreThatLooksLikeATypo_IsConfirmedBeforeItIsRecorded()
    {
        using var f = await BuildTournamentAsync("Test Roster Typos");
        var row = f.State.Rounds.SelectMany(r => r.Matches).First(m => m.IsStartable);
        await StartAsync(f, row);

        row.Match!.Player1Score = 51;
        row.Match.Player2Score = 3;

        f.Confirmation.Answer = false;
        await ((IAsyncRelayCommand)f.ViewModel.FinishMatchCommand).ExecuteAsync(row);

        Assert.Contains(f.Confirmation.Prompts, p => p.Message.Contains("typo"));
        Assert.Equal(MatchStatus.InProgress, row.Match.Status);

        f.Confirmation.Answer = true;
        await ((IAsyncRelayCommand)f.ViewModel.FinishMatchCommand).ExecuteAsync(row);

        Assert.Equal(MatchStatus.Completed, row.Match.Status);
        Assert.Equal(51, row.Match.Player1Score);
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
