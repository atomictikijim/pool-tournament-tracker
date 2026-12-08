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
/// "Duplicate" makes next week's tournament out of this one: the setup (format, tables, fee, host cut,
/// payouts, sudden-death limit) and the roster come across, while everything that belongs to last
/// week's event - matches, scores, results, entry money, published round starts - does not. The copy is
/// NotStarted with a freshly drawn bracket and opens on the board. Real SQLite + view-model wiring,
/// like the other tab tests.
/// </summary>
public class DuplicateTournamentTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-duplicate-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public DuplicateTournamentTests()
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

        foreach (var fullName in new[] { "Alice Anderson", "Ben Baker", "Cara Chen", "Dan Diaz" })
        {
            var parts = fullName.Split(' ');
            await new PlayerRepository(context).AddAsync(new Player { FirstName = parts[0], LastName = parts[1] });
        }

        await vm.InitializeAsync();
        return new Fixture { Context = context, Repository = repository, State = state, ViewModel = vm };
    }

    private static async Task<Tournament> CreateAsync(
        TournamentViewModel vm, string name, TournamentFormat format = TournamentFormat.SingleElimination,
        int tables = 2)
    {
        vm.NewTournamentName = name;
        vm.NewTournamentFormat = format;
        vm.NewTournamentTableCount = tables;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);
        return vm.State.ActiveTournament!;
    }

    [Fact]
    public async Task DuplicatingCopiesTheSetupAndRoster_ButNoMatchesOrResults()
    {
        using var f = await NewViewModelAsync();
        var vm = f.ViewModel;

        vm.NewEntryFee = 20m;
        vm.NewHostFeePercentage = 10m;
        vm.NewPayoutPlaceCount = 2;
        vm.NewPrizePlaceInputs[0].Percentage = 60m;
        vm.NewPrizePlaceInputs[1].Percentage = 40m;
        var source = await CreateAsync(vm, "Thursday night");

        // Play a match out, so there is a real result (and money collected) on the source.
        var row = vm.State.Rounds.First().Matches.First(m => m.IsStartable);
        var played = row.Match!;
        played.TableId = source.Tables[0].Id;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row);
        played.Player1Score = 5;
        played.Player2Score = 2;
        await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(row);
        source.Entrants[0].EntryFeePaid = 20m;
        await f.Repository.SaveChangesAsync();

        var copy = await vm.DuplicateTournamentAsync(source);

        Assert.NotNull(copy);
        Assert.NotEqual(source.Id, copy!.Id);
        Assert.Equal("Thursday night (copy)", copy.Name);
        Assert.Equal(TournamentStatus.NotStarted, copy.Status);

        // Setup carried across.
        Assert.Equal(source.Format, copy.Format);
        Assert.Equal(source.GameType, copy.GameType);
        Assert.Equal(source.EntryFee, copy.EntryFee);
        Assert.Equal(source.HostFeePercentage, copy.HostFeePercentage);
        Assert.Equal(new[] { 60m, 40m }, copy.PrizePlaces.OrderBy(p => p.Place).Select(p => p.Percentage));
        Assert.Equal(source.Tables.Select(t => t.Label), copy.Tables.Select(t => t.Label));

        // Roster carried across, as the same players.
        Assert.Equal(
            source.Entrants.Select(e => e.PlayerId).OrderBy(id => id),
            copy.Entrants.Select(e => e.PlayerId).OrderBy(id => id));

        // Nothing played: a fresh bracket, no scores, no entry money.
        Assert.NotEmpty(copy.Matches);
        Assert.All(copy.Matches, m => Assert.Equal(MatchStatus.Scheduled, m.Status));
        Assert.All(copy.Entrants, e => Assert.Equal(0m, e.EntryFeePaid));
        Assert.All(copy.Entrants, e => Assert.False(e.IsWithdrawn));
        Assert.DoesNotContain(copy.Matches, m => m.Player1Score is not null || m.Player2Score is not null);

        // Persisted, and selected on the board.
        using var fresh = NewContext();
        var reloaded = await new TournamentRepository(fresh).GetByIdAsync(copy.Id);
        Assert.NotNull(reloaded);
        Assert.Equal("Thursday night (copy)", reloaded!.Name);
        Assert.Equal(4, reloaded.Entrants.Count);
        Assert.All(reloaded.Matches, m => Assert.Equal(MatchStatus.Scheduled, m.Status));
        Assert.Equal(copy.Id, vm.State.ActiveTournament?.Id);
        Assert.Contains("Duplicated", vm.StatusMessage);
    }

    [Fact]
    public async Task DuplicatingARunningTournament_MakesANotStartedCopy_WithItsOwnBracket()
    {
        using var f = await NewViewModelAsync();
        var vm = f.ViewModel;
        var source = await CreateAsync(vm, "Live night");

        var row = vm.State.Rounds.First().Matches.First(m => m.IsStartable);
        row.Match!.TableId = source.Tables[0].Id;
        await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row);
        Assert.Equal(TournamentStatus.InProgress, source.Status);

        var copy = await vm.DuplicateTournamentAsync(source);

        Assert.Equal(TournamentStatus.NotStarted, copy!.Status);
        Assert.All(copy.Matches, m => Assert.Equal(MatchStatus.Scheduled, m.Status));
        Assert.All(copy.Matches, m => Assert.Null(m.StartedAtUtc));
        Assert.All(copy.Matches, m => Assert.Null(m.TableId));
        // The copy is a separate bracket, not a second view of the source's nodes.
        Assert.NotNull(copy.Bracket);
        Assert.NotEqual(source.Bracket!.Id, copy.Bracket!.Id);
        Assert.Equal(source.Bracket.Nodes.Count, copy.Bracket.Nodes.Count);
    }

    [Fact]
    public async Task DuplicatingAChipTournament_CopiesItsChipRules_WithAnEmptyGameLog()
    {
        using var f = await NewViewModelAsync();
        var vm = f.ViewModel;

        vm.NewChipStartingChips = 3;
        var source = await CreateAsync(vm, "Chip night", TournamentFormat.ChipTournament, tables: 1);

        var copy = await vm.DuplicateTournamentAsync(source);

        Assert.NotNull(copy!.ChipGame);
        Assert.Equal(3, copy.ChipGame!.StartingChips);
        Assert.Empty(copy.ChipGame.Entries);
        Assert.All(copy.Entrants, e => Assert.Equal(3, e.StartingChips));
        Assert.All(copy.Entrants, e => Assert.False(e.IsEliminated));
    }

    [Fact]
    public async Task DuplicatingARingGame_CopiesTheBuyIns_WithAnEmptyLedger()
    {
        using var f = await NewViewModelAsync();
        var vm = f.ViewModel;

        vm.NewRingBuyIn = 25m;
        vm.NewRingFivePayout = 5m;
        vm.NewRingNinePayout = 15m;
        var source = await CreateAsync(vm, "Ring night", TournamentFormat.RingGame, tables: 0);

        var copy = await vm.DuplicateTournamentAsync(source);

        Assert.NotNull(copy!.RingGame);
        Assert.Equal(25m, copy.RingGame!.BuyInAmount);
        Assert.Equal(5m, copy.RingGame.FiveBallPayout);
        Assert.Equal(15m, copy.RingGame.NineBallPayout);
        // The copy starts a fresh ring: its ledger holds only the four new buy-ins (no racks played).
        Assert.Equal(4, copy.RingGame.LedgerEntries.Count);
        Assert.All(copy.RingGame.LedgerEntries, e => Assert.Equal(25m, e.Amount));
        Assert.All(copy.RingGame.LedgerEntries, e => Assert.Null(e.RackNumber));
        Assert.Equal(4, copy.Entrants.Count);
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
