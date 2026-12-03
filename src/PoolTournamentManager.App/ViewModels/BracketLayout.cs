using CommunityToolkit.Mvvm.ComponentModel;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.App.ViewModels;

/// <summary>
/// A fully positioned bracket tree ready for a Canvas: match boxes, elbow connectors, round
/// headers and section labels, all in absolute pixel coordinates, plus the total extent so the
/// hosting ScrollViewer knows how far it scrolls. Produced by <see cref="Services.BracketLayoutBuilder"/>.
/// </summary>
public sealed class BracketLayout
{
    public List<PositionedMatchViewModel> Boxes { get; } = new();
    public List<BracketConnectorViewModel> Connectors { get; } = new();
    public List<BracketLabelViewModel> Headers { get; } = new();
    public List<BracketLabelViewModel> SectionLabels { get; } = new();

    public double Width { get; set; }
    public double Height { get; set; }

    /// <summary>Horizontal distance between two round columns, as the builder laid the board out -
    /// what <see cref="HideCompleted"/> needs to tell which column a box stands in and to close the
    /// ones its filtering empties.</summary>
    public double ColumnStride { get; set; }

    public bool HasContent => Boxes.Count > 0;

    /// <summary>
    /// The match whose path the board is tracing, or null while it shows the whole bracket. Every
    /// box and connector carries the matching <c>IsDimmed</c>/<c>IsSelected</c> flags, which the
    /// templates turn into opacity - so a reader can follow one entrant's route instead of reading a
    /// field of identical lines.
    /// </summary>
    public Guid? TracedNodeId { get; private set; }

    /// <summary>
    /// Shows one match's path and dims everything off it, or - with null - shows the whole board
    /// again. The path is directional: everything that fed this match, plus everything its winner and
    /// its loser go on to feed. It deliberately does not spread sideways to sibling matches that feed
    /// the same later round, which is what an undirected walk of the bracket graph would do: those are
    /// other entrant's routes, not this one's.
    /// </summary>
    /// <remarks>
    /// A node id that is no longer on the board (the selection surviving a reload that dropped that
    /// match) clears the trace rather than dimming the whole thing.
    /// </remarks>
    public void Trace(Guid? nodeId)
    {
        TracedNodeId = nodeId is { } id && Boxes.Any(b => b.Match.NodeId == id) ? nodeId : null;
        var path = TracedNodeId is { } traced ? PathFrom(traced) : null;

        foreach (var box in Boxes)
        {
            box.IsSelected = path is not null && box.Match.NodeId == TracedNodeId;
            box.IsDimmed = path is not null
                && (box.Match.NodeId is not { } node || !path.Contains(node));
        }

        foreach (var connector in Connectors)
        {
            // A segment is on the path when it joins two matches that both are. A segment the builder
            // could not attribute (no node ids) can't be shown to be part of it, so it dims.
            connector.IsDimmed = path is not null
                && !(connector.FromNode is { } from
                     && connector.ToNode is { } to
                     && path.Contains(from)
                     && path.Contains(to));
        }
    }

    /// <summary>
    /// Flags the matches that are still unfinished when their round's sudden-death time has passed,
    /// so the board shows which of the live round's boxes are under sudden death. Only the read-only
    /// Display window sets these (see DisplayWindowViewModel); the operator's board leaves them false.
    /// An empty set clears every flag - the normal state before a deadline, and for a round that has
    /// since played out.
    /// </summary>
    public void MarkSuddenDeath(IEnumerable<Guid>? nodeIds)
    {
        var flagged = nodeIds?.ToHashSet() ?? new HashSet<Guid>();
        foreach (var box in Boxes)
        {
            box.IsSuddenDeath = box.Match.NodeId is { } nodeId && flagged.Contains(nodeId);
        }
    }

    /// <summary>Which part of the board this layout is showing - see <see cref="ShowSide"/>.</summary>
    public BracketView View { get; private set; } = BracketView.All;

    /// <summary>
    /// Keeps one band of a two-band bracket - the winners side or the losers side - and drops the other
    /// band's boxes, its round headings and every line that touched them (the Grand Final, where the
    /// two bands meet, is neither band's and stays in the whole-bracket view). What is left then slides into the top-left
    /// corner and the canvas shrinks to it: the point of a band view is to read that band on its own,
    /// and the losers band sits below the whole winners one, so otherwise the view opens on empty
    /// canvas with the band a scroll away.
    /// </summary>
    public void ShowSide(BracketView view)
    {
        View = view;
        if (view == BracketView.All)
        {
            return;
        }

        var offSideNodes = Boxes
            .Where(b => !KeepsSide(b.Side, view))
            .Select(b => b.Match.NodeId)
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .ToHashSet();

        Boxes.RemoveAll(b => !KeepsSide(b.Side, view));

        if (offSideNodes.Count > 0)
        {
            Connectors.RemoveAll(c =>
                (c.FromNode is { } from && offSideNodes.Contains(from))
                || (c.ToNode is { } to && offSideNodes.Contains(to)));
        }

        Headers.RemoveAll(h => !KeepsSide(h.Side, view));

        // No section label survives: the picker already says which band this is, and a heading for the
        // band that went would sit over nothing while this band's columns carry their own round titles.
        SectionLabels.Clear();

        if (Boxes.Count == 0)
        {
            Width = 0;
            Height = 0;
            return;
        }

        // Slide the band into the top-left corner it is read from: the losers band sits below the
        // whole winners one and a column or so in, so without this the view opens on empty canvas and
        // the band is a scroll away.
        var dx = Boxes.Min(b => b.X) - BracketLayoutBuilder.LeftPad;
        var dy = Math.Min(Headers.Count > 0 ? Headers.Min(h => h.Y) : double.MaxValue, Boxes.Min(b => b.Y))
                 - BracketLayoutBuilder.TopPad;

        foreach (var box in Boxes)
        {
            box.Shift(dx, dy);
        }

        foreach (var connector in Connectors)
        {
            connector.Shift(dx, dy);
        }

        foreach (var header in Headers)
        {
            header.Shift(dx, dy);
        }

        Width = Boxes.Max(b => b.RightX) + BracketLayoutBuilder.LeftPad;
        Height = Boxes.Max(b => b.Bottom) + BracketLayoutBuilder.TopPad;
    }

    /// <summary>
    /// Whether a box or heading belongs to the band a view shows. A side's Bracket Final is a
    /// winners-side match, and a single-elimination round carries no side at all - that board is the
    /// winners side already. The Grand Final is in neither band: it is where the two meet, it sits
    /// level with the winners final rather than in either band's rows, and during a band view it would
    /// be pushed off the canvas by the slide - so it stays in the whole-bracket view.
    /// </summary>
    private static bool KeepsSide(BracketSide? side, BracketView view) => view switch
    {
        BracketView.Winners => side is null or BracketSide.Winners or BracketSide.Final,
        BracketView.Losers => side is BracketSide.Losers,
        _ => true
    };

    /// <summary>True once <see cref="HideCompleted"/> has been applied - the board is then the
    /// to-play view rather than the whole bracket.</summary>
    public bool CompletedHidden { get; private set; }

    /// <summary>
    /// Drops every match that has already finished, leaving the ones still to play - in progress or
    /// not started yet - so the board reads as a to-do list. A line that touched a finished match goes
    /// with it, because a connector to a box that is no longer drawn says nothing; a round whose
    /// matches have all finished loses its heading, and the columns after it slide left to close the
    /// gap, so the board shrinks to what is left rather than keeping the space the played part used to
    /// fill. The rows are untouched: a match still to play keeps the row it will be played in.
    /// </summary>
    public void HideCompleted()
    {
        CompletedHidden = true;

        var finished = Boxes.Where(b => b.Match.IsComplete).ToList();
        var staying = Boxes.Where(b => !b.Match.IsComplete).ToList();

        // The rows a finished match leaves behind are measured before the boxes go: a stretch of the
        // board that only finished matches filled is empty afterwards, so it can come out (see Compact).
        var rowGaps = EmptyBands(finished, staying);

        if (finished.Count > 0)
        {
            var finishedNodes = finished
                .Select(b => b.Match.NodeId)
                .Where(id => id is not null)
                .Select(id => id!.Value)
                .ToHashSet();

            foreach (var box in finished)
            {
                Boxes.Remove(box);
            }

            if (finishedNodes.Count > 0)
            {
                Connectors.RemoveAll(c =>
                    (c.FromNode is { } from && finishedNodes.Contains(from))
                    || (c.ToNode is { } to && finishedNodes.Contains(to)));
            }
        }

        Compact(rowGaps);
    }

    /// <summary>
    /// The stretches of the board's height that a finished match filled and nothing still on the board
    /// occupies - each one can come out entirely. A finished box's span is cut down by every surviving
    /// box it overlaps, so a row that is still played somewhere keeps its height, and the gaps the
    /// layout puts between rows (the row gap, the space between the two bands) are left alone unless a
    /// finished match was drawn in them.
    /// </summary>
    private static List<(double Start, double End)> EmptyBands(
        List<PositionedMatchViewModel> finished, List<PositionedMatchViewModel> staying)
    {
        var bands = new List<(double Start, double End)>();
        foreach (var box in finished)
        {
            var pieces = new List<(double Start, double End)> { (box.Y, box.Bottom) };
            foreach (var other in staying)
            {
                var remaining = new List<(double Start, double End)>();
                foreach (var (start, end) in pieces)
                {
                    if (other.Bottom <= start || other.Y >= end)
                    {
                        remaining.Add((start, end));
                        continue;
                    }

                    if (other.Y > start)
                    {
                        remaining.Add((start, other.Y));
                    }

                    if (other.Bottom < end)
                    {
                        remaining.Add((other.Bottom, end));
                    }
                }

                pieces = remaining;
            }

            bands.AddRange(pieces);
        }

        bands.Sort((left, right) => left.Start.CompareTo(right.Start));
        var merged = new List<(double Start, double End)>();
        foreach (var band in bands)
        {
            if (merged.Count > 0 && band.Start <= merged[^1].End + 0.001)
            {
                merged[^1] = (merged[^1].Start, Math.Max(merged[^1].End, band.End));
                continue;
            }

            merged.Add(band);
        }

        return merged;
    }

    /// <summary>
    /// Closes up what <see cref="HideCompleted"/> emptied. The columns a finished round leaves behind
    /// are pulled out of the board - the columns after them slide left to sit against the ones before,
    /// the lanes and drop corridors between them shrink with the gaps they live in - and the rows go
    /// the same way, so what is left sits in the top-left corner instead of floating partway down a
    /// board of empty space. A heading goes when no box of its own side is left in its column, so a
    /// round that has played out does not leave its title over somebody else's matches.
    /// </summary>
    private void Compact(List<(double Start, double End)> rowGaps)
    {
        if (Boxes.Count == 0)
        {
            Headers.Clear();
            SectionLabels.Clear();
            Width = 0;
            Height = 0;
            return;
        }

        // An anchor at both edges of every surviving column: a box or heading lands on its exact new
        // left edge, and a lane or corridor in a gap is scaled with that gap. Without a column stride
        // (a layout built by hand) the columns stay where they are and only the rows close up.
        var stride = ColumnStride;
        var boxWidth = Boxes[0].Width;
        var anchors = new List<(double From, double To)>();
        if (stride > 0 && boxWidth > 0)
        {
            var used = Boxes
                .Select(b => ColumnOf(b.X, stride))
                .Distinct()
                .OrderBy(column => column)
                .ToList();
            var position = used
                .Select((column, index) => (column, index))
                .ToDictionary(entry => entry.column, entry => entry.index);

            foreach (var column in used)
            {
                var from = BracketLayoutBuilder.LeftPad + (column * stride);
                var to = BracketLayoutBuilder.LeftPad + (position[column] * stride);
                anchors.Add((from, to));
                anchors.Add((from + boxWidth, to + boxWidth));
            }
        }

        double MapX(double x)
        {
            if (anchors.Count == 0)
            {
                return x;
            }

            if (x <= anchors[0].From)
            {
                return x + (anchors[0].To - anchors[0].From);
            }

            for (var i = 1; i < anchors.Count; i++)
            {
                if (x > anchors[i].From)
                {
                    continue;
                }

                var (from, to) = anchors[i - 1];
                var (nextFrom, nextTo) = anchors[i];
                var t = nextFrom - from <= 0 ? 0 : (x - from) / (nextFrom - from);
                return to + (t * (nextTo - to));
            }

            var last = anchors[^1];
            return x + (last.To - last.From);
        }

        // A row gap is taken out of everything below it, so a segment that crossed one comes out
        // shorter - and a horizontal run, whose ends shift by the same amount, stays horizontal.
        double MapY(double y)
        {
            var cut = 0.0;
            foreach (var (start, end) in rowGaps)
            {
                if (y <= start)
                {
                    break;
                }

                cut += Math.Min(y, end) - start;
            }

            return y - cut;
        }

        foreach (var box in Boxes)
        {
            box.MoveTo(MapX(box.X), MapY(box.Y));
        }

        foreach (var connector in Connectors)
        {
            connector.MoveEnds(MapX(connector.X1), MapX(connector.X2), MapY(connector.Y1), MapY(connector.Y2));
        }

        foreach (var header in Headers)
        {
            header.MoveTo(MapX(header.X), MapY(header.Y));
        }

        // A section label rides with the band it names, but the column it hangs over may be one the
        // close-up removes (a round that has played out). Mapping that left edge through the gaps
        // carries the label off the board - everything left of the first surviving column takes that
        // column's whole shift - so a label whose column is gone moves onto the first column at or
        // after it instead.
        double ColumnX(double x)
        {
            foreach (var (from, to) in anchors)
            {
                if (from >= x - 0.001)
                {
                    return to;
                }
            }

            return MapX(x);
        }

        foreach (var label in SectionLabels)
        {
            label.MoveTo(ColumnX(label.X), MapY(label.Y));
        }

        var occupied = Boxes
            .Select(b => (Column: Math.Round(b.X, 3), b.Side))
            .ToHashSet();
        Headers.RemoveAll(h => !occupied.Contains((Math.Round(h.X, 3), h.Side)));

        // A band whose matches have all finished takes its name with it.
        SectionLabels.RemoveAll(l => l.Side is not null && !Boxes.Any(b => b.Side == l.Side));

        Width = Boxes.Max(b => b.RightX) + BracketLayoutBuilder.LeftPad;
        Height = Boxes.Max(b => b.Bottom) + BracketLayoutBuilder.TopPad;
    }

    private static int ColumnOf(double x, double stride) =>
        (int)Math.Round((x - BracketLayoutBuilder.LeftPad) / stride);

    /// <summary>Every match from <paramref name="start"/> forwards and backwards along the node
    /// links - the two directions walked separately, never as one undirected component.</summary>
    private HashSet<Guid> PathFrom(Guid start)
    {
        var forward = new Dictionary<Guid, List<Guid>>();
        var backward = new Dictionary<Guid, List<Guid>>();
        foreach (var box in Boxes)
        {
            if (box.Match.NodeId is not { } from) continue;
            foreach (var target in new[] { box.Match.WinnerFeedsNodeId, box.Match.LoserFeedsNodeId })
            {
                if (target is not { } to) continue;
                Add(forward, from, to);
                Add(backward, to, from);
            }
        }

        var path = new HashSet<Guid> { start };
        Walk(start, forward, path);
        Walk(start, backward, path);
        return path;
    }

    private static void Add(Dictionary<Guid, List<Guid>> edges, Guid from, Guid to)
    {
        if (!edges.TryGetValue(from, out var list))
        {
            edges[from] = list = new List<Guid>();
        }
        list.Add(to);
    }

    private static void Walk(Guid start, Dictionary<Guid, List<Guid>> edges, HashSet<Guid> path)
    {
        var queue = new Queue<Guid>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            if (!edges.TryGetValue(queue.Dequeue(), out var next)) continue;
            foreach (var node in next)
            {
                if (path.Add(node))
                {
                    queue.Enqueue(node);
                }
            }
        }
    }
}

/// <summary>A match box placed on the bracket canvas.</summary>
public sealed partial class PositionedMatchViewModel : ObservableObject
{
    public MatchRowViewModel Match { get; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public double Width { get; }
    public double Height { get; }

    /// <summary>The band of a two-band bracket this match belongs to (null for the opening rounds of
    /// single elimination, which are not on a side yet). A band view keeps the matches on its side.</summary>
    public BracketSide? Side { get; }

    public double CenterY => Y + Height / 2;
    public double CenterX => X + Width / 2;
    public double RightX => X + Width;
    public double Bottom => Y + Height;

    /// <summary>True while a traced path is showing and this box is not on it.</summary>
    [ObservableProperty]
    private bool _isDimmed;

    /// <summary>True for the one match the path was traced from, which the canvas rings in the
    /// accent colour so the origin of the trace is obvious.</summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>True while this match is still unfinished and its round is past its sudden-death
    /// time, which the box template shows as a "Sudden death" flag (see
    /// <see cref="BracketLayout.MarkSuddenDeath"/>).</summary>
    [ObservableProperty]
    private bool _isSuddenDeath;

    public PositionedMatchViewModel(
        MatchRowViewModel match, double x, double y, double width, double height, BracketSide? side = null)
    {
        Match = match;
        X = x;
        Y = y;
        Width = width;
        Height = height;
        Side = side;
    }

    /// <summary>Slides the box when a view trims or closes up the board. The canvas bindings are
    /// one-way, so a new position still repaints.</summary>
    internal void Shift(double dx, double dy)
    {
        X -= dx;
        Y -= dy;
    }

    /// <summary>Puts the box at an absolute position (see <see cref="BracketLayout.HideCompleted"/>).</summary>
    internal void MoveTo(double x, double y)
    {
        X = x;
        Y = y;
    }
}

/// <summary>
/// A single straight segment of an elbow connector between two matches. <see cref="IsDashed"/> marks
/// a loser's path - the drop into the consolation bracket and the consolation winner's hand-off -
/// so the board draws winners progression solid and every place-through line dashed, which is what
/// keeps the two flows apart once the whole board is fitted to a screen.
/// </summary>
public sealed partial class BracketConnectorViewModel : ObservableObject
{
    public double X1 { get; private set; }
    public double Y1 { get; private set; }
    public double X2 { get; private set; }
    public double Y2 { get; private set; }

    public bool IsDashed { get; }

    /// <summary>The two matches this segment joins. Click-to-trace needs them: once several links
    /// share a lane, the geometry alone cannot say which one a segment belongs to.</summary>
    public Guid? FromNode { get; }
    public Guid? ToNode { get; }

    /// <summary>True while a traced path is showing and this segment is not on it.</summary>
    [ObservableProperty]
    private bool _isDimmed;

    /// <summary>
    /// Length of the segment in pixels. A dashed segment's dash pattern is fitted to this, because a
    /// stub into the top of a box is shorter than one coarse dash and would otherwise draw solid.
    /// </summary>
    public double Length => Math.Sqrt(((X2 - X1) * (X2 - X1)) + ((Y2 - Y1) * (Y2 - Y1)));

    public BracketConnectorViewModel(
        double x1, double y1, double x2, double y2, bool isDashed = false,
        Guid? fromNode = null, Guid? toNode = null)
    {
        X1 = x1;
        Y1 = y1;
        X2 = x2;
        Y2 = y2;
        IsDashed = isDashed;
        FromNode = fromNode;
        ToNode = toNode;
    }

    /// <summary>Slides the segment with the boxes when a band view trims the board.</summary>
    internal void Shift(double dx, double dy)
    {
        X1 -= dx;
        X2 -= dx;
        Y1 -= dy;
        Y2 -= dy;
    }

    /// <summary>Places the segment's two ends, for a view that closes up the columns and rows between
    /// matches.</summary>
    internal void MoveEnds(double x1, double x2, double y1, double y2)
    {
        X1 = x1;
        X2 = x2;
        Y1 = y1;
        Y2 = y2;
    }
}

/// <summary>A positioned text label (a round header or a section title).</summary>
public sealed class BracketLabelViewModel
{
    public string Text { get; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public double Width { get; }

    /// <summary>The band this heading belongs to (null when it belongs to no particular side), so a
    /// band view can take the other band's headings with it.</summary>
    public BracketSide? Side { get; }

    public BracketLabelViewModel(string text, double x, double y, double width, BracketSide? side = null)
    {
        Text = text;
        X = x;
        Y = y;
        Width = width;
        Side = side;
    }

    /// <summary>Slides the heading with its column when a band view trims the board.</summary>
    internal void Shift(double dx, double dy)
    {
        X -= dx;
        Y -= dy;
    }

    /// <summary>Puts the heading at an absolute position (see <see cref="BracketLayout.HideCompleted"/>).</summary>
    internal void MoveTo(double x, double y)
    {
        X = x;
        Y = y;
    }
}
