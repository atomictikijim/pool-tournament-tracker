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

        // Every match whose loser plays on has that loss drawn: the line leaves the underside of the
        // box it was lost in and joins the box the loser drops into at that box's left edge.
        foreach (var row in rowsByNode.Values.Where(r => r.LoserFeedsNodeId is { }))
        {
            var targetId = row.LoserFeedsNodeId!.Value;
            if (sidesByNode.GetValueOrDefault(targetId) != BracketSide.Losers)
            {
                continue;
            }

            var target = boxesByNode[targetId];
            Assert.Contains(layout.Connectors, c =>
                c.Y1 == target.CenterY && c.Y2 == target.CenterY && c.X2 == target.X && c.X1 < target.X);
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

        // Follow each drop back from the box it was lost in: the stub out of its underside, then the
        // horizontal run out to the lane that box owns. Both drops into one consolation box share that
        // lane, so there is one lane per box fed.
        var laneByTarget = new Dictionary<Guid, double>();
        foreach (var row in drops)
        {
            var from = boxesByNode[row.NodeId!.Value];
            var stub = layout.Connectors.First(c =>
                c.X1 == from.CenterX && c.X2 == from.CenterX && c.Y1 == from.Bottom);
            var across = layout.Connectors.First(c =>
                c.Y1 == stub.Y2 && c.Y2 == stub.Y2 && c.X1 == from.CenterX && c.X2 != from.CenterX);
            laneByTarget[row.LoserFeedsNodeId!.Value] = across.X2;
        }

        Assert.Equal(4, laneByTarget.Count);
        Assert.Equal(laneByTarget.Count, laneByTarget.Values.Distinct().Count());

        foreach (var row in drops)
        {
            var from = boxesByNode[row.NodeId!.Value];
            var lane = laneByTarget[row.LoserFeedsNodeId!.Value];

            // Each drop leaves the underside of the box it was lost in and runs down its own lane, in
            // the near half of the gap so it stays in front of the round's elbow riser.
            Assert.True(lane > from.RightX, "A drop should run in the column gap, not through its box.");
            Assert.True(lane < from.RightX + 48, "A drop lane should hold its own side of the elbow riser.");
            Assert.Contains(layout.Connectors, c =>
                c.X1 == from.CenterX && c.X2 == from.CenterX && c.Y1 == from.Bottom);
            Assert.Contains(layout.Connectors, c => c.X1 == lane && c.X2 == lane && c.Y1 > from.Bottom);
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
        var links = new List<(PositionedMatchViewModel From, PositionedMatchViewModel To, bool SameColumn, bool Below,
            double Gap, double Lane)>();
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

                // A drop owns a lane in the gap beside the box it was lost in; a hand-off whose target
                // is more than one column away owns one beside the target's column.
                var sameColumn = Math.Abs(from.X - target.X) < 0.001;
                var columnsApart = Math.Abs(columns.IndexOf(target.X) - columns.IndexOf(from.X));
                var below = target.CenterY >= from.CenterY;
                var laneGap = below || columnsApart <= 1 ? from.RightX : target.RightX;

                links.Add((from, target, sameColumn, below, laneGap, LaneOf(layout, from, target, below)));
            }
        }
        Assert.NotEmpty(links);

        foreach (var (from, to, sameColumn, below, laneGap, lane) in links)
        {
            // A drop runs in front of the elbow riser in the middle of the gap; a hand-off beyond it.
            var offset = lane - laneGap;
            if (below)
            {
                Assert.InRange(offset, 1, (gap / 2) - 1);
            }
            else
            {
                Assert.InRange(offset, gap / 2, gap - 1);
            }

            var sourceLane = from.RightX + offset;

            if (below)
            {
                // A loss leaves the underside of the box it was lost in, not its right edge: down, out
                // into the lane it owns, then down that lane.
                Assert.Contains(layout.Connectors, c =>
                    c.X1 == from.CenterX && c.X2 == from.CenterX && c.Y1 == from.Bottom && c.Y2 > from.Bottom);
                Assert.Contains(layout.Connectors, c =>
                    c.X1 == from.CenterX && c.Y1 == c.Y2 && c.Y1 < from.Bottom + 40 && c.X2 == sourceLane);
                Assert.Contains(layout.Connectors, c => c.X1 == sourceLane && c.X2 == sourceLane && c.Y1 < c.Y2);
            }
            else
            {
                // A win that climbs: out of the right edge, up a lane of its own, then in below the box
                // it fills.
                Assert.Contains(layout.Connectors, c =>
                    c.X1 == from.RightX && c.Y1 == from.CenterY && c.Y1 == c.Y2 && c.X2 == sourceLane);
                Assert.Contains(layout.Connectors, c => c.X1 == sourceLane && c.X2 == sourceLane && c.Y1 == from.CenterY);
            }

            if (Math.Abs(sourceLane - lane) > 0.001)
            {
                Assert.Contains(layout.Connectors, c =>
                    c.X1 == sourceLane && c.X2 == lane && c.Y1 == c.Y2);
            }

            if (below)
            {
                // ...and in at the left edge of the box it fills, never over its top.
                Assert.Contains(layout.Connectors, c =>
                    c.Y1 == c.Y2 && c.Y2 == to.CenterY && c.X2 == to.X && c.X1 < to.X);
            }
            else
            {
                Assert.Contains(layout.Connectors, c =>
                    c.Y1 == c.Y2 && c.X2 == to.CenterX && c.X1 != to.CenterX
                    && Math.Min(c.X1, c.X2) <= lane && Math.Max(c.X1, c.X2) >= lane);
            }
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
            var drops = gapFan.Where(l => l.Below).Select(l => l.Lane).ToList();
            var handOffs = gapFan.Where(l => !l.Below).Select(l => l.Lane).ToList();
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

    /// <summary>The x of the lane a feed runs down, read back from the box it left.</summary>
    private static double LaneOf(
        BracketLayout layout, PositionedMatchViewModel from, PositionedMatchViewModel box, bool below)
    {
        if (below)
        {
            // A loss: the horizontal run out of the underside stub ends at the lane the drop owns.
            var stub = layout.Connectors.First(c =>
                c.X1 == from.CenterX && c.X2 == from.CenterX && c.Y1 == from.Bottom);
            var across = layout.Connectors.First(c =>
                c.Y1 == stub.Y2 && c.Y2 == stub.Y2 && c.X1 == from.CenterX && c.X2 != from.CenterX);
            return across.X2;
        }

        // A win that climbs into the box's underside: the run below it came up the target's lane.
        var entry = layout.Connectors.FirstOrDefault(c =>
            c.X1 == box.CenterX && c.X2 == box.CenterX && c.Y2 == box.Bottom && c.Y1 != box.Bottom);
        Assert.NotNull(entry);

        var up = layout.Connectors.First(c =>
            c.Y1 == entry!.Y1 && c.Y2 == entry.Y1 && c.X2 == box.CenterX && c.X1 != box.CenterX);
        return up.X1;
    }

    [Theory]
    [InlineData(TournamentFormat.DoubleElimination, "WB Round 2", "LB Round 1")]
    [InlineData(TournamentFormat.ModifiedSingleElimination, "Winners Round 2", "Losers Round 1")]
    public async Task LosersRoundOne_LinesUpUnderTheWinnersSidesFirstRound(
        TournamentFormat format, string winnersFirstRound, string losersFirstRound)
    {
        using var ctx = NewContext();
        var state = await StartTournamentAsync(ctx, format, 8);
        var layout = BracketLayoutBuilder.Build(state.Rounds, BoxWidth, BoxHeight, RowGap);

        var header = layout.Headers.ToDictionary(h => h.Text, h => h.X);
        var tournamentStart = header["Tournament Start"];
        var winnersSideFirst = header[winnersFirstRound];

        // LB Round 1 takes the tournament start's losers, but it is round 2 of the event, so it sits
        // under the winners side's first round - a column right of the tournament start, not under it.
        Assert.Equal(tournamentStart + (BoxWidth + 96), winnersSideFirst, precision: 3);
        Assert.Equal(winnersSideFirst, header[losersFirstRound], precision: 3);
        Assert.True(header[losersFirstRound] > tournamentStart,
            "The losers bracket's first round should not sit under the tournament start.");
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
