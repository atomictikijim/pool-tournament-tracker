using System.IO;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The money window is a modal the mouse is not the only way into: every box needs a key that
/// reaches it, and the Paid tick needs a name a screen reader can read out. The app has no UI test
/// harness yet, so these checks read the window's markup, which is copied next to the tests - a
/// dropped access key or a lost name fails the build instead of reaching the release.
/// </summary>
public class MoneyWindowAccessibilityTests
{
    private static string Markup() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Windows", "TournamentMoneyWindow.xaml"));

    [Fact]
    public void EveryFeeBox_HasAnAccessKeyThatJumpsToIt()
    {
        var markup = Markup();

        // Alt+E, Alt+O and Alt+P, each aimed at its own box.
        Assert.Contains("Content=\"_Entry fee per entrant\"", markup);
        Assert.Contains("Target=\"{Binding ElementName=EntryFeeBox}\"", markup);
        Assert.Contains("x:Name=\"EntryFeeBox\"", markup);

        Assert.Contains("Content=\"T_ournament host fee (%)\"", markup);
        Assert.Contains("Target=\"{Binding ElementName=HostFeeBox}\"", markup);
        Assert.Contains("x:Name=\"HostFeeBox\"", markup);

        Assert.Contains("Content=\"Number of payout _places\"", markup);
        Assert.Contains("Target=\"{Binding ElementName=PayoutPlacesBox}\"", markup);
        Assert.Contains("x:Name=\"PayoutPlacesBox\"", markup);
    }

    [Fact]
    public void EveryFeeBox_HasAScreenReaderName_NotOnlyAKey()
    {
        var markup = Markup();

        // A Label's Target gives the key but no name, so each box names itself in words.
        Assert.Contains("AutomationProperties.Name=\"Entry fee per entrant\"", markup);
        Assert.Contains("AutomationProperties.Name=\"Tournament host fee (%)\"", markup);
        Assert.Contains("AutomationProperties.Name=\"Number of payout places\"", markup);
    }

    [Fact]
    public void SaveMoney_HasItsOwnAccessKey()
    {
        var markup = Markup();

        Assert.Contains("Content=\"_Save money\"", markup);
        Assert.Contains("AutomationProperties.AccessKey=\"Alt+S\"", markup);
        // The app's Button style would print the underscore, so this button draws its own AccessText.
        Assert.Contains("<AccessText Text=\"{Binding}\"", markup);
    }

    [Fact]
    public void ThePaidTick_AndEachPlaceBox_HaveAScreenReaderName()
    {
        var markup = Markup();

        // The Paid tick's name comes from the row, so it carries the place, the person and the amount.
        Assert.Contains("AutomationProperties.Name=\"{Binding PaidTickName}\"", markup);

        // A percent box is named by its own place caption, so six rows do not all read "edit".
        Assert.Contains(
            "AutomationProperties.Name=\"{Binding PlaceLabel, StringFormat='{}{0} percent of the prize pool'}\"",
            markup);
    }
}
