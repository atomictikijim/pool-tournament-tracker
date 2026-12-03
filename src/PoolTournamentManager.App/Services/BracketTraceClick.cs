using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Click-to-trace for a bracket canvas: pressing on a match box and releasing without dragging
/// selects that match's path; pressing on empty canvas and releasing without dragging clears it.
/// </summary>
/// <remarks>
/// The press and release are read from the bracket ScrollViewer's *preview* events because
/// <see cref="BracketPanZoom"/> captures the mouse on the ScrollViewer as a drag begins - including
/// a drag that starts on a card - and a captured mouse sends its release to the capturer rather than
/// to the box that was pressed. Preview runs on the way down, before that capture, so the
/// ScrollViewer always sees which box is under the pointer. A release that has travelled more than a
/// few pixels was a pan, and leaves the trace alone.
/// </remarks>
public sealed class BracketTraceClick
{
    /// <summary>How far the pointer may drift between press and release and still be a click.</summary>
    private const double DragThreshold = 4;

    private Point _pressedAt;
    private Guid? _pressedNode;
    private bool _isTracking;

    /// <summary>Call from the canvas ScrollViewer's PreviewMouseLeftButtonDown.</summary>
    public void Press(DependencyObject? source, Point at, ScrollViewer viewer)
    {
        // A press inside a score box, a table picker or the Report button belongs to that control:
        // editing a score must not re-trace the board under the user's fingers.
        if (source is null || BracketPanZoom.IsInteractiveOrigin(source, viewer))
        {
            _isTracking = false;
            return;
        }

        _isTracking = true;
        _pressedAt = at;
        _pressedNode = NodeUnder(source);
    }

    /// <summary>Call from the canvas ScrollViewer's PreviewMouseLeftButtonUp. Hands null to
    /// <paramref name="select"/> when the press landed on empty canvas, so a click on nothing clears
    /// the trace.</summary>
    public void Release(Point at, Action<Guid?> select)
    {
        if (!_isTracking)
        {
            return;
        }
        _isTracking = false;

        var dragged = Math.Abs(at.X - _pressedAt.X) > DragThreshold
                      || Math.Abs(at.Y - _pressedAt.Y) > DragThreshold;
        if (dragged)
        {
            return; // A pan, not a click.
        }

        select(_pressedNode);
    }

    /// <summary>The match box whose card contains this element, if the press landed on one.</summary>
    private static Guid? NodeUnder(DependencyObject source)
    {
        for (var node = source; node is not null; node = Parent(node))
        {
            if (node is FrameworkElement { DataContext: PositionedMatchViewModel box }
                && box.Match.NodeId is { } id)
            {
                return id;
            }
        }

        return null;
    }

    private static DependencyObject? Parent(DependencyObject node) =>
        node is Visual or Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
}
