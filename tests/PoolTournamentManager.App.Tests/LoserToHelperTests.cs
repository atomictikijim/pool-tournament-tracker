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
/// The helper line under a bracket box that sends its loser somewhere else: a modified pod names
/// the APA printed-board match number the loser drops into, double elimination names the round it
/// lands in, and a box whose loser is eliminated carries no line at all (so ordinary boxes, and
/// every single-elimination bracket, keep their usual height).
/// </summary>
public class LoserToHelperTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-loser-to-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public LoserToHelperTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(f)) { try { File.Delete(f); } catch { } }
        }
    }

    /// <summary>Creates a tournament through the real view-model (same wiring as the app's DI) and
    /// hands back the shared state the bracket canvas binds to.</summary>
    private static async Task<TournamentStateService> StartTournamentAsync(
        PoolTournamentDbContext ctx, TournamentFormat format, int playerCount)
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
            await playerRepo.AddAsync(new Player { FirstName = "P", LastName = $"{i:00}" });
        }

        await vm.InitializeAsync();
        vm.NewTournamentName = "Loser to";
        vm.NewTournamentFormat = format;
        vm.NewTournamentTableCount = 2;
        foreach (var candidate in vm.EntrantCandidates.Take(playerCount))
        {
            candidate.IsSelected = true;
        }

        await ((IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);
        Assert.StartsWith("Created ", vm.StatusMessage);
        return state;
    }

    private static RoundGroupViewModel Round(TournamentStateService state, BracketSide side, int roundNumber) =>
        state.Rounds.Single(r => r.Side == side && r.RoundNumber == roundNumber);

    [Fact]
    public async Task ModifiedPod_NamesTheApaNumberTheLoserDropsInto()
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, TournamentFormat.ModifiedSingleElimination, 8);

        // Round 1's four boxes feed the two consolation boxes, two lanes each.
        Assert.Equal(
            new[] { "Loser to 5", "Loser to 5", "Loser to 6", "Loser to 6" },
            Round(state, BracketSide.Winners, 1).Matches.Select(r => r.LoserToLabel).ToArray());

        // The drops are crossed: box 7's loser drops into 10 and box 8's into 9.
        Assert.Equal(
            new[] { "Loser to 10", "Loser to 9" },
            Round(state, BracketSide.Winners, 2).Matches.Select(r => r.LoserToLabel).ToArray());

        // A single grouping has no ambiguity, so the badge stays a bare number.
        Assert.Equal(
            new[] { "1", "2", "3", "4" },
            Round(state, BracketSide.Winners, 1).Matches.Select(r => r.ApaMatchLabel).ToArray());

        // Losing a consolation match, a semifinal or the bracket final ends the entrant's run.
        Assert.All(Round(state, BracketSide.Losers, 1).Matches, r => Assert.Null(r.LoserToLabel));
        Assert.All(Round(state, BracketSide.Final, 1).Matches, r => Assert.Null(r.LoserToLabel));
        Assert.All(Round(state, BracketSide.Final, 2).Matches, r => Assert.Null(r.LoserToLabel));

        Assert.All(
            Round(state, BracketSide.Winners, 1).Matches,
            r => Assert.True(r.HasLoserToLabel));
    }

    [Fact]
    public async Task MultiGroupingBoard_PutsTheGroupingOnEveryLabel()
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, TournamentFormat.ModifiedSingleElimination, 16);

        // Two groupings of eight each restart at match 1, so the number alone is ambiguous.
        var round1 = Round(state, BracketSide.Winners, 1).Matches;
        Assert.Equal(
            new[] { "B1\u00b71", "B1\u00b72", "B1\u00b73", "B1\u00b74", "B2\u00b71", "B2\u00b72", "B2\u00b73", "B2\u00b74" },
            round1.Select(r => r.ApaMatchLabel).ToArray());
        Assert.Equal(
            new[]
            {
                "Loser to B1\u00b75", "Loser to B1\u00b75", "Loser to B1\u00b76", "Loser to B1\u00b76",
                "Loser to B2\u00b75", "Loser to B2\u00b75", "Loser to B2\u00b76", "Loser to B2\u00b76"
            },
            round1.Select(r => r.LoserToLabel).ToArray());

        // Each grouping's crossed drop names its own match 10, so the two are distinguishable.
        var round2Labels = Round(state, BracketSide.Winners, 2).Matches.Select(r => r.LoserToLabel).ToList();
        Assert.Contains("Loser to B1\u00b710", round2Labels);
        Assert.Contains("Loser to B2\u00b710", round2Labels);
    }

    [Fact]
    public async Task DoubleElimination_HasNoLoserLineAnywhere()
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, TournamentFormat.DoubleElimination, 8);

        // Double Elimination sends losers into its losers bracket too, but it isn't scored off the
        // APA's printed board, so it shows no line.
        Assert.NotEmpty(state.Rounds.SelectMany(r => r.Matches));
        Assert.All(state.Rounds.SelectMany(r => r.Matches), r => Assert.Null(r.LoserToLabel));
    }

    [Fact]
    public async Task SingleElimination_HasNoLoserLineAnywhere()
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, TournamentFormat.SingleElimination, 8);

        Assert.NotEmpty(state.Rounds.SelectMany(r => r.Matches));
        Assert.All(state.Rounds.SelectMany(r => r.Matches), r => Assert.Null(r.LoserToLabel));
    }
}
