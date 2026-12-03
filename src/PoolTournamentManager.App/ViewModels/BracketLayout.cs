using CommunityToolkit.Mvvm.ComponentModel;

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

    /// <summary>True once <see cref="HideCompleted"/> has been applied - the board is then the
    /// to-play view rather than the whole bracket.</summary>
    public bool CompletedHidden { get; private set; }

    /// <summary>
    /// Drops every match that has already finished, leaving the ones still to play - in progress or
    /// not started yet - exactly where they sit on the full bracket, so the board reads as a to-do
    /// list without losing its shape. A line that touched a finished match goes with it, because a
    /// connector to a box that is no longer drawn says nothing; the round headings and section labels
    /// stay, since they are what tells a reader where the remaining boxes sit in the flow.
    /// </summary>
    public void HideCompleted()
    {
        CompletedHidden = true;

        var finished = Boxes.Where(b => b.Match.IsComplete).ToList();
        if (finished.Count == 0)
        {
            return;
        }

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
    public double X { get; }
    public double Y { get; }
    public double Width { get; }
    public double Height { get; }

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

    public PositionedMatchViewModel(MatchRowViewModel match, double x, double y, double width, double height)
    {
        Match = match;
        X = x;
        Y = y;
        Width = width;
        Height = height;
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
    public double X1 { get; }
    public double Y1 { get; }
    public double X2 { get; }
    public double Y2 { get; }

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
}

/// <summary>A positioned text label (a round header or a section title).</summary>
public sealed class BracketLabelViewModel
{
    public string Text { get; }
    public double X { get; }
    public double Y { get; }
    public double Width { get; }

    public BracketLabelViewModel(string text, double x, double y, double width)
    {
        Text = text;
        X = x;
        Y = y;
        Width = width;
    }
}
