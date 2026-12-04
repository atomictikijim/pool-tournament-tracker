using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The click gesture behind click-to-trace, checked without showing a window: a press and release on
/// a match box selects that match, unless the pointer dragged (that was a pan) or the press landed in
/// a control that owns its own clicks - a score box on the operator's card.
/// </summary>
public class BracketTraceClickTests
{
    private static PositionedMatchViewModel Box()
    {
        var row = new MatchRowViewModel(new Match
        {
            Player1EntrantId = Guid.NewGuid(),
            Player2EntrantId = Guid.NewGuid(),
        })
        {
            NodeId = Guid.NewGuid(),
        };
        return new PositionedMatchViewModel(row, 10, 10, 232, 64);
    }

    [Fact]
    public void AClickOnABox_SelectsThatMatch()
    {
        var box = Box();
        Guid? selected = null;

        RunSta(() =>
        {
            var presenter = new ContentPresenter { DataContext = box };
            var viewer = new ScrollViewer();
            var click = new BracketTraceClick();

            click.Press(presenter, new Point(20, 20), viewer);
            click.Release(new Point(21, 21), node => selected = node);
        });

        Assert.Equal(box.Match.NodeId, selected);
    }

    [Fact]
    public void AClickOnEmptyCanvas_ClearsTheTrace()
    {
        Guid? selected = Guid.NewGuid();
        var called = false;

        RunSta(() =>
        {
            var canvas = new Canvas();
            var viewer = new ScrollViewer();
            var click = new BracketTraceClick();

            click.Press(canvas, new Point(20, 20), viewer);
            click.Release(new Point(20, 20), node =>
            {
                called = true;
                selected = node;
            });
        });

        Assert.True(called, "A click on nothing should report it, so the trace clears.");
        Assert.Null(selected);
    }

    [Fact]
    public void ADragThatEndsOnABox_IsAPanAndLeavesTheTraceAlone()
    {
        var box = Box();
        var called = false;

        RunSta(() =>
        {
            var presenter = new ContentPresenter { DataContext = box };
            var viewer = new ScrollViewer();
            var click = new BracketTraceClick();

            click.Press(presenter, new Point(20, 20), viewer);
            click.Release(new Point(90, 60), _ => called = true);
        });

        Assert.False(called, "A drag is the pan gesture - it must not re-trace the board.");
    }

    [Fact]
    public void APressInsideAScoreBox_BelongsToThatControl()
    {
        var called = false;

        RunSta(() =>
        {
            var scoreBox = new TextBox();
            var viewer = new ScrollViewer();
            var click = new BracketTraceClick();

            click.Press(scoreBox, new Point(20, 20), viewer);
            click.Release(new Point(20, 20), _ => called = true);
        });

        Assert.False(called, "Typing a score must not change what the board is tracing.");
    }

    [Fact]
    public void APressOnAnOpenDropDownItem_BelongsToThatControl()
    {
        var called = false;

        RunSta(() =>
        {
            var picker = new ComboBox { ItemsSource = new[] { "Table 1", "Table 2", "Table 3" } };
            var viewer = new ScrollViewer { Height = 120, Content = picker };
            var window = new Window
            {
                Width = 320,
                Height = 240,
                Left = -4000,
                Top = -4000,
                ShowInTaskbar = false,
                Content = viewer,
            };

            try
            {
                // A real drop-down: its items are hosted in the ComboBox's own popup window, which
                // is why they are not visual descendants of the bracket's ScrollViewer. This needs
                // a real window to open at all, unlike the other cases here.
                window.Show();
                picker.IsDropDownOpen = true;
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.Background);

                var item = picker.ItemContainerGenerator.ContainerFromIndex(0) as ComboBoxItem;
                Assert.NotNull(item);

                var click = new BracketTraceClick();
                click.Press(item, new Point(5, 5), viewer);
                click.Release(new Point(5, 5), _ => called = true);
            }
            finally
            {
                window.Close();
            }
        });

        Assert.False(called, "Picking a table in the drop-down must not count as a click on the board.");
    }

    /// <summary>WPF elements want an STA thread; the test body runs on one and its failure is
    /// re-thrown on the test thread so xUnit still reports it.</summary>
    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
