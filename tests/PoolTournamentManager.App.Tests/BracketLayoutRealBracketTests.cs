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

    [Fact]
    public async Task ModifiedSixteen_GivesEachConsolationHandOffItsOwnLane()
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, TournamentFormat.ModifiedSingleElimination, 16);
        var layout = BracketLayoutBuilder.Build(state.Rounds, BoxWidth, BoxHeightWithLoserLine, RowGap);

        var sidesByNode = state.Rounds
            .SelectMany(r => r.Matches.Select(m => (Node: m.NodeId, r.Side)))
            .Where(x => x.Node is not null)
            .ToDictionary(x => x.Node!.Value, x => x.Side);
        var boxesByNode = layout.Boxes.ToDictionary(b => b.Match.NodeId!.Value);
        var rowsByNode = state.Rounds
            .SelectMany(r => r.Matches)
            .Where(m => m.NodeId is not null)
            .ToDictionary(m => m.NodeId!.Value);

        // The last losers round's four boxes each climb into their own semifinal.
        var handOffs = rowsByNode.Values
            .Where(r => sidesByNode.GetValueOrDefault(r.NodeId!.Value) == BracketSide.Losers)
            .Where(r => r.WinnerFeedsNodeId is { } target
                && sidesByNode.GetValueOrDefault(target) == BracketSide.Final)
            .ToList();
        Assert.Equal(4, handOffs.Count);

        var lanes = new List<double>();
        foreach (var row in handOffs)
        {
            var from = boxesByNode[row.NodeId!.Value];
            var to = boxesByNode[row.WinnerFeedsNodeId!.Value];

            // The line leaves the box into a lane of its own - no two share one, so four runs are four
            // separate lines rather than one rail with taps.
            var exit = Assert.Single(layout.Connectors.Where(c => c.X1 == from.RightX && c.Y1 == from.CenterY));
            Assert.True(exit.X2 > from.RightX, "The hand-off should run out into the column gap.");
            lanes.Add(exit.X2);

            // ...climbs that lane, and arrives at its own semifinal's underside.
            Assert.Contains(layout.Connectors, c => c.X1 == exit.X2 && c.X2 == exit.X2 && c.Y1 == from.CenterY);
            AssertEntersBottom(layout, to);
        }

        Assert.Equal(lanes.Count, lanes.Distinct().Count());
    }

    [Theory]
    [InlineData(TournamentFormat.DoubleElimination, "WB Round 2")]
    [InlineData(TournamentFormat.ModifiedSingleElimination, "Winners Round 2")]
    public async Task EliminationBracket_OpensWithTheTournamentStart_AndTheWinnersHeadingStartsAtRoundTwo(
        TournamentFormat format, string secondRoundTitle)
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, format, 8);

        var winners = state.Rounds
            .Where(r => r.Side == BracketSide.Winners)
            .OrderBy(r => r.RoundNumber)
            .ToList();

        // Round 1 is everyone's first match, so it is the tournament start and not yet either side;
        // round 2 is the first round that is on the winners side.
        Assert.Equal("Tournament Start", winners[0].Title);
        Assert.Equal(secondRoundTitle, winners[1].Title);

        var layout = BracketLayoutBuilder.Build(state.Rounds, BoxWidth, BoxHeight, RowGap);

        // ...and the winners heading does not hang over the opening column.
        Assert.Contains(layout.Headers, h => h.Text == "Tournament Start");
        var startColumn = layout.Boxes.Min(b => b.X);
        var winnersLabel = layout.SectionLabels.Single(l => l.Text == "Winners Bracket");
        Assert.True(winnersLabel.X > startColumn,
            "The Winners Bracket heading should begin above round 2, not over the tournament start.");
    }

    [Fact]
    public async Task ModifiedSixteen_GivesEachConsolationBoxItsOwnDropLane()
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, TournamentFormat.ModifiedSingleElimination, 16);
        var layout = BracketLayoutBuilder.Build(state.Rounds, BoxWidth, BoxHeightWithLoserLine, RowGap);

        var sidesByNode = state.Rounds
            .SelectMany(r => r.Matches.Select(m => (Node: m.NodeId, r.Side)))
            .Where(x => x.Node is not null)
            .ToDictionary(x => x.Node!.Value, x => x.Side);
        var boxesByNode = layout.Boxes.ToDictionary(b => b.Match.NodeId!.Value);

        // Round 1's losers all drop into the first losers round.
        var roundOne = state.Rounds
            .Where(r => r.Side is null or BracketSide.Winners)
            .OrderBy(r => r.RoundNumber)
            .First();
        var drops = roundOne.Matches
            .Where(m => m.NodeId is not null
                && m.LoserFeedsNodeId is { } target
                && sidesByNode.GetValueOrDefault(target) == BracketSide.Losers)
            .ToList();
        Assert.Equal(8, drops.Count);

        // Follow each line back from where it enters its consolation box: the stub into the box's top,
        // then the run it came down - which is the lane that box owns.
        var laneByTarget = new Dictionary<Guid, double>();
        foreach (var targetId in drops.Select(d => d.LoserFeedsNodeId!.Value).Distinct())
        {
            var to = boxesByNode[targetId];
            var entry = layout.Connectors.First(c => c.X1 == to.CenterX && c.X2 == to.CenterX && c.Y2 == to.Y);
            var across = layout.Connectors.First(c => c.Y1 == entry.Y1 && c.Y2 == entry.Y1 && c.X2 == to.CenterX);
            laneByTarget[targetId] = across.X1;
        }

        Assert.Equal(4, laneByTarget.Count);
        Assert.Equal(laneByTarget.Count, laneByTarget.Values.Distinct().Count());

        foreach (var row in drops)
        {
            var from = boxesByNode[row.NodeId!.Value];
            var lane = laneByTarget[row.LoserFeedsNodeId!.Value];

            // Each drop runs in the lane of the box it fills, in the near half of the gap so it stays
            // in front of the round's elbow riser rather than crossing it.
            Assert.True(lane > from.RightX, "A drop should run in the column gap, not through its box.");
            Assert.True(lane < from.RightX + 48, "A drop lane should hold its own side of the elbow riser.");
            Assert.Contains(layout.Connectors, c => c.X1 == from.RightX && c.Y1 == from.CenterY && c.X2 == lane);
            Assert.Contains(layout.Connectors, c => c.X1 == lane && c.X2 == lane && c.Y1 == from.CenterY);
        }
    }

    /// <summary>
    /// The lane rules, over every size that has a losers bracket: every box a fan feeds owns its own
    /// lane, no two of them ever coincide, each lane stays in its own strip of the column gap (drops
    /// in front of the elbow riser, hand-offs beyond it), the lanes nest top to bottom, and every
    /// feeder's line is unbroken from the match it left to the lane of the box it fills.
    /// </summary>
    [Theory]
    [InlineData(TournamentFormat.DoubleElimination, 4, BoxHeight)]
    [InlineData(TournamentFormat.DoubleElimination, 8, BoxHeight)]
    [InlineData(TournamentFormat.DoubleElimination, 16, BoxHeight)]
    [InlineData(TournamentFormat.DoubleElimination, 32, BoxHeight)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 8, BoxHeightWithLoserLine)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 16, BoxHeightWithLoserLine)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 24, BoxHeightWithLoserLine)]
    [InlineData(TournamentFormat.ModifiedSingleElimination, 32, BoxHeightWithLoserLine)]
    public async Task Lanes_NeverCoincide_AndEveryFeederJoinsItsTargetsLane(
        TournamentFormat format, int playerCount, double boxHeight)
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, format, playerCount);
        var layout = BracketLayoutBuilder.Build(state.Rounds, BoxWidth, boxHeight, RowGap);

        var sidesByNode = state.Rounds
            .SelectMany(r => r.Matches.Select(m => (Node: m.NodeId, r.Side)))
            .Where(x => x.Node is not null)
            .ToDictionary(x => x.Node!.Value, x => x.Side);
        var boxesByNode = layout.Boxes.ToDictionary(b => b.Match.NodeId!.Value);
        var rowsByNode = state.Rounds
            .SelectMany(r => r.Matches)
            .Where(m => m.NodeId is not null)
            .ToDictionary(m => m.NodeId!.Value);

        // The column positions, measured off the boxes themselves; the gap between two columns is where
        // their lanes live, and each kind of lane owns one half of it.
        var columns = layout.Boxes.Select(b => b.X).Distinct().OrderBy(x => x).ToList();
        Assert.True(columns.Count > 1, "A losers bracket always trails more than one column.");
        var gap = columns[1] - columns[0] - BoxWidth;
        Assert.True(gap > 0, "Two columns should always leave a gap to draw in.");

        // The links the lane rules govern: everything that crosses sides, i.e. every drop into the
        // consolation bracket and every consolation hand-off - with the lane it runs in, read back
        // from the box it fills, and the column that lane sits beside.
        var links = new List<(PositionedMatchViewModel From, PositionedMatchViewModel To, bool SameColumn, double Gap, double Lane)>();
        foreach (var row in rowsByNode.Values)
        {
            foreach (var targetId in new[] { row.WinnerFeedsNodeId, row.LoserFeedsNodeId })
            {
                if (targetId is not { } to || !boxesByNode.TryGetValue(to, out var target)) continue;
                if (sidesByNode.GetValueOrDefault(row.NodeId!.Value) == sidesByNode.GetValueOrDefault(to)) continue;

                var from = boxesByNode[row.NodeId!.Value];

                // A level hand-off between columns - the winners final passing straight into a grand
                // final - is one straight line, so it has no lane to own. Everything else that
                // crosses sides falls into its target's lane.
                var straight = layout.Connectors.Any(c => c.X1 == from.RightX && c.Y1 == from.CenterY
                    && c.X2 == target.X && c.Y2 == target.CenterY);
                if (straight) continue;

                // Columns more than one apart hop across the corridor, so their lane sits beside the
                // target's column; anything nearer runs in the gap it shares with its target.
                var sameColumn = Math.Abs(from.X - target.X) < 0.001;
                var columnsApart = Math.Abs(columns.IndexOf(target.X) - columns.IndexOf(from.X));
                var laneGap = columnsApart > 1 ? target.RightX : from.RightX;

                var below = target.CenterY >= from.CenterY;
                links.Add((from, target, sameColumn, laneGap, LaneOf(layout, target, below)));
            }
        }
        Assert.NotEmpty(links);

        foreach (var (from, to, sameColumn, laneGap, lane) in links)
        {
            // A drop runs in front of the elbow riser in the middle of the gap; a hand-off beyond it.
            var offset = lane - laneGap;
            if (sameColumn)
            {
                Assert.InRange(offset, 1, gap / 2 - 1);
            }
            else
            {
                Assert.InRange(offset, gap / 2, gap - 1);
            }

            // Unbroken from the box it left: out into a lane of its own, down or up it, then in above
            // (or below) the box it fills. Columns more than one apart hop across the clear corridor
            // between the bands, still in a lane of their own on each side.
            var sourceLane = from.RightX + offset;
            Assert.Contains(layout.Connectors, c =>
                c.X1 == from.RightX && c.Y1 == from.CenterY && c.Y1 == c.Y2 && c.X2 == sourceLane);
            Assert.Contains(layout.Connectors, c => c.X1 == sourceLane && c.X2 == sourceLane && c.Y1 == from.CenterY);

            if (Math.Abs(sourceLane - lane) > 0.001)
            {
                Assert.Contains(layout.Connectors, c =>
                    c.X1 == sourceLane && c.X2 == lane && c.Y1 == c.Y2);
            }

            Assert.Contains(layout.Connectors, c => c.X1 == lane && c.X2 == lane);
            Assert.Contains(layout.Connectors, c =>
                c.Y1 == c.Y2 && c.X2 == to.CenterX && c.X1 != to.CenterX && Math.Min(c.X1, c.X2) <= lane && Math.Max(c.X1, c.X2) >= lane);
        }

        foreach (var fan in links.GroupBy(l => (l.Gap, l.SameColumn)))
        {
            var laneByTarget = fan.GroupBy(l => l.To).ToDictionary(g => g.Key, g => g.First().Lane);

            // One lane per box fed, and never one lane shared by two boxes.
            Assert.Equal(laneByTarget.Count, laneByTarget.Values.Distinct().Count());

            // They nest: the topmost target owns the lane nearest the column, each one below it a lane
            // further out, so no line has to cross another.
            var topDown = laneByTarget.OrderBy(kv => kv.Key.CenterY).Select(kv => kv.Value).ToList();
            Assert.Equal(topDown.OrderBy(x => x).ToList(), topDown);
        }

        // The two families keep to their own strips of the same gap rather than interleaving.
        foreach (var gapFan in links.GroupBy(l => l.Gap))
        {
            var drops = gapFan.Where(l => l.SameColumn).Select(l => l.Lane).ToList();
            var handOffs = gapFan.Where(l => !l.SameColumn).Select(l => l.Lane).ToList();
            if (drops.Count > 0 && handOffs.Count > 0)
            {
                Assert.True(drops.Max() < handOffs.Min(),
                    "A drop lane should sit in front of the hand-off lanes, not between them.");
            }
        }

        // And no two boxes are ever fed from the same lane in one gap: two that shared a lane would be
        // indistinguishable wherever their runs meet.
        foreach (var gapFan in links.GroupBy(l => l.Gap))
        {
            var shared = gapFan
                .GroupBy(l => l.Lane)
                .Where(g => g.Select(l => l.To.Match.NodeId).Distinct().Count() > 1)
                .Select(g => $"lane x={g.Key} feeds boxes {string.Join(", ", g.Select(l => l.To.Match.NodeId!.Value.ToString()[..8]))}")
                .ToList();
            Assert.Empty(shared);
        }
    }

    /// <summary>The x of the lane a box's feed runs down, read back from where it enters the box.</summary>
    private static double LaneOf(BracketLayout layout, PositionedMatchViewModel box, bool entersTop)
    {
        var edge = entersTop ? box.Y : box.Bottom;
        var entry = layout.Connectors.FirstOrDefault(c =>
            c.X1 == box.CenterX && c.X2 == box.CenterX && c.Y2 == edge && c.Y1 != edge);
        Assert.NotNull(entry);

        var across = layout.Connectors.First(c =>
            c.Y1 == entry!.Y1 && c.Y2 == entry.Y1 && c.X2 == box.CenterX && c.X1 != box.CenterX);
        return across.X1;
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

    /// <summary>A link from below (the losers hand-off) arrives at the box's underside.</summary>
    private static void AssertEntersBottom(BracketLayout layout, PositionedMatchViewModel box) =>
        Assert.Contains(layout.Connectors, c =>
            c.X1 == box.CenterX && c.X2 == box.CenterX && c.Y2 == box.Bottom && c.Y1 > box.Bottom);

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
