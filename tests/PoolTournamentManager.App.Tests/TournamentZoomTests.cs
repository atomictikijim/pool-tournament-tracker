using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Covers the Tournament tab's zoom after it was extended from the elimination bracket to the
/// round-robin round columns, matching the Display window: the controls show for both scaled views
/// (and not for the ring/chip boards), and FitToViewport scales-to-fit within the clamp range using
/// the rendered content's size, which is how the round-robin Fit call measures it.
/// </summary>
public class TournamentZoomTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-tournamentzoom-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public TournamentZoomTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    [Theory]
    [InlineData(TournamentFormat.RoundRobin, true)]
    [InlineData(TournamentFormat.SingleElimination, true)]
    [InlineData(TournamentFormat.DoubleElimination, true)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, true)]
    [InlineData(TournamentFormat.RingGame, false)]
    [InlineData(TournamentFormat.ChipTournament, false)]
    public async Task ShowZoomControls_TrueForBracketAndRoundRobin_FalseForRingAndChip(
        TournamentFormat format, bool expected)
    {
        using var ctx = NewContext();
        var repo = new TournamentRepository(ctx);
        var state = new TournamentStateService(repo);
        var tournament = new Tournament { Name = "T", Format = format, Status = TournamentStatus.InProgress };
        await repo.AddAsync(tournament);

        var vm = CreateViewModel(ctx, repo, state);
        await state.SelectTournamentAsync(tournament.Id);

        Assert.Equal(expected, vm.ShowZoomControls);
    }

    [Fact]
    public void FitToViewport_ScalesToFitTheLimitingDimension()
    {
        using var ctx = NewContext();
        var repo = new TournamentRepository(ctx);
        var vm = CreateViewModel(ctx, repo, new TournamentStateService(repo));

        // The round-robin columns are wider than they are tall, so width limits: min(500/1000, 900/500).
        vm.FitToViewport(contentWidth: 1000, contentHeight: 500, viewportWidth: 500, viewportHeight: 900);

        Assert.Equal(0.5, vm.BracketZoom, precision: 3);
    }

    [Fact]
    public void FitToViewport_ClampsToTheSameRangeAsTheButtons()
    {
        using var ctx = NewContext();
        var repo = new TournamentRepository(ctx);
        var vm = CreateViewModel(ctx, repo, new TournamentStateService(repo));

        vm.FitToViewport(10000, 10000, 100, 100); // raw fit is 0.01, below the 0.15 floor
        Assert.Equal(0.15, vm.BracketZoom, precision: 3);

        vm.FitToViewport(10, 10, 1000, 1000); // raw fit is 100, above the 2.0 ceiling
        Assert.Equal(2.0, vm.BracketZoom, precision: 3);
    }

    [Fact]
    public void FitToViewport_IgnoresNonPositiveInputs()
    {
        using var ctx = NewContext();
        var repo = new TournamentRepository(ctx);
        var vm = CreateViewModel(ctx, repo, new TournamentStateService(repo));
        vm.BracketZoom = 1.0;

        // A collapsed/hidden ScrollViewer reports a zero viewport; Fit must not zoom to nothing.
        vm.FitToViewport(0, 0, 0, 0);

        Assert.Equal(1.0, vm.BracketZoom, precision: 3);
    }

    private static TournamentViewModel CreateViewModel(
        PoolTournamentDbContext ctx, TournamentRepository repo, TournamentStateService state) =>
        new(repo, new PlayerRepository(ctx), new TeamRepository(ctx),
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(f)) { try { File.Delete(f); } catch { } }
        }
    }
}
