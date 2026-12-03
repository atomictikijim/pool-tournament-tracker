using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Band views: reading a double-elimination board as just its winners side or just its losers side.
/// The losers band sits one column right of the winners band and below it, so a band view has to
/// slide what it keeps back to the left edge and shrink the canvas to it - otherwise on a big board
/// the band opens an empty screen away from the corner the reader is looking at.
/// </summary>
public class BracketViewTests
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

    /// <summary>The 8-entrant double-elimination shape the layout and trace tests use: winners rounds
    /// 1-3, losers rounds 1-4, and the Grand Final.</summary>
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
            Round(1, "Tournament Start", BracketSide.Winners,
                Enumerable.Range(0, 4).Select(i => Row(wb1[i], wb2[i / 2], lb1[i / 2])).ToArray()),
            Round(2, "WB Round 2", BracketSide.Winners,
                Enumerable.Range(0, 2).Select(i => Row(wb2[i], wb3, lb2[i])).ToArray()),
            Round(3, "WB Round 3", BracketSide.Winners, Row(wb3, gf, lb4)),
            Round(1, "LB Round 1", BracketSide.Losers, Row(lb1[0], lb2[0]), Row(lb1[1], lb2[1])),
            Round(2, "LB Round 2", BracketSide.Losers, Row(lb2[0], lb3), Row(lb2[1], lb3)),
            Round(3, "LB Round 3", BracketSide.Losers, Row(lb3, lb4)),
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
    public void ShowingTheLosersBand_KeepsTheLosersSide_AndSlidesItIntoTheTopLeftCorner()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();
        var fullWidth = layout.Width;
        var losersTop = Box(layout, nodes["lb1a"]).Y;
        var losersHeaderY = layout.Headers.Single(h => h.Text == "LB Round 1").Y;
        var bandGap = losersTop - losersHeaderY;

        layout.ShowSide(BracketView.Losers);

        Assert.Equal(BracketView.Losers, layout.View);

        // The whole winners side is gone - the band itself and every match in it.
        foreach (var name in new[] { "wb1a", "wb1b", "wb1c", "wb1d", "wb2a", "wb2b", "wb3" })
        {
            Assert.DoesNotContain(layout.Boxes, b => b.Match.NodeId == nodes[name]);
        }

        // What is left is the losers band, top to bottom - and not the Grand Final, which is where the
        // two bands meet and sits in the winners band's rows.
        Assert.Equal(6, layout.Boxes.Count);
        Assert.All(layout.Boxes, b => Assert.True(
            b.Side is BracketSide.Losers,
            "the losers view kept a match that is not on the losers side"));
        Assert.DoesNotContain(layout.Boxes, b => b.Match.NodeId == nodes["gf"]);

        // It starts in the board's top-left corner - not one column in and its own height down, where
        // it sits under the whole board - keeps its own spacing, and the canvas shrinks to the band.
        Assert.Equal(BracketLayoutBuilder.LeftPad, layout.Boxes.Min(b => b.X), precision: 3);
        Assert.Equal(BracketLayoutBuilder.TopPad, layout.Headers.Min(h => h.Y), precision: 3);
        Assert.Equal(bandGap, Box(layout, nodes["lb1a"]).Y
            - layout.Headers.Single(h => h.Text == "LB Round 1").Y, 0.001);
        Assert.True(layout.Width < fullWidth);

        // The winning side's round headings go with it; the losers band keeps its own. The section
        // labels go entirely - the picker already says which band this is.
        Assert.DoesNotContain(layout.Headers, h => h.Text == "WB Round 2");
        Assert.DoesNotContain(layout.Headers, h => h.Text == "Grand Final");
        Assert.Contains(layout.Headers, h => h.Text == "LB Round 2");
        Assert.Empty(layout.SectionLabels);

        // No line is left hanging off a box that is no longer drawn...
        foreach (var connector in layout.Connectors)
        {
            if (connector.FromNode is { } from)
            {
                Assert.Contains(layout.Boxes, b => b.Match.NodeId == from);
            }

            if (connector.ToNode is { } to)
            {
                Assert.Contains(layout.Boxes, b => b.Match.NodeId == to);
            }
        }

        // ...and the band's own round-to-round links survive.
        Assert.Contains(layout.Connectors, c => c.FromNode == nodes["lb2a"] && c.ToNode == nodes["lb3"]);
    }

    [Fact]
    public void ShowingTheWinnersBand_KeepsTheWinnersSide_AndDropsTheLosersBand()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();
        var fullHeight = layout.Height;

        layout.ShowSide(BracketView.Winners);

        Assert.Equal(BracketView.Winners, layout.View);
        Assert.Equal(7, layout.Boxes.Count);
        Assert.All(layout.Boxes, b => Assert.True(
            b.Side is null or BracketSide.Winners,
            "the winners view kept a match that is not on the winners side"));
        Assert.DoesNotContain(layout.Boxes, b => b.Match.NodeId == nodes["gf"]);

        foreach (var name in new[] { "lb1a", "lb1b", "lb2a", "lb2b", "lb3", "lb4" })
        {
            Assert.DoesNotContain(layout.Boxes, b => b.Match.NodeId == nodes[name]);
        }

        // The winners side already begins at the left edge, so it only slides up past the section-label
        // strip and loses the band below it - which is what the canvas height followed.
        Assert.Equal(BracketLayoutBuilder.LeftPad, layout.Boxes.Min(b => b.X), precision: 3);
        Assert.True(layout.Height < fullHeight);
        Assert.DoesNotContain(layout.Headers, h => h.Text == "LB Round 2");
        Assert.Contains(layout.Headers, h => h.Text == "WB Round 2");
        Assert.Empty(layout.SectionLabels);
    }

    [Fact]
    public void TheWholeBracketView_LeavesEveryBoxExactlyWhereItIs()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();
        var boxCount = layout.Boxes.Count;
        var connectorCount = layout.Connectors.Count;
        var width = layout.Width;
        var height = layout.Height;
        var x = Box(layout, nodes["lb1a"]).X;

        layout.ShowSide(BracketView.All);

        Assert.Equal(BracketView.All, layout.View);
        Assert.Equal(boxCount, layout.Boxes.Count);
        Assert.Equal(connectorCount, layout.Connectors.Count);
        Assert.Equal(width, layout.Width, precision: 3);
        Assert.Equal(height, layout.Height, precision: 3);
        Assert.Equal(x, Box(layout, nodes["lb1a"]).X, precision: 3);
        Assert.Equal(2, layout.SectionLabels.Count);
    }

    [Fact]
    public void ABandViewStillHidesFinishedMatches_SoTheTwoFiltersStack()
    {
        var (layout, nodes) = BuildDoubleEliminationEight();

        // Finish the whole winners side except the final, then read only the losers band: the winners
        // side is not there to begin with, so the band comes through whole.
        foreach (var box in layout.Boxes.Where(b =>
                     b.Side is BracketSide.Winners && b.Match.NodeId != nodes["wb3"]))
        {
            box.Match.Match!.Status = MatchStatus.Completed;
        }

        layout.ShowSide(BracketView.Losers);
        layout.HideCompleted();

        Assert.Equal(BracketView.Losers, layout.View);
        Assert.True(layout.CompletedHidden);
        Assert.Equal(6, layout.Boxes.Count);
        Assert.Contains(layout.Boxes, b => b.Match.NodeId == nodes["lb1a"]);
    }
}
