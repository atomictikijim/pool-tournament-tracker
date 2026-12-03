using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Turns the flat list of round groups into a positioned bracket tree, laid out the way a bracket is
/// printed: the winners bracket runs across the top from round 1 (leftmost) to its final, the final
/// stage (Modified Single Elimination's Final Four) carries on to the right of it, and the losers
/// bracket hangs below, running the same left-to-right way.
///
/// Every match that drops its loser into the losers bracket is joined to it by a drop line, and the
/// losers side's own progression - plus its hand-off back into the final stage or grand final - is
/// drawn too, so the board reads as one bracket instead of two detached ones. Single elimination has
/// no losers side, so it is simply the top band and is unchanged.
///
/// Layout is derived from each round's (Side, RoundNumber, ordered matches) plus the bracket node
/// links its rows carry (see MatchRowViewModel.NodeId / WinnerFeedsNodeId / LoserFeedsNodeId). The
/// standard pairing rules (a round with twice the matches of the adjacent round feeds pairwise; an
/// equal-count "receiving" round feeds straight across) reconstruct the tree shape, and the node
/// links add the cross-side drops that shape alone cannot express - which is what makes this work
/// for both formats that have a losers bracket. Box size is caller-supplied so the compact read-only
/// display and the taller editable operator view can share one algorithm.
/// </summary>
public static class BracketLayoutBuilder
{
    private const double ColumnGap = 96;    // horizontal room between columns, where connectors run
    private const double HeaderHeight = 32; // round-title band above each band of boxes
    private const double SectionLabelHeight = 30;
    private const double LabelGap = 18;     // room between the winners band and the losers heading
    private const double DropLaneBase = 10;  // first lane of a fan of drops, in the near half of the gap
    private const double MaxDropLaneStep = 10; // widest spacing between them, clear of the elbow riser
    private const double LaneBase = 54;     // first lane of a fan of hand-offs, in the far half of the gap
    private const double MaxLaneStep = 12;  // widest spacing between those lanes (a fan spreads to fit)
    /// <summary>Room left of column 1 for a drop to come in at its edge - also the margin a band view
    /// slides the band it keeps back to.</summary>
    public const double LeftPad = 24;

    /// <summary>Room above the top heading.</summary>
    public const double TopPad = 10;

    private readonly record struct Metrics(double BoxWidth, double BoxHeight, double RowGap)
    {
        public double ColumnStride => BoxWidth + ColumnGap;
    }

    public static BracketLayout Build(
        IReadOnlyList<RoundGroupViewModel> rounds,
        double boxWidth = 232,
        double boxHeight = 64,
        double rowGap = 22)
    {
        var m = new Metrics(boxWidth, boxHeight, rowGap);
        var layout = new BracketLayout();
        if (rounds is null || rounds.Count == 0)
        {
            return layout;
        }

        var winners = rounds.Where(r => r.Side is null or BracketSide.Winners)
            .OrderBy(r => r.RoundNumber).ToList();
        var losers = rounds.Where(r => r.Side == BracketSide.Losers)
            .OrderBy(r => r.RoundNumber).ToList();
        var grandFinals = rounds.Where(r => r.Side == BracketSide.GrandFinal)
            .OrderBy(r => r.RoundNumber).ToList();
        var finals = rounds.Where(r => r.Side == BracketSide.Final)
            .OrderBy(r => r.RoundNumber).ToList();

        var isDouble = losers.Count > 0 || grandFinals.Count > 0;

        var headerY = TopPad + (isDouble ? SectionLabelHeight : 0);
        var bandTop = headerY + HeaderHeight;

        // Node id -> positioned box, and node id -> which side of the bracket it belongs to, so the
        // drop lines can be drawn off the bracket graph once every box has its position. "drawn"
        // remembers the pairs the per-side chains already joined, so nothing is drawn twice.
        var byNode = new Dictionary<Guid, PositionedMatchViewModel>();
        var nodeSide = new Dictionary<Guid, BracketSide?>();
        var drawn = new HashSet<(Guid From, Guid To)>();

        // ---- Winners band: round 1 on the left, progressing rightward ---------------------------
        var winnersBoxes = LayoutSide(layout, m, winners, Columns(0, winners.Count), bandTop, headerY,
            firstColumnCenterY: null, byNode, nodeSide, drawn);

        // Final stage (each modified-elimination pod's Final Four -> Bracket Final) is a continuation
        // of the winners progression, so it renders as trailing columns whose first one is fed by the
        // winners side's last: the semifinals sit level with the round-2 boxes their winners come
        // from, the bracket final is centred between its two semifinals, and the elbows join them up.
        var rightCursor = winners.Count;
        if (finals.Count > 0)
        {
            var lastWinnersColumn = winners.Count > 0 ? ColumnBoxes(winnersBoxes, winners[^1]) : null;
            LayoutSide(layout, m, finals, Columns(rightCursor, finals.Count), bandTop, headerY,
                firstColumnCenterY: null, byNode, nodeSide, drawn,
                previousColumn: lastWinnersColumn);
            rightCursor += finals.Count;
        }

        // ---- Losers band columns, worked out before the Grand Final --------------------------------
        // Both bands are positioned first because the Grand Final is the last match on the board and
        // has to sit one column right of whichever band runs furthest. LB Round 1 takes the tournament
        // start's losers, but it is round 2 of the event: the losers bracket's first round lines up
        // under the winners side's first round - one column right of the tournament start - and every
        // later losers round follows it from there.
        var dropSources = losers.Count > 0
            ? DropSources(layout)
            : new Dictionary<Guid, List<PositionedMatchViewModel>>();
        var losersColumns = losers.Count > 0
            ? LosersColumns(losers, dropSources, m).Select(c => c + 1).ToList()
            : new List<double>();

        // ---- Grand final(s): trailing column on the far right, level with the winners final ------
        var boardCursor = rightCursor;
        if (losersColumns.Count > 0)
        {
            boardCursor = Math.Max(boardCursor, (int)Math.Round(losersColumns[^1]) + 1);
        }

        var winnersFinal = winners.Count > 0 ? winnersBoxes.GetValueOrDefault(Key(winners[^1], 0)) : null;
        PositionedMatchViewModel? previousGf = null;
        for (var i = 0; i < grandFinals.Count; i++)
        {
            var round = grandFinals[i];
            if (round.Matches.Count == 0) continue;

            var x = LeftPad + (boardCursor + i) * m.ColumnStride;
            var centerY = winnersFinal?.CenterY ?? bandTop + m.BoxHeight / 2;
            var y = centerY - m.BoxHeight / 2;

            layout.Headers.Add(new BracketLabelViewModel(round.Title, x, headerY, m.BoxWidth, round.Side));
            var box = new PositionedMatchViewModel(
                round.Matches[0], x, y, m.BoxWidth, m.BoxHeight, round.Side);
            layout.Boxes.Add(box);
            Remember(byNode, nodeSide, box, round.Side);

            if (i == 0)
            {
                if (winnersFinal is not null)
                {
                    AddConnector(layout, winnersFinal, box);
                    Remember(drawn, winnersFinal, box);
                }
            }
            else if (previousGf is not null)
            {
                AddConnector(layout, previousGf, box);
                Remember(drawn, previousGf, box);
            }

            previousGf = box;
        }

        var winnersBandBottom = layout.Boxes.Count > 0
            ? layout.Boxes.Max(b => b.Bottom)
            : bandTop + m.BoxHeight;

        // ---- Losers band: below the winners band, running the same left-to-right way -------------
        var losersLabelY = winnersBandBottom;

        var crossLinkCorridorY = winnersBandBottom;
        if (losers.Count > 0)
        {
            losersLabelY = winnersBandBottom + LabelGap;
            var losersHeaderY = losersLabelY + SectionLabelHeight;
            var losersBandTop = losersHeaderY + HeaderHeight;

            var anchors = FirstLosersAnchors(losers[0], dropSources);

            // Lay the band out as though its first column sat level with the boxes dropping into it,
            // then drop the whole band below the winners one by as much. The shape is what matters: a
            // round taking one drop per box then lands directly under the boxes it receives from, so
            // those drop lines are short vertical runs instead of long diagonals across the board.
            var probe = new BracketLayout();
            var probeBoxes = LayoutSide(probe, m, losers, losersColumns, losersBandTop, losersHeaderY,
                firstColumnCenterY: null,
                new Dictionary<Guid, PositionedMatchViewModel>(), new Dictionary<Guid, BracketSide?>(),
                new HashSet<(Guid, Guid)>(),
                previousColumn: anchors, connectFromRound: int.MaxValue);
            var shift = losersBandTop - probeBoxes.Values.Min(b => b.Y);

            // The channel the drop lines share: a clear strip between the two bands, below every
            // winners box and above every losers one, so a drop can always cross the board there.
            crossLinkCorridorY = winnersBandBottom + LabelGap / 2;

            LayoutSide(layout, m, losers, losersColumns, losersBandTop, losersHeaderY,
                firstColumnCenterY: null, byNode, nodeSide, drawn,
                previousColumn: anchors?.Select(b => Shift(b, shift)).ToList(),
                connectFromRound: 1);
        }

        if (isDouble)
        {
            // The opening column is the tournament start, not yet on either side, so the winners
            // heading runs from the second column on: the round that decides who is in the winners
            // bracket is where the winners bracket visibly begins.
            var winnersColumnsSpanned = Math.Max(1, rightCursor + grandFinals.Count);
            var winnersHeadingColumn = winners.Count > 0 ? 1 : 0;
            if (winnersColumnsSpanned > winnersHeadingColumn)
            {
                layout.SectionLabels.Add(new BracketLabelViewModel("Winners Bracket",
                    LeftPad + (winnersHeadingColumn * m.ColumnStride), TopPad,
                    (winnersColumnsSpanned - winnersHeadingColumn) * m.ColumnStride, BracketSide.Winners));
            }
            if (losers.Count > 0)
            {
                // Like the winners heading, this one starts over the band's own first column: the
                // losers band sits a column right of the tournament start (see v0.55.7), so anchoring
                // the heading at the left margin left it hanging under the opening round's boxes.
                layout.SectionLabels.Add(new BracketLabelViewModel("Losers Bracket",
                    LeftPad + (losersColumns[0] * m.ColumnStride), losersLabelY,
                    (losersColumns[^1] + 1 - losersColumns[0]) * m.ColumnStride, BracketSide.Losers));
            }
        }

        // Everything the per-side chains could not draw: the drop lines, and the losers side's
        // hand-off into the final stage / grand final. Both cross sides, so no chain owns them.
        DrawMissingLinks(layout, m, byNode, nodeSide, drawn, crossLinkCorridorY);

        var maxRight = layout.Boxes.Count > 0 ? layout.Boxes.Max(b => b.RightX) : LeftPad + m.BoxWidth;
        var maxBottom = layout.Boxes.Count > 0 ? layout.Boxes.Max(b => b.Bottom) : bandTop + m.BoxHeight;
        layout.Width = maxRight + LeftPad;
        layout.Height = maxBottom + TopPad;
        layout.ColumnStride = m.ColumnStride;
        return layout;
    }

    /// <summary>
    /// Positions one band of the bracket into columns and returns each match box keyed by
    /// (round, index). <paramref name="columns"/> gives each round's column position.
    /// <paramref name="firstColumnCenterY"/>, when set, centres the first column on it; otherwise the
    /// first column is top-aligned at <paramref name="bandTop"/>. When <paramref name="previousColumn"/> is
    /// given it acts as the column before the first round - either as a feeder to draw elbows from,
    /// or purely as a shape to line the first round up with. <paramref name="connectFromRound"/> says
    /// from which round of this band those elbows are drawn: the losers band aligns its first round
    /// to the boxes dropping into it but must not connect to them (those links are dashed drops owned
    /// by DrawMissingLinks), while every later losers round is joined to the one before it.
    /// </summary>
    private static Dictionary<string, PositionedMatchViewModel> LayoutSide(
        BracketLayout layout,
        Metrics m,
        List<RoundGroupViewModel> sideRounds,
        IReadOnlyList<double> columns,
        double bandTop,
        double headerY,
        double? firstColumnCenterY,
        Dictionary<Guid, PositionedMatchViewModel> byNode,
        Dictionary<Guid, BracketSide?> nodeSide,
        HashSet<(Guid From, Guid To)> drawn,
        List<PositionedMatchViewModel>? previousColumn = null,
        int connectFromRound = 0)
    {
        var boxes = new Dictionary<string, PositionedMatchViewModel>();

        for (var roundIndex = 0; roundIndex < sideRounds.Count; roundIndex++)
        {
            var round = sideRounds[roundIndex];
            var x = LeftPad + columns[roundIndex] * m.ColumnStride;
            layout.Headers.Add(new BracketLabelViewModel(round.Title, x, headerY, m.BoxWidth, round.Side));

            var column = new List<PositionedMatchViewModel>();
            var count = round.Matches.Count;
            var prevCount = previousColumn?.Count ?? 0;

            for (var i = 0; i < count; i++)
            {
                double centerY;
                var feeders = new List<PositionedMatchViewModel>();

                if (previousColumn is null || prevCount == 0)
                {
                    // First column of this band: even vertical spacing, either centred on the given
                    // centre or top-aligned at the band top.
                    var columnHeight = count * m.BoxHeight + (count - 1) * m.RowGap;
                    var top = firstColumnCenterY is { } cy ? cy - columnHeight / 2 : bandTop;
                    centerY = top + m.BoxHeight / 2 + i * (m.BoxHeight + m.RowGap);
                }
                else if (prevCount == 2 * count)
                {
                    // Standard pairing: two feeders per box, centred between them.
                    feeders.Add(previousColumn[2 * i]);
                    feeders.Add(previousColumn[2 * i + 1]);
                    centerY = (feeders[0].CenterY + feeders[1].CenterY) / 2;
                }
                else if (prevCount == count)
                {
                    // "Receiving" round (losers bracket): each box lines up with its single feeder.
                    feeders.Add(previousColumn[i]);
                    centerY = feeders[0].CenterY;
                }
                else
                {
                    // Irregular fan-in: fall back to even spacing, no connectors (avoids crossings).
                    centerY = bandTop + m.BoxHeight / 2 + i * (m.BoxHeight + m.RowGap);
                }

                var y = centerY - m.BoxHeight / 2;
                var box = new PositionedMatchViewModel(
                    round.Matches[i], x, y, m.BoxWidth, m.BoxHeight, round.Side);
                boxes[Key(round, i)] = box;
                column.Add(box);
                layout.Boxes.Add(box);
                Remember(byNode, nodeSide, box, round.Side);

                if (roundIndex >= connectFromRound)
                {
                    foreach (var feeder in feeders)
                    {
                        AddConnector(layout, feeder, box);
                        Remember(drawn, feeder, box);
                    }
                }
            }

            previousColumn = column;
        }

        return boxes;
    }

    /// <summary>
    /// Draws the three-segment elbow the round chains use: out of the feeder's right edge, along the
    /// column gap, and into the target's left edge - the flow of every band, which now runs left to
    /// right on both the winners and the losers side.
    /// </summary>
    private static void AddConnector(BracketLayout layout, PositionedMatchViewModel from, PositionedMatchViewModel to)
    {
        var fromX = from.RightX;
        var toX = to.X;
        var midX = (fromX + toX) / 2;
        var fromY = from.CenterY;
        var toY = to.CenterY;

        if (fromY == toY)
        {
            // Level boxes (a round that receives one player per box) join with one straight line -
            // an elbow here would have a zero-length riser and draw the same segment three times.
            AddSegment(layout, from, to, fromX, fromY, toX, toY);
            return;
        }

        // Winners progression: solid, so it reads apart from the dashed place-through lines.
        AddSegment(layout, from, to, fromX, fromY, midX, fromY); // out of feeder
        AddSegment(layout, from, to, midX, fromY, midX, toY);    // vertical riser
        AddSegment(layout, from, to, midX, toY, toX, toY);       // into target
    }

    /// <summary>
    /// One straight segment of a connector, tagged with the two matches it joins. Those tags are what
    /// click-to-trace reads: once a fan of links shares a gap, the geometry alone cannot say which
    /// link a line belongs to.
    /// </summary>
    private static void AddSegment(
        BracketLayout layout,
        PositionedMatchViewModel from,
        PositionedMatchViewModel to,
        double x1,
        double y1,
        double x2,
        double y2,
        bool isDashed = false) =>
        layout.Connectors.Add(new BracketConnectorViewModel(
            x1, y1, x2, y2, isDashed, from.Match.NodeId, to.Match.NodeId));

    /// <summary>
    /// Every box whose loser plays on, keyed by the node that loser drops into. Read from the rows'
    /// node links, so it needs no knowledge of the format's round shape.
    /// </summary>
    private static Dictionary<Guid, List<PositionedMatchViewModel>> DropSources(BracketLayout layout)
    {
        var sources = new Dictionary<Guid, List<PositionedMatchViewModel>>();
        foreach (var box in layout.Boxes)
        {
            if (box.Match.LoserFeedsNodeId is not { } target) continue;
            if (!sources.TryGetValue(target, out var list))
            {
                sources[target] = list = new List<PositionedMatchViewModel>();
            }
            list.Add(box);
        }
        return sources;
    }

    /// <summary>
    /// One column position per losers round: a round that receives drops sits under the winners round
    /// dropping into it, so its drop lines fall as straight as the band allows; a round with no drops
    /// of its own (a consolidation round) takes the next column along. Every round still moves at
    /// least one whole column right of the one before it, because the boxes are wider than half a
    /// column and a fractional step would put two rounds on top of each other.
    /// </summary>
    private static List<double> LosersColumns(
        List<RoundGroupViewModel> losers,
        Dictionary<Guid, List<PositionedMatchViewModel>> dropSources,
        Metrics m)
    {
        var columns = new List<double>();
        foreach (var round in losers)
        {
            double? sourceColumn = null;
            foreach (var row in round.Matches)
            {
                if (row.NodeId is { } id && dropSources.TryGetValue(id, out var feeders) && feeders.Count > 0)
                {
                    sourceColumn = ColumnOf(feeders.OrderBy(f => f.CenterY).First(), m);
                    break;
                }
            }

            var column = sourceColumn ?? columns.Count;
            if (columns.Count > 0 && column < columns[^1] + 1)
            {
                column = columns[^1] + 1;
            }
            columns.Add(column);
        }
        return columns;
    }

    /// <summary>
    /// The boxes a losers bracket's first round receives its drops from, in the order the pairing
    /// rule expects (each target's own feeders, nearest first) - so the round can be laid out level
    /// with them and only then dropped below the winners band.
    /// </summary>
    private static List<PositionedMatchViewModel>? FirstLosersAnchors(
        RoundGroupViewModel firstLosersRound,
        Dictionary<Guid, List<PositionedMatchViewModel>> dropSources)
    {
        var anchors = new List<PositionedMatchViewModel>();
        foreach (var row in firstLosersRound.Matches)
        {
            if (row.NodeId is { } id && dropSources.TryGetValue(id, out var feeders) && feeders.Count > 0)
            {
                anchors.AddRange(feeders.OrderBy(f => f.CenterY));
            }
        }
        return anchors.Count > 0 ? anchors : null;
    }

    /// <summary>
    /// Draws every link the per-side chains could not: the drop lines (a winners-bracket loser
    /// falling into the losers bracket) and the losers bracket's hand-off into the final stage or
    /// grand final. Both cross sides of the bracket, so no chain can own them, and both are read off
    /// the node links rather than guessed from round counts.
    /// </summary>
    private static void DrawMissingLinks(
        BracketLayout layout,
        Metrics m,
        Dictionary<Guid, PositionedMatchViewModel> byNode,
        Dictionary<Guid, BracketSide?> nodeSide,
        HashSet<(Guid From, Guid To)> drawn,
        double corridorY)
    {
        var links = new List<(PositionedMatchViewModel From, PositionedMatchViewModel To)>();
        foreach (var box in layout.Boxes)
        {
            if (box.Match.NodeId is not { } from) continue;
            CollectLink(box, from, box.Match.WinnerFeedsNodeId, byNode, nodeSide, drawn, links);
            CollectLink(box, from, box.Match.LoserFeedsNodeId, byNode, nodeSide, drawn, links);
        }

        // A fan of links leaving one column - the drops into the consolation boxes, or the
        // consolation winners climbing into their semifinals - gets one lane per box it feeds, the
        // topmost target taking the lane nearest the column and the ones below it stepping outward.
        // The sources run top to bottom in the order of the boxes they feed, so that nests the fan:
        // the lanes stay parallel, nothing crosses, and each line can be followed by eye from the
        // match to the box it fills. Sharing one channel turned a fan into a rail with taps, which
        // was true but unreadable.
        // Lanes are numbered per gap and per family rather than per column, because a column is not the
        // only source of links into a gap: a wide bracket hops a drop across the corridor into the gap
        // beside its target, and those hops must not land on a lane another column already took.
        var lanes = new Dictionary<(Guid From, Guid To), (int Index, int Count)>();
        foreach (var fan in links.GroupBy(l => (Gap: LaneGap(l.From, l.To, m), SameColumn: SameColumn(l.From, l.To, m))))
        {
            var targets = fan
                .GroupBy(l => l.To.Match.NodeId ?? Guid.Empty)
                .OrderBy(g => g.First().To.CenterY)
                .ToList();

            for (var i = 0; i < targets.Count; i++)
            {
                foreach (var link in targets[i])
                {
                    lanes[(link.From.Match.NodeId ?? Guid.Empty, link.To.Match.NodeId ?? Guid.Empty)] =
                        (i, targets.Count);
                }
            }
        }

        foreach (var (from, to) in links)
        {
            var laneIndex = 0;
            var laneCount = 1;
            if (lanes.TryGetValue((from.Match.NodeId ?? Guid.Empty, to.Match.NodeId ?? Guid.Empty), out var lane))
            {
                laneIndex = lane.Item1;
                laneCount = Math.Max(1, lane.Item2);
            }
            AddCrossLink(layout, m, from, to, corridorY, laneIndex, laneCount);
        }
    }

    /// <summary>
    /// Adds the cross-side link <paramref name="from"/> -> <paramref name="toId"/> to the drawing
    /// list, unless it is inside one side (the round chains draw those) or already drawn.
    /// </summary>
    private static void CollectLink(
        PositionedMatchViewModel from,
        Guid fromId,
        Guid? toId,
        Dictionary<Guid, PositionedMatchViewModel> byNode,
        Dictionary<Guid, BracketSide?> nodeSide,
        HashSet<(Guid From, Guid To)> drawn,
        List<(PositionedMatchViewModel From, PositionedMatchViewModel To)> links)
    {
        if (toId is not { } to || !byNode.TryGetValue(to, out var target))
        {
            return;
        }

        // Within one side the round chains already drew what they could; only cross-side links are
        // left, and those are exactly the drops and the losers hand-off.
        if (nodeSide.TryGetValue(fromId, out var fromSide)
            && nodeSide.TryGetValue(to, out var toSide)
            && fromSide == toSide)
        {
            return;
        }

        if (!drawn.Add((fromId, to)))
        {
            return;
        }

        links.Add((from, target));
    }

    /// <summary>
    /// Joins two boxes that live on different lines of the board.
    ///
    /// A win and a loss leave a box by different sides, which is what makes the two flows legible at a
    /// glance: a winner moving on leaves the right edge, and a player who lost leaves the underside of
    /// the box they lost in and joins their next match at that box's left edge.
    ///
    /// <paramref name="lane"/> is what keeps a fan of links readable: every box a fan feeds gets a
    /// lane of its own, so four round-1 losers falling into four consolation boxes are four parallel
    /// runs rather than one shared rail with taps that all look alike.
    /// </summary>
    private static void AddCrossLink(
        BracketLayout layout,
        Metrics m,
        PositionedMatchViewModel from,
        PositionedMatchViewModel to,
        double corridorY,
        int lane,
        int laneCount)
    {
        var offset = Math.Max(6, m.RowGap / 2);
        var below = to.CenterY >= from.CenterY;

        // Both kinds of link run in a lane of their own in the column gap beside the box they left,
        // but in separate halves of it: drops in the near half, in front of that column's elbow riser;
        // hand-offs in the far half, beyond it. Within its half a fan spreads to fit, so four lanes
        // sit 10px apart and a bigger fan tightens only as much as it must - always one line per box
        // fed.
        var (familyBase, familyLimit, familyMaxStep) = below
            ? (DropLaneBase, (ColumnGap / 2) - 8, MaxDropLaneStep)
            : (LaneBase, ColumnGap - 6, MaxLaneStep);
        var laneStep = Math.Min(familyMaxStep, (familyLimit - familyBase) / Math.Max(1, laneCount - 1));
        var laneOffset = familyBase + lane * laneStep;
        var laneX = from.RightX + laneOffset;

        // Every segment of a loser's path is dashed, so at a glance the solid lines are the winners
        // moving on and the dashed ones are places being carried through the consolation bracket.
        if (below)
        {
            // A loss: out of the underside of the box it was lost in, down a lane of its own beside
            // that column, then - for a box more than one column away - across the clear corridor
            // between the bands, before hooking in at the left edge of the box it fills. Each drop
            // keeps its own lane the whole way, so no two runs share a rail.
            var dropLeaveY = from.Bottom + offset;
            var dropRowGapY = to.Y - offset;               // the empty row gap just above the box it fills
            var dropArrivalX = Math.Max(4, to.X - offset);
            var dropFar = Math.Abs(ColumnOf(to, m) - ColumnOf(from, m)) > 1.001;
            var dropToLaneX = dropFar ? to.RightX + laneOffset : laneX;

            AddSegment(layout, from, to, from.CenterX, from.Bottom, from.CenterX, dropLeaveY, isDashed: true);
            AddSegment(layout, from, to, from.CenterX, dropLeaveY, laneX, dropLeaveY, isDashed: true);

            if (dropFar)
            {
                AddSegment(layout, from, to, laneX, dropLeaveY, laneX, corridorY, isDashed: true);
                AddSegment(layout, from, to, laneX, corridorY, dropToLaneX, corridorY, isDashed: true);
                AddSegment(layout, from, to, dropToLaneX, corridorY, dropToLaneX, dropRowGapY, isDashed: true);
            }
            else
            {
                AddSegment(layout, from, to, laneX, dropLeaveY, laneX, dropRowGapY, isDashed: true);
            }

            if (Math.Abs(dropToLaneX - dropArrivalX) > 0.01)
            {
                AddSegment(layout, from, to, dropToLaneX, dropRowGapY, dropArrivalX, dropRowGapY, isDashed: true);
            }

            AddSegment(layout, from, to, dropArrivalX, dropRowGapY, dropArrivalX, to.CenterY, isDashed: true);
            AddSegment(layout, from, to, dropArrivalX, to.CenterY, to.X, to.CenterY, isDashed: true);
            return;
        }

        // A win that climbs into a box higher up the board - the losers hand-off into a semifinal: out
        // of the right edge, up a lane beyond the riser, then into the target's underside. When the
        // target is more than one column away the climb goes up to the clear corridor between the
        // bands and crosses there, so it never runs under a row of boxes.
        var rowGapY = to.Bottom + offset;
        var farTarget = Math.Abs(ColumnOf(to, m) - ColumnOf(from, m)) > 1.001;
        var toLaneX = farTarget ? to.RightX + laneOffset : laneX;

        AddSegment(layout, from, to, from.RightX, from.CenterY, laneX, from.CenterY, isDashed: true);
        if (farTarget)
        {
            AddSegment(layout, from, to, laneX, from.CenterY, laneX, corridorY, isDashed: true);
            AddSegment(layout, from, to, laneX, corridorY, toLaneX, corridorY, isDashed: true);
            AddSegment(layout, from, to, toLaneX, corridorY, toLaneX, rowGapY, isDashed: true);
        }
        else
        {
            AddSegment(layout, from, to, laneX, from.CenterY, laneX, rowGapY, isDashed: true);
        }

        if (Math.Abs(toLaneX - to.CenterX) > 0.01)
        {
            AddSegment(layout, from, to, toLaneX, rowGapY, to.CenterX, rowGapY, isDashed: true);
        }

        AddSegment(layout, from, to, to.CenterX, rowGapY, to.CenterX, to.Bottom, isDashed: true);
    }

    private static bool SameColumn(PositionedMatchViewModel from, PositionedMatchViewModel to, Metrics m) =>
        Math.Abs(ColumnOf(to, m) - ColumnOf(from, m)) < 0.001;

    /// <summary>
    /// The column edge whose gap holds a link's lane: the feeder's own, unless the target is more than
    /// one column away - then the link hops the corridor and runs up the gap beside the target.
    /// </summary>
    private static double LaneGap(PositionedMatchViewModel from, PositionedMatchViewModel to, Metrics m) =>
        Math.Abs(ColumnOf(to, m) - ColumnOf(from, m)) > 1.001 ? to.RightX : from.RightX;

    private static double ColumnOf(PositionedMatchViewModel box, Metrics m) => (box.X - LeftPad) / m.ColumnStride;

    private static PositionedMatchViewModel Shift(PositionedMatchViewModel box, double down) =>
        new(box.Match, box.X, box.Y + down, box.Width, box.Height, box.Side);

    private static List<PositionedMatchViewModel> ColumnBoxes(
        Dictionary<string, PositionedMatchViewModel> boxes, RoundGroupViewModel round) =>
        Enumerable.Range(0, round.Matches.Count).Select(i => boxes[Key(round, i)]).ToList();

    private static IReadOnlyList<double> Columns(int first, int count) =>
        Enumerable.Range(0, count).Select(i => (double)(first + i)).ToList();

    private static void Remember(
        Dictionary<Guid, PositionedMatchViewModel> byNode,
        Dictionary<Guid, BracketSide?> nodeSide,
        PositionedMatchViewModel box,
        BracketSide? side)
    {
        if (box.Match.NodeId is not { } id) return;
        byNode[id] = box;
        nodeSide[id] = side;
    }

    private static void Remember(HashSet<(Guid From, Guid To)> drawn, PositionedMatchViewModel from, PositionedMatchViewModel to)
    {
        if (from.Match.NodeId is not { } fromId || to.Match.NodeId is not { } toId) return;
        drawn.Add((fromId, toId));
    }

    private static string Key(RoundGroupViewModel round, int index) => $"{round.Side}:{round.RoundNumber}:{index}";
}
