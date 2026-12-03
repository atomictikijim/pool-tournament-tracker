using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.App.Tests;

public class BracketLayoutBuilderTests
{
    private static MatchRowViewModel Row(Guid? node = null, Guid? winnerTo = null, Guid? loserTo = null) =>
        new(new Match { Player1EntrantId = Guid.NewGuid(), Player2EntrantId = Guid.NewGuid() })
        {
            NodeId = node,
            WinnerFeedsNodeId = winnerTo,
            LoserFeedsNodeId = loserTo
        };

    private static RoundGroupViewModel Round(int number, string title, int matchCount, BracketSide? side) =>
        new(number, title, Enumerable.Range(0, matchCount).Select(_ => Row()).ToList(), side);

    private static RoundGroupViewModel Round(int number, string title, BracketSide? side, params MatchRowViewModel[] rows) =>
        new(number, title, rows.ToList(), side);

    private static PositionedMatchViewModel Box(BracketLayout layout, Guid node) =>
        layout.Boxes.Single(b => b.Match.NodeId == node);

    private static List<PositionedMatchViewModel> Boxes(BracketLayout layout, params Guid[] nodes) =>
        nodes.Select(n => Box(layout, n)).ToList();

    /// <summary>A loss leaves the box it was lost in through its underside - not its right edge, which
    /// is where a winner goes.</summary>
    private static void AssertLeavesBottom(BracketLayout layout, PositionedMatchViewModel box) =>
        Assert.Contains(layout.Connectors, c =>
            c.X1 == box.CenterX && c.X2 == box.CenterX && c.Y1 == box.Bottom && c.Y2 > box.Bottom);

    /// <summary>...and joins the box it drops into at that box's left edge.</summary>
    private static void AssertEntersLeft(BracketLayout layout, PositionedMatchViewModel box) =>
        Assert.Contains(layout.Connectors, c =>
            c.Y1 == box.CenterY && c.Y2 == box.CenterY && c.X2 == box.X && c.X1 < box.X);

    /// <summary>A link from below (the losers hand-off) arrives at the box's underside.</summary>
    private static void AssertEntersBottom(BracketLayout layout, PositionedMatchViewModel box) =>
        Assert.Contains(layout.Connectors, c =>
            c.X1 == box.CenterX && c.X2 == box.CenterX && c.Y2 == box.Bottom && c.Y1 > box.Bottom);

    [Fact]
    public void EmptyInput_ProducesEmptyLayout()
    {
        var layout = BracketLayoutBuilder.Build(new List<RoundGroupViewModel>());

        Assert.False(layout.HasContent);
        Assert.Empty(layout.Boxes);
    }

    [Fact]
    public void SingleElimination_LaysOutOneColumnPerRound()
    {
        var rounds = new List<RoundGroupViewModel>
        {
            Round(1, "Round 1", 4, BracketSide.Winners),
            Round(2, "Semifinals", 2, BracketSide.Winners),
            Round(3, "Final", 1, BracketSide.Winners),
        };

        var layout = BracketLayoutBuilder.Build(rounds);

        Assert.Equal(7, layout.Boxes.Count);

        // Three columns, evenly spaced left-to-right.
        var columns = layout.Boxes.Select(b => b.X).Distinct().OrderBy(x => x).ToList();
        Assert.Equal(3, columns.Count);
        Assert.Equal(columns[1] - columns[0], columns[2] - columns[1], precision: 3);

        // Later columns hold progressively fewer boxes.
        Assert.Equal(4, layout.Boxes.Count(b => b.X == columns[0]));
        Assert.Equal(2, layout.Boxes.Count(b => b.X == columns[1]));
        Assert.Equal(1, layout.Boxes.Count(b => b.X == columns[2]));
    }

    [Fact]
    public void SingleElimination_CentersEachMatchBetweenItsTwoFeeders()
    {
        var rounds = new List<RoundGroupViewModel>
        {
            Round(1, "Round 1", 4, BracketSide.Winners),
            Round(2, "Semifinals", 2, BracketSide.Winners),
            Round(3, "Final", 1, BracketSide.Winners),
        };

        var layout = BracketLayoutBuilder.Build(rounds);
        var columns = layout.Boxes.Select(b => b.X).Distinct().OrderBy(x => x).ToList();

        var semis = layout.Boxes.Where(b => b.X == columns[1]).OrderBy(b => b.Y).ToList();
        var final = layout.Boxes.Single(b => b.X == columns[2]);

        Assert.Equal((semis[0].CenterY + semis[1].CenterY) / 2, final.CenterY, precision: 3);

        // Each elbow connector is three segments; 2 semifinal + 1 final feeder-pairs = 3 pairs.
        Assert.Equal(3 * 2 * 3, layout.Connectors.Count);
    }

    [Fact]
    public void SingleElimination_HasNoLosersBand()
    {
        var rounds = new List<RoundGroupViewModel>
        {
            Round(1, "Round 1", 4, BracketSide.Winners),
            Round(2, "Semifinals", 2, BracketSide.Winners),
            Round(3, "Final", 1, BracketSide.Winners),
        };

        var layout = BracketLayoutBuilder.Build(rounds);

        // Nothing to drop a loser into, so no bands and nothing below the lowest box either.
        Assert.Empty(layout.SectionLabels);
        Assert.Equal(layout.Boxes.Max(b => b.Bottom) + 10, layout.Height, precision: 3);
    }

    [Fact]
    public void DoubleElimination_PutsLosersBracketUnderTheWinnersBracket_JoinedByDropLines()
    {
        // The 8-entrant double-elimination shape: WB round 1 -> semis -> final, LB round 1 taking
        // round 1's losers, LB round 2 taking the semis' losers, a consolidation round, then the
        // losers final taking the WB final's loser, and the Grand Final.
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

        var layout = BracketLayoutBuilder.Build(rounds);

        var winnersBoxes = Boxes(layout, wb1.Concat(wb2).Append(wb3).ToArray());
        var losersBoxes = Boxes(layout, lb1.Concat(lb2).Append(lb3).Append(lb4).ToArray());

        // One bracket, read top to bottom: the losers band hangs entirely below the winners one.
        Assert.All(losersBoxes, b => Assert.True(b.Y > winnersBoxes.Max(w => w.Bottom),
            "Losers bracket should sit below the winners bracket."));

        // Its heading sits between the two bands, below the winners heading.
        var winnersLabel = layout.SectionLabels.Single(l => l.Text == "Winners Bracket");
        var losersLabel = layout.SectionLabels.Single(l => l.Text == "Losers Bracket");
        Assert.True(losersLabel.Y > winnersLabel.Y);

        // ...and it begins over the band's own first column, not under the opening round's boxes: the
        // losers band sits a column right of the tournament start.
        Assert.Equal(losersBoxes.Min(b => b.X), losersLabel.X, precision: 3);

        // Every round-1 match drops its loser into the losers bracket, and the line is drawn: out of
        // the round-1 box's edge, down the channel to the right of that column, and into the
        // consolation box that receives it.
        foreach (var (source, target) in new[] { (wb1[0], lb1[0]), (wb1[1], lb1[0]), (wb1[2], lb1[1]), (wb1[3], lb1[1]) })
        {
            var from = Box(layout, source);
            var to = Box(layout, target);
            AssertLeavesBottom(layout, from);
            AssertEntersLeft(layout, to);
        }

        // The band keeps its shape when it is dropped below the winners one, so a consolation box is
        // still centred on the two round-1 boxes whose losers it takes - the drop reads as a pair
        // converging, not as boxes parked somewhere else on the canvas.
        var firstLoserMatch = Box(layout, lb1[0]);
        Assert.Equal(Box(layout, wb2[0]).CenterY - Box(layout, wb2[1]).CenterY,
            firstLoserMatch.CenterY - Box(layout, lb1[1]).CenterY, precision: 3);

        // The later drop (semis -> LB round 2) lands in its own box the same way.
        foreach (var target in new[] { lb2[0], lb2[1] })
        {
            AssertEntersLeft(layout, Box(layout, target));
        }

        // The losers champion hands off into the Grand Final, which is the rightmost column and sits
        // level with the winners final.
        var losersFinal = Box(layout, lb4);
        var grandFinal = Box(layout, gf);
        Assert.Equal(layout.Boxes.Max(b => b.X), grandFinal.X, precision: 3);
        Assert.Equal(Box(layout, wb3).CenterY, grandFinal.CenterY, precision: 3);
        Assert.Contains(layout.Connectors, c => c.X1 == losersFinal.RightX && c.Y1 == losersFinal.CenterY);

        Assert.DoesNotContain(layout.Connectors, c => c.X1 == c.X2 && c.Y1 == c.Y2);

        // Two line styles, so a board fitted to a screen still reads as two flows: the winners
        // progression is solid, and every loser's path - the drops and the consolation hand-off - is
        // dashed.
        var roundOne = Box(layout, wb1[0]);
        var winnerExit = Assert.Single(
            layout.Connectors.Where(c => c.X1 == roundOne.RightX && c.Y1 == roundOne.CenterY));
        Assert.False(winnerExit.IsDashed, "A winner moving on leaves the right edge with a solid line.");
        var lossExit = Assert.Single(
            layout.Connectors.Where(c => c.X1 == roundOne.CenterX && c.Y1 == roundOne.Bottom));
        Assert.True(lossExit.IsDashed, "A loser leaves the underside with a dashed line.");
        Assert.All(
            layout.Connectors.Where(c => c.X1 == losersFinal.RightX && c.Y1 == losersFinal.CenterY),
            c => Assert.True(c.IsDashed, "A consolation hand-off is a loser's path, so it is dashed."));

        // The drop's own run down its lane is dashed too, not just its first stub.
        var dropRun = layout.Connectors.First(c =>
            c.Y1 == lossExit.Y2 && c.Y2 == lossExit.Y2 && c.X1 == roundOne.CenterX && c.X2 != roundOne.CenterX);
        Assert.All(
            layout.Connectors.Where(c => c.X1 == dropRun.X2 && c.X2 == dropRun.X2),
            c => Assert.True(c.IsDashed, "Every segment of a drop line is dashed."));
    }

    [Fact]
    public void DoubleElimination_JoinsEveryLosersRoundToTheNext_SoTheBandReadsBeginningToEnd()
    {
        // The same 8-entrant shape as the drop-line test: four losers rounds, so the band has three
        // round-to-round joins of its own as well as the drops into it and the hand-off out.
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

        var layout = BracketLayoutBuilder.Build(rounds);

        // Every consolation box that still has a round after it hands its winner on with a solid
        // line, so the band reads left to right instead of as loose boxes under the winners side.
        foreach (var node in new[] { lb1[0], lb1[1], lb2[0], lb2[1], lb3 })
        {
            var from = Box(layout, node);
            var exit = Assert.Single(layout.Connectors.Where(c => c.X1 == from.RightX && c.Y1 == from.CenterY));
            Assert.False(exit.IsDashed, "A consolation winner's progression is a solid line, not a drop.");
            Assert.True(exit.X2 > from.RightX, "The progression should run out into the column gap.");
        }

        // ...and each of those lands in the next losers box, drawn into its edge.
        foreach (var node in new[] { lb2[0], lb2[1], lb3, lb4 })
        {
            var to = Box(layout, node);
            Assert.Contains(layout.Connectors, c => c.X2 == to.X && c.Y2 == to.CenterY && !c.IsDashed);
        }

        // The only way out of the band is still the dashed hand-off into the Grand Final.
        var losersFinal = Box(layout, lb4);
        Assert.All(
            layout.Connectors.Where(c => c.X1 == losersFinal.RightX && c.Y1 == losersFinal.CenterY),
            c => Assert.True(c.IsDashed, "The consolation hand-off is a loser's path, so it stays dashed."));
    }

    [Fact]
    public void ModifiedSingleElimination_FoldsFinalStageIntoWinnersProgression_WithLosersBelow()
    {
        var wr1 = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var wr2 = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var lb1 = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var lb2 = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var semis = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var bracketFinal = Guid.NewGuid();

        var rounds = new List<RoundGroupViewModel>
        {
            Round(1, "Winners Round 1", BracketSide.Winners,
                Enumerable.Range(0, 4).Select(i => Row(wr1[i], wr2[i / 2], lb1[i / 2])).ToArray()),
            Round(2, "Winners Round 2", BracketSide.Winners,
                Enumerable.Range(0, 2).Select(i => Row(wr2[i], semis[i], lb2[i])).ToArray()),
            Round(1, "Losers Round 1", BracketSide.Losers, Row(lb1[0], lb2[0]), Row(lb1[1], lb2[1])),
            Round(2, "Losers Round 2", BracketSide.Losers,
                Enumerable.Range(0, 2).Select(i => Row(lb2[i], semis[i])).ToArray()),
            Round(1, "Semifinals", BracketSide.Final,
                Enumerable.Range(0, 2).Select(i => Row(semis[i], bracketFinal)).ToArray()),
            Round(2, "Bracket Final", BracketSide.Final, Row(bracketFinal)),
        };

        var layout = BracketLayoutBuilder.Build(rounds);

        // No separate "Final Rounds" section - only Winners/Losers bands.
        Assert.DoesNotContain(layout.SectionLabels, l => l.Text == "Final Rounds");
        Assert.Contains(layout.SectionLabels, l => l.Text == "Winners Bracket");
        Assert.Contains(layout.SectionLabels, l => l.Text == "Losers Bracket");

        var winnersRound1 = Boxes(layout, wr1);
        var winnersRound2 = Boxes(layout, wr2);

        // The final stage continues the winners progression as trailing columns to the RIGHT, with
        // each semifinal level with the round-2 box whose winner reaches it.
        var semiBoxes = Boxes(layout, semis);
        Assert.All(semiBoxes, b => Assert.True(b.X > winnersRound2.Max(w => w.X),
            "The final stage should trail to the right of the winners columns."));
        Assert.All(winnersRound2.Zip(semiBoxes), pair =>
            Assert.Equal(pair.First.CenterY, pair.Second.CenterY, precision: 3));
        Assert.All(winnersRound2.Zip(semiBoxes), pair =>
            Assert.Contains(layout.Connectors, c =>
                c.Y1 == c.Y2 && c.X1 == pair.First.RightX && c.X2 > pair.First.RightX));

        // The bracket final is centred between the two semifinals it takes its players from.
        var finalBox = Box(layout, bracketFinal);
        Assert.Equal((semiBoxes[0].CenterY + semiBoxes[1].CenterY) / 2, finalBox.CenterY, precision: 3);

        // The losers bracket hangs below the whole winners side, and its two rounds line up with the
        // winners rounds that drop into them.
        var losersBoxes = Boxes(layout, lb1.Concat(lb2).ToArray());
        var winnersBottom = winnersRound1.Concat(winnersRound2).Append(finalBox).Max(b => b.Bottom);
        Assert.All(losersBoxes, b => Assert.True(b.Y > winnersBottom,
            "Losers bracket should sit below the winners bracket."));

        // Round 1's losers drop in (two per consolation box), and round 2's losers drop into the
        // crossed receiving round - both drawn as lines, which is what the board was missing.
        foreach (var (source, target) in new[] { (wr1[0], lb1[0]), (wr1[1], lb1[0]), (wr1[2], lb1[1]), (wr1[3], lb1[1]) })
        {
            var from = Box(layout, source);
            AssertLeavesBottom(layout, from);
            AssertEntersLeft(layout, Box(layout, target));
        }
        foreach (var (source, target) in new[] { (wr2[0], lb2[0]), (wr2[1], lb2[1]) })
        {
            var from = Box(layout, source);
            AssertLeavesBottom(layout, from);
            AssertEntersLeft(layout, Box(layout, target));
        }

        // ...and the consolation winner's hand-off into the semifinal is drawn too, instead of being
        // left to the "Loser to ..." helper line: it climbs out of the losers band into the
        // semifinal's underside.
        foreach (var (source, target) in new[] { (lb2[0], semis[0]), (lb2[1], semis[1]) })
        {
            var from = Box(layout, source);
            var to = Box(layout, target);
            Assert.Contains(layout.Connectors, c => c.X1 == from.RightX && c.Y1 == from.CenterY);
            AssertEntersBottom(layout, to);
        }

        Assert.DoesNotContain(layout.Connectors, c => c.X1 == c.X2 && c.Y1 == c.Y2);
    }
}
