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
/// The bracket canvas on a real, generated bracket. The losers bracket is drawn as the bottom half of
/// one board: every loser that plays on has a line from the match it lost to the box it drops into,
/// the losers band hangs entirely below the winners band, and no connector cuts through a match box -
/// checked on every format and field size that has a losers bracket, at the display's box size.
/// </summary>
public class BracketLayoutRealBracketTests : IDisposable
{
    private const double BoxWidth = 232;
    private const double RowGap = 22;

    // The Display window's own card heights: 64 for the two-line card, and 84 for Modified Single
    // Elimination's card, which also carries the "Loser to ..." helper line.
    private const double BoxHeight = 64;
    private const double BoxHeightWithLoserLine = 84;

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-bracket-layout-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        return new PoolTournamentDbContext(options);
    }

    public BracketLayoutRealBracketTests()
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
        vm.NewTournamentName = "Layout";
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

    [Theory]
    [InlineData(TournamentFormat.DoubleElimination, 4, BoxHeight)]
    [InlineData(TournamentFormat.DoubleElimination, 8, BoxHeight)]
    [InlineData(TournamentFormat.DoubleElimination, 16, BoxHeight)]
    [InlineData(TournamentFormat.DoubleElimination, 32, BoxHeight)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 8, BoxHeightWithLoserLine)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 16, BoxHeightWithLoserLine)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 24, BoxHeightWithLoserLine)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 32, BoxHeightWithLoserLine)]
    public async Task LosersSide_IsDrawnAsPartOfTheSameBracket(TournamentFormat format, int playerCount, double boxHeight)
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, format, playerCount);
        var layout = BracketLayoutBuilder.Build(state.Rounds, BoxWidth, boxHeight, RowGap);
        Assert.True(layout.HasContent);

        var sidesByNode = state.Rounds
            .SelectMany(r => r.Matches.Select(m => (Node: m.NodeId, r.Side)))
            .Where(x => x.Node is not null)
            .ToDictionary(x => x.Node!.Value, x => x.Side);
        var boxesByNode = layout.Boxes.ToDictionary(b => b.Match.NodeId!.Value);
        var rowsByNode = state.Rounds
            .SelectMany(r => r.Matches)
            .Where(m => m.NodeId is not null)
            .ToDictionary(m => m.NodeId!.Value);

        // Every match whose loser plays on has that hand-off drawn: the line falls into the top of
        // the box the loser drops into.
        foreach (var row in rowsByNode.Values.Where(r => r.LoserFeedsNodeId is { }))
        {
            var targetId = row.LoserFeedsNodeId!.Value;
            if (sidesByNode.GetValueOrDefault(targetId) != BracketSide.Losers)
            {
                continue;
            }

            var target = boxesByNode[targetId];
            Assert.Contains(layout.Connectors, c =>
                c.X1 == target.CenterX && c.X2 == target.CenterX && c.Y2 == target.Y && c.Y1 < target.Y);
        }

        // The losers bracket is the bottom half of the board, not a separate section: every one of its
        // boxes sits below every winners / final-stage box.
        var loserBoxes = layout.Boxes.Where(b => sidesByNode.GetValueOrDefault(b.Match.NodeId!.Value) == BracketSide.Losers).ToList();
        var otherBoxes = layout.Boxes.Except(loserBoxes).ToList();
        Assert.NotEmpty(loserBoxes);
        Assert.All(loserBoxes, b => Assert.True(b.Y > otherBoxes.Max(o => o.Bottom),
            "Losers bracket should sit below the winners bracket."));
        Assert.Contains(layout.SectionLabels, l => l.Text == "Losers Bracket");
        Assert.Contains(layout.SectionLabels, l => l.Text == "Winners Bracket");

        AssertNoLineCrossesABox(layout);
        AssertNoBoxesOverlap(layout);
    }

    [Theory]
    [InlineData(TournamentFormat.SingleElimination, 8)]
    [InlineData(TournamentFormat.SingleElimination, 16)]
    public async Task SingleElimination_StaysOneBand(TournamentFormat format, int playerCount)
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, format, playerCount);
        var layout = BracketLayoutBuilder.Build(state.Rounds, BoxWidth, BoxHeight, RowGap);

        // No losers bracket means no second band: one clean tree, top-aligned.
        Assert.Empty(layout.SectionLabels);
        Assert.Equal(layout.Boxes.Max(b => b.Bottom) + 10, layout.Height, precision: 3);
        AssertNoLineCrossesABox(layout);
        AssertNoBoxesOverlap(layout);
    }

    private static void AssertNoLineCrossesABox(BracketLayout layout)
    {
        const double eps = 0.5;
        foreach (var c in layout.Connectors)
        {
            foreach (var box in layout.Boxes)
            {
                if (Math.Abs(c.Y1 - c.Y2) < eps)
                {
                    var crosses = c.Y1 > box.Y + eps && c.Y1 < box.Bottom - eps
                        && Math.Min(c.X1, c.X2) < box.RightX - eps
                        && Math.Max(c.X1, c.X2) > box.X + eps;
                    Assert.False(crosses,
                        $"Horizontal line {c.X1},{c.Y1} -> {c.X2},{c.Y2} runs through the box at {box.X},{box.Y}.");
                }
                else if (Math.Abs(c.X1 - c.X2) < eps)
                {
                    var crosses = c.X1 > box.X + eps && c.X1 < box.RightX - eps
                        && Math.Min(c.Y1, c.Y2) < box.Bottom - eps
                        && Math.Max(c.Y1, c.Y2) > box.Y + eps;
                    Assert.False(crosses,
                        $"Vertical line {c.X1},{c.Y1} -> {c.X2},{c.Y2} runs through the box at {box.X},{box.Y}.");
                }
            }
        }
    }

    private static void AssertNoBoxesOverlap(BracketLayout layout)
    {
        var boxes = layout.Boxes.ToList();
        for (var i = 0; i < boxes.Count; i++)
        {
            for (var j = i + 1; j < boxes.Count; j++)
            {
                var a = boxes[i];
                var b = boxes[j];
                var overlapX = Math.Min(a.RightX, b.RightX) - Math.Max(a.X, b.X);
                var overlapY = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
                Assert.False(overlapX > 0.5 && overlapY > 0.5,
                    $"Boxes overlap: {a.X},{a.Y} and {b.X},{b.Y}.");
            }
        }
    }
}
