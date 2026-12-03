using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Click-to-trace: selecting a match lights its own path - the matches that fed it, the winner's
/// progression and the loser's drop - and dims everything else. Checked on the 8-entrant
/// double-elimination shape, which has both flows and sibling matches that must stay dim.
/// </summary>
public class BracketTraceTests
{
    private static MatchRowViewModel Row(Guid node, Guid? winnerTo = null, Guid? loserTo = null) =>
        new(new Match { Player1EntrantId = Guid.NewGuid(), Player2EntrantId = Guid.NewGuid() })
        {
            NodeId = node,
            WinnerFeedsNodeId = winnerTo,
            LoserFeedsNodeId = loserTo
        };

    private static RoundGroupViewModel Round(int number, string title, BracketSide? side, params MatchRowViewModel[] rows) =>
        new(number, title, rows.ToList(), side);

    /// <summary>WB round 1 -> semis -> final, LB round 1 taking round 1's losers, LB round 2 taking
    /// the semis' losers, a consolidation round, the losers final taking the WB final's loser, and the
    /// Grand Final - the same shape the layout tests use.</summary>
    private static (BracketLayout Layout, Dictionary<string, Guid> Nodes) BuildDoubleEliminationEight()
    {
        var wb1 = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var wb2 = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var wb3 = Guid.NewGuid();
        var lb1 = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var lb2 = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var lb3 = Guid.NewGuid();
        var lb4 = Guid.NewGuid();
        var gf = Guid.NewGuid();

        var rounds = new List<RoundGroupViewModel>
        {
            Round(1, "WB Round 1", BracketSide.Winners,
                Enumerable.Range(0, 4).Select(i => Row(wb1[i], wb2[i / 2], lb1[i / 2])).ToArray()),
            Round(2, "WB Semifinals", BracketSide.Winners,
                Enumerable.Range(0, 2).Select(i => Row(wb2[i], wb3, lb2[i])).ToArray()),
            Round(3, "WB Final", BracketSide.Winners, Row(wb3, gf, lb4)),
            Round(1, "LB Round 1", BracketSide.Losers, Row(lb1[0], lb2[0]), Row(lb1[1], lb2[1])),
            Round(2, "LB Round 2", BracketSide.Losers, Row(lb2[0], lb3), Row(lb2[1], lb3)),
            Round(3, "LB Semifinal", BracketSide.Losers, Row(lb3, lb4)),
            Round(4, "LB Final", BracketSide.Losers, Row(lb4, gf)),
            Round(1, "Grand Final", BracketSide.GrandFinal, Row(gf)),
        };

        var nodes = new Dictionary<string, Guid>
        {
            ["wb1a"] = wb1[0], ["wb1b"] = wb1[1], ["wb1c"] = wb1[2], ["wb1d"] = wb1[3],
            ["wb2a"] = wb2[0], ["wb2b"] = wb2[1], ["wb3"] = wb3,
            ["lb1a"] = lb1[0], ["lb1b"] = lb1[1], ["lb2a"] = lb2[0], ["lb2b"] = lb2[1],
            ["lb3"] = lb3, ["lb4"] = lb4, ["gf"] = gf,
        };

        return (BracketLayoutBuilder.Build(rounds), nodes);
    }

    private static PositionedMatchViewModel Box(BracketLayout layout, Guid node) =>
        layout.Boxes.Single(b => b.Match.NodeId == node);

    [Fact]
    public void TracingASemifinal_LightsItsFeedersItsWinnersRunAndItsLosersDrop_AndDimsTheRest()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();

        layout.Trace(nodes["wb2a"]);

        // The match itself is the one that was clicked.
        var traced = Box(layout, nodes["wb2a"]);
        Assert.True(traced.IsSelected);
        Assert.False(traced.IsDimmed);

        // Where it feeds from: the two round-1 matches whose winners play it.
        Assert.False(Box(layout, nodes["wb1a"]).IsDimmed);
        Assert.False(Box(layout, nodes["wb1b"]).IsDimmed);

        // Its winner's progression: the semis feed the winners final, which feeds the grand final.
        Assert.False(Box(layout, nodes["wb3"]).IsDimmed);
        Assert.False(Box(layout, nodes["gf"]).IsDimmed);

        // Its loser's drop: into LB round 2, then on down the consolidation rounds.
        Assert.False(Box(layout, nodes["lb2a"]).IsDimmed);
        Assert.False(Box(layout, nodes["lb3"]).IsDimmed);
        Assert.False(Box(layout, nodes["lb4"]).IsDimmed);

        // Everything else is dimmed - including the other semifinal and its feeders, and the
        // consolation boxes on the route this match's loser never touches.
        foreach (var name in new[] { "wb2b", "wb1c", "wb1d", "lb1a", "lb1b", "lb2b" })
        {
            Assert.True(Box(layout, nodes[name]).IsDimmed, $"{name} is not on this path.");
            Assert.False(Box(layout, nodes[name]).IsSelected);
        }
    }

    [Fact]
    public void TracingAMatch_LeavesTheSegmentsOnThePathAlone_AndDimsTheOthers()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();

        layout.Trace(nodes["wb2a"]);

        var onPath = layout.Boxes.Where(b => !b.IsDimmed).Select(b => b.Match.NodeId!.Value).ToHashSet();

        // Every segment knows the two matches it joins, and is dimmed exactly when either end is off
        // the path - which is what makes the whole traced route, both flows, stand out.
        Assert.All(layout.Connectors, c => Assert.NotNull(c.FromNode));
        Assert.All(layout.Connectors, c => Assert.NotNull(c.ToNode));
        Assert.All(layout.Connectors, c => Assert.Equal(!(onPath.Contains(c.FromNode!.Value)
                                                        && onPath.Contains(c.ToNode!.Value)), c.IsDimmed));

        // The solid winner's elbow onwards from the traced box is on the path...
        Assert.Contains(layout.Connectors, c =>
            c.FromNode == nodes["wb2a"] && c.ToNode == nodes["wb3"] && !c.IsDashed && !c.IsDimmed);

        // ...and so is the dashed drop out of it, not just the solid flow.
        Assert.Contains(layout.Connectors, c =>
            c.FromNode == nodes["wb2a"] && c.ToNode == nodes["lb2a"] && c.IsDashed && !c.IsDimmed);

        // The other semifinal's drop is a ghost.
        Assert.All(layout.Connectors.Where(c => c.FromNode == nodes["wb2b"]), c => Assert.True(c.IsDimmed));
    }

    [Fact]
    public void ClearingTheTrace_ShowsTheWholeBoardAgain()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();
        layout.Trace(nodes["wb2a"]);

        layout.Trace(null);

        Assert.Null(layout.TracedNodeId);
        Assert.All(layout.Boxes, b => Assert.False(b.IsDimmed));
        Assert.All(layout.Boxes, b => Assert.False(b.IsSelected));
        Assert.All(layout.Connectors, c => Assert.False(c.IsDimmed));
    }

    [Fact]
    public void ASelectionThatIsNoLongerOnTheBoard_ShowsTheWholeBoardRatherThanDimmingIt()
    {
        // What a reload that dropped the selected match looks like: the trace can't be kept, and
        // dimming everything would look like the board had broken.
        var (layout, _) = BuildDoubleEliminationEight();

        layout.Trace(Guid.NewGuid());

        Assert.Null(layout.TracedNodeId);
        Assert.All(layout.Boxes, b => Assert.False(b.IsDimmed));
    }

    [Fact]
    public void TracingAFirstRoundMatch_ShowsOnlyItsOwnRun_NotTheWholeBracket()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();

        layout.Trace(nodes["wb1a"]);

        Assert.False(Box(layout, nodes["wb1a"]).IsDimmed);
        Assert.False(Box(layout, nodes["wb2a"]).IsDimmed); // its winner goes on
        Assert.False(Box(layout, nodes["lb1a"]).IsDimmed); // its loser drops

        // The match that fed the same semifinal is a different entrant's route, so it stays dim even
        // though a walk forwards from here reaches the round they share.
        foreach (var name in new[] { "wb1b", "wb1c", "wb1d", "wb2b", "lb1b", "lb2b" })
        {
            Assert.True(Box(layout, nodes[name]).IsDimmed, $"{name} is another entrant's route.");
        }

        // Eight of the fourteen boxes: this match, its two flows and everything those feed.
        Assert.Equal(8, layout.Boxes.Count(b => !b.IsDimmed));
    }
}
