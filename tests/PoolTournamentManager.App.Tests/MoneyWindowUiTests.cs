using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// Opens the real money window and works it the way an operator does: a key reaches each box, a
/// screen reader gets a name for each box and each Paid tick, typing a fee reaches the row, and a
/// tick made in the window stays ticked. The last one is the trap this test exists for - v0.66's
/// picker showed that a binding can undo a tick, and only the running window can prove it does not.
/// </summary>
[Collection(WpfCollection.Name)]
public class MoneyWindowUiTests
{
    private readonly WpfTestHost _host;

    public MoneyWindowUiTests(WpfTestHost host) => _host = host;

    [Fact]
    public void EveryBox_GetsItsKeyAndItsName_InTheOpenWindow()
    {
        _host.Run(() =>
        {
            var (window, viewModel) = Open();
            try
            {
                // Alt+E, Alt+O and Alt+P reach the fee boxes, Alt+S saves: the keys are rendered as
                // AccessText, which is what the window's input manager reads. Alt ignores case, and a
                // key letter is kept as typed - "T_ournament" gives 'o'.
                var keys = Descendants(window).OfType<AccessText>()
                    .Select(text => char.ToUpperInvariant(text.AccessKey))
                    .ToList();
                Assert.Contains('E', keys);
                Assert.Contains('O', keys);
                Assert.Contains('P', keys);
                Assert.Contains('S', keys);

                var labels = Descendants(window).OfType<Label>().ToList();
                var boxes = Descendants(window).OfType<TextBox>().ToList();
                var feeBox = boxes.Single(box => box.Name == "EntryFeeBox");
                var hostFeeBox = boxes.Single(box => box.Name == "HostFeeBox");
                var placesBox = boxes.Single(box => box.Name == "PayoutPlacesBox");

                // Each caption aims at its box, so its key jumps somewhere.
                Assert.Same(feeBox, labels.Single(label => (string)label.Content == "_Entry fee per entrant").Target);
                Assert.Same(hostFeeBox, labels.Single(label => (string)label.Content == "T_ournament host fee (%)").Target);
                Assert.Same(placesBox, labels.Single(label => (string)label.Content == "Number of payout _places").Target);

                // And each box says its own name in words, because a Label's Target does not name it.
                Assert.Equal("Entry fee per entrant", AutomationProperties.GetName(feeBox));
                Assert.Equal("Tournament host fee (%)", AutomationProperties.GetName(hostFeeBox));
                Assert.Equal("Number of payout places", AutomationProperties.GetName(placesBox));

                var percentNames = boxes
                    .Where(box => box.Name.Length == 0)
                    .Select(AutomationProperties.GetName)
                    .ToList();
                Assert.Equal(
                    viewModel.Places.Select(place => $"{place.PlaceLabel} percent of the prize pool"),
                    percentNames);

                // The Paid tick names the place, the person and the amount, read from the row.
                var tick = Ticks(window)[0];
                Assert.Equal(viewModel.Payments[0].PaidTickName, AutomationProperties.GetName(tick));
                Assert.Contains(viewModel.Payments[0].EntrantName, AutomationProperties.GetName(tick));

                var saveButton = Descendants(window).OfType<Button>().Single(button => button.IsDefault);
                Assert.Equal("Alt+S", AutomationProperties.GetAccessKey(saveButton));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ATickMadeInTheWindow_StaysTicked_AndWritesThePayment()
    {
        _host.Run(() =>
        {
            var saves = 0;
            var (window, viewModel) = Open(savePayment: () =>
            {
                saves++;
                return Task.CompletedTask;
            });
            try
            {
                var closeButton = Descendants(window).OfType<Button>().Single(button => button.IsCancel);
                Assert.Equal("Cancel", closeButton.Content);

                var tick = Ticks(window)[0];
                Assert.False(tick.IsChecked);

                Toggle(tick);
                WpfTestHost.Pump();

                // The click reached the row: the record is on the entrant and the save was asked for.
                var row = viewModel.Payments[0];
                Assert.True(tick.IsChecked);
                Assert.True(row.IsPaid);
                Assert.Equal(row.Amount, row.Entrant.PrizePaid);
                Assert.Equal(1, saves);

                // The window re-reads after a tick; the box must not be pushed back off by a binding.
                WpfTestHost.Pump();
                window.UpdateLayout();
                Assert.True(tick.IsChecked);

                // The line under the list and the second button followed the tick on screen.
                Assert.Equal("Close", closeButton.Content);
                Assert.Contains(
                    Descendants(window).OfType<TextBlock>(),
                    text => text.Text.Contains("recorded as paid"));

                // A tick taken back here keeps the record, as the row promises.
                Toggle(tick);
                WpfTestHost.Pump();
                Assert.False(tick.IsChecked);
                Assert.False(row.IsPaid);
                Assert.Equal(row.Amount, row.Entrant.PrizePaid);
                Assert.NotNull(row.Entrant.PrizePaidClearedAtUtc);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ATickMadeOnTheRow_ShowsInTheWindow()
    {
        _host.Run(() =>
        {
            var (window, viewModel) = Open();
            try
            {
                var ticks = Ticks(window);
                Assert.False(ticks[1].IsChecked);

                // A tick saved elsewhere (a refresh, or the roster) must show here as ticked too.
                viewModel.Payments[1].IsPaid = true;
                WpfTestHost.Pump();

                Assert.True(ticks[1].IsChecked);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void ATypedFee_ReachesTheRow_AndTheSummaryOnScreen()
    {
        _host.Run(() =>
        {
            var (window, viewModel) = Open();
            try
            {
                var feeBox = Descendants(window).OfType<TextBox>().Single(box => box.Name == "EntryFeeBox");
                feeBox.Text = "25";
                WpfTestHost.Pump();

                Assert.Equal(25m, viewModel.EntryFee);
                Assert.Equal(100m, viewModel.TotalEntryFees);

                var summary = Descendants(window).OfType<TextBlock>().Single(text => text.Text.StartsWith("Entry fees "));
                Assert.Equal(viewModel.Summary, summary.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    /// <summary>Opens the window off-screen, at its real size, and lets it settle first.</summary>
    private static (TournamentMoneyWindow Window, TournamentMoneyViewModel ViewModel) Open(
        Func<Task>? savePayment = null)
    {
        var tournament = BuildFinishedTournament();
        var viewModel = new TournamentMoneyViewModel(tournament, savePayment);
        var window = new TournamentMoneyWindow(viewModel, new ThemeService())
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20000,
            Top = 0,
            ShowActivated = false
        };

        window.Show();
        WpfTestHost.Pump();
        WpfTestHost.Pump();
        return (window, viewModel);
    }

    private static List<CheckBox> Ticks(DependencyObject root) =>
        Descendants(root).OfType<CheckBox>().ToList();

    /// <summary>Clicks the tick through its automation peer, the same path a keyboard or a screen
    /// reader takes - not a write to IsChecked, which would skip the binding.</summary>
    private static void Toggle(CheckBox tick)
    {
        var peer = new CheckBoxAutomationPeer(tick);
        var provider = (IToggleProvider)peer.GetPattern(PatternInterface.Toggle);
        provider.Toggle();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>
    /// A finished four-player round robin with three paid places on a $40 pool - 1st $24, 2nd $12,
    /// 3rd $4 - so the paid list has real rows to tick.
    /// </summary>
    private static Tournament BuildFinishedTournament()
    {
        var tournament = new Tournament
        {
            Name = "Thursday Night 8-Ball",
            Format = TournamentFormat.RoundRobin,
            Status = TournamentStatus.Completed,
            EventDate = new DateOnly(2026, 12, 9),
            EntryFee = 10m,
            HostFeePercentage = 0m
        };

        var names = new[] { ("Ann", "Lee"), ("Ben", "Ortiz"), ("Cara", "Diaz"), ("Dan", "Wu") };
        for (var i = 0; i < names.Length; i++)
        {
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                SeedNumber = i + 1,
                Player = new Player { FirstName = names[i].Item1, LastName = names[i].Item2 }
            });
        }

        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 1, Percentage = 60m });
        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 2, Percentage = 30m });
        tournament.PrizePlaces.Add(new TournamentPrizePlace { TournamentId = tournament.Id, Place = 3, Percentage = 10m });

        new RoundRobinSchedulingService().GenerateSchedule(tournament);

        // Every match played, the lower seed winning, so the finishing order is known.
        var bySeed = tournament.Entrants.OrderBy(entrant => entrant.SeedNumber).ToList();
        foreach (var match in tournament.Matches)
        {
            var first = bySeed.Single(entrant => entrant.Id == match.Player1EntrantId);
            var second = bySeed.Single(entrant => entrant.Id == match.Player2EntrantId);
            var winner = first.SeedNumber < second.SeedNumber ? first : second;
            match.Player1Score = ReferenceEquals(winner, first) ? 5 : 2;
            match.Player2Score = ReferenceEquals(winner, first) ? 2 : 5;
            match.WinnerEntrantId = winner.Id;
            match.Status = MatchStatus.Completed;
            match.StartedAtUtc = new DateTime(2026, 12, 9, 19, 30, 0, DateTimeKind.Utc);
            match.FinishedAtUtc = new DateTime(2026, 12, 9, 20, 5, 0, DateTimeKind.Utc);
        }

        // GenerateSchedule resets the status to NotStarted, so the finished state is set last.
        tournament.Status = TournamentStatus.Completed;
        return tournament;
    }
}
