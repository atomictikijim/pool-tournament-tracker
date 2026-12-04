using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Drag-to-pan and wheel-to-zoom for the bracket <see cref="ScrollViewer"/>s (the Tournament tab and
/// both scaled panels of the Display window). Enabled per ScrollViewer through the attached
/// properties below:
/// <code>
/// services:BracketPanZoom.IsEnabled="True"
/// services:BracketPanZoom.Zoom="{Binding BracketZoom}"
/// services:BracketPanZoom.ZoomInCommand="{Binding ZoomBracketInCommand}"
/// services:BracketPanZoom.ZoomOutCommand="{Binding ZoomBracketOutCommand}"
/// </code>
/// Zooming stays the view-model's job - the commands clamp to the same range the +/- buttons use -
/// so this only decides *when* to zoom, and re-scrolls afterwards so the point under the pointer
/// stays where it was instead of the view jumping towards the top-left corner. Panning is a
/// grab-and-drag on the bracket's empty space, or a middle-button drag anywhere; a left-drag that
/// starts on a score box, table picker or button belongs to that control, not to the pan.
/// </summary>
public static class BracketPanZoom
{
    /// <summary>Set on a ScrollViewer to turn both gestures on. Off by default, so the round-robin
    /// list on the Tournament tab keeps its ordinary wheel scrolling.</summary>
    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled", typeof(bool), typeof(BracketPanZoom),
            new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>The live scale factor (bound two-way to the view-model's BracketZoom). Read before and
    /// after a wheel zoom so the scroll offsets can be corrected by the ratio between the two.</summary>
    public static readonly DependencyProperty ZoomProperty =
        DependencyProperty.RegisterAttached(
            "Zoom", typeof(double), typeof(BracketPanZoom),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty ZoomInCommandProperty =
        DependencyProperty.RegisterAttached(
            "ZoomInCommand", typeof(ICommand), typeof(BracketPanZoom), new PropertyMetadata(null));

    public static readonly DependencyProperty ZoomOutCommandProperty =
        DependencyProperty.RegisterAttached(
            "ZoomOutCommand", typeof(ICommand), typeof(BracketPanZoom), new PropertyMetadata(null));

    /// <summary>Per-ScrollViewer drag state. Kept as an attached property rather than a static
    /// dictionary so nothing outlives the element it belongs to.</summary>
    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached(
            "State", typeof(PanState), typeof(BracketPanZoom), new PropertyMetadata(null));

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);
    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetZoom(DependencyObject element, double value) => element.SetValue(ZoomProperty, value);
    public static double GetZoom(DependencyObject element) => (double)element.GetValue(ZoomProperty);

    public static void SetZoomInCommand(DependencyObject element, ICommand? value) => element.SetValue(ZoomInCommandProperty, value);
    public static ICommand? GetZoomInCommand(DependencyObject element) => (ICommand?)element.GetValue(ZoomInCommandProperty);

    public static void SetZoomOutCommand(DependencyObject element, ICommand? value) => element.SetValue(ZoomOutCommandProperty, value);
    public static ICommand? GetZoomOutCommand(DependencyObject element) => (ICommand?)element.GetValue(ZoomOutCommandProperty);

    private static PanState? GetState(DependencyObject element) => (PanState?)element.GetValue(StateProperty);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ScrollViewer viewer)
        {
            return;
        }

        if (e.NewValue is true)
        {
            viewer.SetValue(StateProperty, new PanState());
            viewer.PreviewMouseWheel += OnPreviewMouseWheel;
            viewer.PreviewMouseDown += OnPreviewMouseDown;
            viewer.PreviewMouseUp += OnPreviewMouseUp;
            viewer.PreviewMouseMove += OnPreviewMouseMove;
            viewer.LostMouseCapture += OnLostMouseCapture;
        }
        else
        {
            viewer.PreviewMouseWheel -= OnPreviewMouseWheel;
            viewer.PreviewMouseDown -= OnPreviewMouseDown;
            viewer.PreviewMouseUp -= OnPreviewMouseUp;
            viewer.PreviewMouseMove -= OnPreviewMouseMove;
            viewer.LostMouseCapture -= OnLostMouseCapture;
            viewer.SetValue(StateProperty, null);
        }
    }

    // ----- Zoom: plain mouse wheel, anchored at the pointer ------------------------------------

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer viewer || e.Delta == 0)
        {
            return;
        }

        var zoomIn = GetZoomInCommand(viewer);
        var zoomOut = GetZoomOutCommand(viewer);
        var command = e.Delta > 0 ? zoomIn : zoomOut;
        if (command is null || !command.CanExecute(null))
        {
            return; // Nothing bound to zoom with: leave the wheel to the ScrollViewer.
        }

        var previousZoom = GetZoom(viewer);
        if (previousZoom <= 0)
        {
            return;
        }

        var anchor = e.GetPosition(viewer);
        var previousHorizontalOffset = viewer.HorizontalOffset;
        var previousVerticalOffset = viewer.VerticalOffset;

        e.Handled = true;
        command.Execute(null);

        // The command set the view-model property, whose two-way binding updates Zoom here, but the
        // ScrollViewer's extent is only recomputed by a layout pass - so force one before moving the
        // offsets, otherwise they clamp against the old (stale) extent.
        viewer.UpdateLayout();

        var scale = GetZoom(viewer) / previousZoom;
        if (double.IsNaN(scale) || double.IsInfinity(scale) || Math.Abs(scale - 1.0) < 0.0001)
        {
            return; // Hit the zoom clamp, or the binding never changed: nothing to re-anchor.
        }

        // Content point under the pointer stays under the pointer: it was at
        // (pointer + offset) / oldZoom and must sit at (pointer + newOffset) / newZoom.
        viewer.ScrollToHorizontalOffset(Math.Max(0, (anchor.X + previousHorizontalOffset) * scale - anchor.X));
        viewer.ScrollToVerticalOffset(Math.Max(0, (anchor.Y + previousVerticalOffset) * scale - anchor.Y));
    }

    // ----- Pan: grab anywhere non-interactive, or anywhere with the middle button --------------

    private static void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not ScrollViewer viewer)
        {
            return;
        }

        var middleButton = e.ChangedButton == MouseButton.Middle;
        var onEmptySpace = e.ChangedButton == MouseButton.Left
                           && !IsInteractiveOrigin(e.OriginalSource as DependencyObject, viewer);
        if (!middleButton && !onEmptySpace)
        {
            return;
        }

        BeginPan(viewer, e);
    }

    private static void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not ScrollViewer viewer)
        {
            return;
        }

        var state = GetState(viewer);
        if (state is null || !state.IsPanning)
        {
            return;
        }

        // Measured from the drag's start point/offsets rather than the previous move event, so the
        // content tracks the pointer exactly even when the offsets get clamped at an edge.
        var current = e.GetPosition(viewer);
        viewer.ScrollToHorizontalOffset(state.StartHorizontalOffset - (current.X - state.Start.X));
        viewer.ScrollToVerticalOffset(state.StartVerticalOffset - (current.Y - state.Start.Y));
    }

    private static void OnPreviewMouseUp(object sender, MouseButtonEventArgs e) => EndPan(sender as ScrollViewer);

    private static void OnLostMouseCapture(object sender, MouseEventArgs e) => EndPan(sender as ScrollViewer);

    private static void BeginPan(ScrollViewer viewer, MouseButtonEventArgs e)
    {
        var state = GetState(viewer);
        if (state is null || state.IsPanning
            || (viewer.ScrollableWidth <= 0 && viewer.ScrollableHeight <= 0))
        {
            return; // Nothing to move: the whole bracket is already on screen.
        }

        state.IsPanning = true;
        state.Start = e.GetPosition(viewer);
        state.StartHorizontalOffset = viewer.HorizontalOffset;
        state.StartVerticalOffset = viewer.VerticalOffset;
        state.PreviousCursor = viewer.Cursor;

        viewer.Cursor = Cursors.SizeAll;
        viewer.CaptureMouse();
    }

    private static void EndPan(ScrollViewer? viewer)
    {
        if (viewer is null)
        {
            return;
        }

        var state = GetState(viewer);
        if (state is null || !state.IsPanning)
        {
            return;
        }

        state.IsPanning = false;
        viewer.Cursor = state.PreviousCursor;
        if (viewer.IsMouseCaptured)
        {
            viewer.ReleaseMouseCapture();
        }
    }

    /// <summary>True when the click landed on something that handles its own dragging/clicking -
    /// a score box, the table picker, the Report button, or a scrollbar - so the pan must keep its
    /// hands off. Walks the visual tree up to the ScrollViewer, falling back to the logical tree for
    /// non-visual nodes (a TextBlock's Run, for instance).</summary>
    internal static bool IsInteractiveOrigin(DependencyObject? source, ScrollViewer stopAt)
    {
        // A ComboBox hosts its drop-down in a popup window of its own, so an item in it is not a
        // visual descendant of the ScrollViewer at all - the walk below climbs to the drop-down's
        // PopupRoot and stops there, never reaching the picker it belongs to. Treat a press from
        // another window as that control's: capturing the mouse for a pan here would take the
        // mouse-up away from the item before the ComboBox could commit it, so the table picker
        // sprang back to blank the moment a table was clicked. Selecting the same table with the
        // arrow keys and Enter always worked, which is how this stayed hidden.
        if (source is Visual fromPopup
            && PresentationSource.FromVisual(fromPopup) is { } popupWindow
            && !ReferenceEquals(popupWindow, PresentationSource.FromVisual(stopAt)))
        {
            return true;
        }

        for (var node = source; node is not null && !ReferenceEquals(node, stopAt); node = Parent(node))
        {
            if (node is TextBoxBase or PasswordBox or ButtonBase or ComboBox or Selector or ScrollBar or Slider or Thumb)
            {
                return true;
            }
        }

        return false;
    }

    private static DependencyObject? Parent(DependencyObject node) =>
        node is Visual or Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);

    private sealed class PanState
    {
        public bool IsPanning;
        public Point Start;
        public double StartHorizontalOffset;
        public double StartVerticalOffset;
        public Cursor? PreviousCursor;
    }
}
