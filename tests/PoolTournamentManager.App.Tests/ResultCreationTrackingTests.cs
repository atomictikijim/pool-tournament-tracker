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
/// Audit coverage for the "new entity created while mutating an already-tracked tournament" trap that
/// broke the Double Elimination Grand Final decider (see PROGRESS.md, v0.45): EF can only discover a
/// brand-new row in an already-loaded graph as an INSERT if the caller hands it to
/// <c>TrackNew</c>; otherwise it is marked Modified and the save either throws
/// (DbUpdateConcurrencyException) or silently writes nothing.
///
/// The result paths that grow the graph are:
///  - a bracket result materializing the next round's <see cref="Match"/> on an existing node
///    (BracketGenerationService.AdvanceInto) - including the bye cascade;
///  - a Grand Final decider adding a new <see cref="BracketNode"/> as well (already covered by
///    MatchReopenTests);
///  - a ring-game payout / cash-out appending a <see cref="RingLedgerEntry"/>;
///  - a chip game appending a <see cref="ChipGameEntry"/>;
///  - resizing the field, which rebuilds the bracket (new nodes + matches) or appends a ring buy-in.
///
/// These tests drive each one through the real view-model and a real SQLite file, then re-read the
/// tournament through a fresh context so a missing INSERT shows up as a count that never reached
/// the database - not just as an in-memory collection that looks right.
/// </summary>
public class ResultCreationTrackingTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-result-tracking-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public ResultCreationTrackingTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    /// <summary>A view-model wired exactly the way the app's DI does (one long-lived context and
    /// repository), with enough players already on file for the test's field plus any late add.</summary>
    private static async Task<TournamentViewModel> CreateViewModelAsync(PoolTournamentDbContext ctx, int playerCount)
    {
        var tournamentRepo = new TournamentRepository(ctx);
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        var vm = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);

        for (var i = 1; i <= playerCount; i++)
        {
            await playerRepo.AddAsync(new Player
            {
                FirstName = $"P{i:00}",
                LastName = "Tracking",
                FargoRate = 800 - i
            });
        }

        await vm.InitializeAsync();
        return vm;
    }

    private static async Task CreateTournamentAsync(
        TournamentViewModel vm, string name, TournamentFormat format, int entrantCount)
    {
        vm.NewTournamentName = name;
        vm.NewTournamentFormat = format;
        vm.NewTournamentTableCount = 2;
        foreach (var candidate in vm.EntrantCandidates.Take(entrantCount))
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);

        Assert.NotNull(vm.State.ActiveTournament);
        Assert.StartsWith("Created ", vm.StatusMessage);
        Assert.Equal(entrantCount, vm.State.ActiveTournament!.Entrants.Count);
    }

    /// <summary>Plays every startable match (player 1 wins 5-1) until the bracket stops offering
    /// one, which is how a director works through an event - so every materialization the bracket
    /// performs along the way runs through FinishMatchAsync and a real SaveChanges.</summary>
    private static async Task PlayOutAsync(TournamentViewModel vm)
    {
        var state = vm.State;
        for (var played = 0; played < 200; played++)
        {
            var row = state.Rounds.SelectMany(r => r.Matches).FirstOrDefault(m => m.IsStartable);
            if (row is null)
            {
                return;
            }

            row.Match!.TableId ??= state.ActiveTournament!.Tables[0].Id;
            await ((IAsyncRelayCommand)vm.StartMatchCommand).ExecuteAsync(row);
            row.Match!.Player1Score = 5;
            row.Match!.Player2Score = 1;
            await ((IAsyncRelayCommand)vm.FinishMatchCommand).ExecuteAsync(row);

            Assert.DoesNotContain("Failed", vm.StatusMessage ?? string.Empty);
        }

        Assert.Fail("The bracket did not finish within 200 recorded matches.");
    }

    /// <summary>
    /// The MSE pod's whole ladder - round 1, both losers rounds, Final Four and the pod's Bracket
    /// Final - is materialized one result at a time onto nodes that already exist. Each new match
    /// must reach the database (an untracked one would throw or never appear), and the pod's
    /// champion node must end up decided.
    /// </summary>
    [Fact]
    public async Task PlayingAModifiedSingleEliminationPodToItsChampion_PersistsEveryMatchItMaterializes()
    {
        using var ctx = NewContext();
        var vm = await CreateViewModelAsync(ctx, playerCount: 6);
        await CreateTournamentAsync(vm, "Pod tracking", TournamentFormat.ModifiedSingleElimination, 6);

        var tournament = vm.State.ActiveTournament!;
        Assert.Equal(BracketKind.ModifiedSingleElimination, tournament.Bracket!.Kind);

        await PlayOutAsync(vm);

        Assert.Equal(TournamentStatus.Completed, vm.State.ActiveTournament!.Status);
        Assert.Contains("wins the tournament", vm.StatusMessage);

        using var verifyCtx = NewContext();
        var reloaded = await new TournamentRepository(verifyCtx).GetByIdAsync(tournament.Id);
        Assert.NotNull(reloaded);

        // Same rows as the in-memory graph: nothing was left behind as a phantom the FK points at.
        Assert.Equal(tournament.Matches.Count, reloaded!.Matches.Count);
        Assert.Equal(tournament.Bracket!.Nodes.Count, reloaded.Bracket!.Nodes.Count);
        Assert.All(
            reloaded.Bracket.Nodes.Where(n => n.MatchId is not null),
            n => Assert.Contains(reloaded.Matches, m => m.Id == n.MatchId));

        var championNode = reloaded.Bracket.Nodes.Single(
            n => n.FeedsIntoWinnerNodeId is null && n.Side != BracketSide.Losers);
        Assert.Equal(MatchStatus.Completed, championNode.Match!.Status);
        Assert.Contains(
            championNode.Match.WinnerEntrantId,
            new[] { championNode.Slot1EntrantId, championNode.Slot2EntrantId });
        Assert.Contains(reloaded.Entrants, e => e.Id == championNode.Match.WinnerEntrantId);
    }

    /// <summary>
    /// Resizing a Modified Single Elimination field throws the pods away and builds new ones
    /// (RegenerateBracket). The replacement nodes/matches are all brand-new rows in an
    /// already-tracked tournament, so they must be explicitly tracked - proving it by re-reading the
    /// file, checking the old node ids are gone, and then playing the regenerated pods out.
    /// </summary>
    [Fact]
    public async Task AddingAnEntrantToAModifiedSingleEliminationField_PersistsTheRegeneratedPods()
    {
        using var ctx = NewContext();
        var vm = await CreateViewModelAsync(ctx, playerCount: 7);
        await CreateTournamentAsync(vm, "Pod resize tracking", TournamentFormat.ModifiedSingleElimination, 6);

        var originalNodeIds = vm.State.ActiveTournament!.Bracket!.Nodes.Select(n => n.Id).ToHashSet();

        Assert.True(vm.CanAddEntrant, $"CanAddEntrant should still be true with only byes complete. Status: {vm.StatusMessage}");
        vm.SelectedPlayerToAdd = vm.AddablePlayers.Single();
        await ((IAsyncRelayCommand)vm.AddEntrantCommand).ExecuteAsync(null);

        Assert.StartsWith("Added ", vm.StatusMessage);
        var resized = vm.State.ActiveTournament!;
        Assert.Equal(7, resized.Entrants.Count);

        using var verifyCtx = NewContext();
        var reloaded = await new TournamentRepository(verifyCtx).GetByIdAsync(resized.Id);
        Assert.NotNull(reloaded);

        Assert.Equal(resized.Bracket!.Nodes.Count, reloaded!.Bracket!.Nodes.Count);
        Assert.Equal(resized.Matches.Count, reloaded.Matches.Count);
        // A regenerated bracket is new rows, not the old ones left in place.
        Assert.Empty(originalNodeIds.Intersect(reloaded.Bracket.Nodes.Select(n => n.Id)));

        // And results still record against the regenerated graph.
        await PlayOutAsync(vm);
        Assert.Equal(TournamentStatus.Completed, vm.State.ActiveTournament!.Status);
    }

    /// <summary>
    /// Ring-game money balls and a cash-out each append a ledger entry to the already-tracked
    /// RingGameDetail; both go through TrackNew in the view-model. The ledger is the only record of
    /// the money, so an untracked entry would vanish on restart.
    /// </summary>
    [Fact]
    public async Task RecordingRingPayoutsAndACashOut_PersistsEveryLedgerEntry()
    {
        using var ctx = NewContext();
        var vm = await CreateViewModelAsync(ctx, playerCount: 3);
        await CreateTournamentAsync(vm, "Ring tracking", TournamentFormat.RingGame, 3);

        var tournament = vm.State.ActiveTournament!;
        Assert.Equal(3, tournament.RingGame!.LedgerEntries.Count(l => l.Type == RingLedgerEntryType.BuyIn));

        await ((IAsyncRelayCommand)vm.RecordFiveBallCommand).ExecuteAsync(null);
        await ((IAsyncRelayCommand)vm.RecordNineBallCommand).ExecuteAsync(null);
        await vm.CashOutCommand.ExecuteAsync(vm.State.RingSeats.First(s => !s.IsCashedOut));

        using var verifyCtx = NewContext();
        var reloaded = await new TournamentRepository(verifyCtx).GetByIdAsync(tournament.Id);
        Assert.NotNull(reloaded);

        var ledger = reloaded!.RingGame!.LedgerEntries;
        Assert.Equal(6, ledger.Count);
        Assert.Equal(3, ledger.Count(l => l.Type == RingLedgerEntryType.BuyIn));
        Assert.Equal(2, ledger.Count(l => l.Type == RingLedgerEntryType.MoneyBall));
        Assert.Single(ledger, l => l.Type == RingLedgerEntryType.CashOut);
        // The 9 ended the rack before the cash-out, and all three players still had chips.
        Assert.Equal(2, reloaded.RingGame.CurrentRackNumber);
        Assert.Equal(TournamentStatus.InProgress, reloaded.Status);
    }

    /// <summary>
    /// Adding a player to a ring game mid-session ("resize the field") writes a new buy-in entry
    /// against the existing RingGameDetail - the other entity a field change creates.
    /// </summary>
    [Fact]
    public async Task AddingAPlayerToARingGame_PersistsTheirBuyInEntry()
    {
        using var ctx = NewContext();
        var vm = await CreateViewModelAsync(ctx, playerCount: 4);
        await CreateTournamentAsync(vm, "Ring resize tracking", TournamentFormat.RingGame, 3);

        var tournament = vm.State.ActiveTournament!;
        var buyIn = tournament.RingGame!.BuyInAmount;

        Assert.True(vm.CanAddEntrant, $"A ring game with only buy-ins recorded should still accept players. Status: {vm.StatusMessage}");
        vm.SelectedPlayerToAdd = vm.AddablePlayers.Single();
        await ((IAsyncRelayCommand)vm.AddEntrantCommand).ExecuteAsync(null);

        Assert.StartsWith("Added ", vm.StatusMessage);

        using var verifyCtx = NewContext();
        var reloaded = await new TournamentRepository(verifyCtx).GetByIdAsync(tournament.Id);
        Assert.NotNull(reloaded);

        Assert.Equal(4, reloaded!.Entrants.Count);
        var buyIns = reloaded.RingGame!.LedgerEntries.Where(l => l.Type == RingLedgerEntryType.BuyIn).ToList();
        Assert.Equal(4, buyIns.Count);
        Assert.All(buyIns, l => Assert.Equal(buyIn, l.Amount));
        // Rotation positions stay unique and dense, including the player added last.
        Assert.Equal(4, reloaded.Entrants.Select(e => e.SeedNumber).Distinct().Count());
    }

    /// <summary>
    /// A chip tournament's recorded game appends a ChipGameEntry to the already-tracked
    /// ChipGameDetail; standings and seating are replayed from that log, so the entry must persist.
    /// </summary>
    [Fact]
    public async Task RecordingAChipTournamentGame_PersistsItsLogEntry()
    {
        using var ctx = NewContext();
        var vm = await CreateViewModelAsync(ctx, playerCount: 4);
        await CreateTournamentAsync(vm, "Chip tracking", TournamentFormat.ChipTournament, 4);

        var tournament = vm.State.ActiveTournament!;
        var outcome = vm.State.ChipTableBoard.First(row => row.IsReady).Player1WinsOutcome!;

        await vm.RecordChipTableGameCommand.ExecuteAsync(outcome);

        Assert.DoesNotContain("Failed", vm.StatusMessage ?? string.Empty);

        using var verifyCtx = NewContext();
        var reloaded = await new TournamentRepository(verifyCtx).GetByIdAsync(tournament.Id);
        Assert.NotNull(reloaded);

        var entry = Assert.Single(reloaded!.ChipGame!.Entries);
        Assert.Equal(outcome.WinnerId, entry.WinnerEntrantId);
        Assert.Equal(outcome.LoserId, entry.LoserEntrantId);
        Assert.Equal(outcome.TableId, entry.TableId);
        Assert.Equal(0, entry.Sequence);
        // The loser is one chip down in the replayed standings, i.e. the persisted log really drives them.
        var loser = ChipGameService.ComputeStandings(reloaded).Single(r => r.Entrant.Id == outcome.LoserId);
        Assert.Equal(tournament.ChipGame!.StartingChips - 1, loser.ChipsRemaining);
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
