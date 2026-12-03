using System.Globalization;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using Xunit;

namespace PoolTournamentManager.App.Tests;

public class RoundScheduleRowViewModelTests
{
    private static readonly RoundStage Stage = new(BracketSide.Winners, 1, "Tournament Start");

    [Fact]
    public void StartText_IsParsedIntoTheRowsOfficialStart()
    {
        var row = new RoundScheduleRowViewModel(Stage) { StartText = "3/14/2026 9:00 AM" };

        Assert.True(row.TryGetStartsAt(out var startsAt));
        Assert.Equal(new DateTime(2026, 3, 14, 9, 0, 0), startsAt);
        Assert.True(row.HasStartText);
    }

    [Fact]
    public void EmptyOrUnparsableStartText_IsNotAnOfficialStart()
    {
        var row = new RoundScheduleRowViewModel(Stage);

        Assert.False(row.TryGetStartsAt(out _));
        Assert.False(row.HasStartText);

        row.StartText = "not a time";
        Assert.False(row.TryGetStartsAt(out _));
        Assert.True(row.HasStartText);
    }

    [Fact]
    public void SuddenDeathDisplay_IsTheStartPlusTheNormalTimeLimit()
    {
        var row = new RoundScheduleRowViewModel(Stage)
        {
            StartText = new DateTime(2026, 3, 14, 9, 0, 0).ToString("M/d h:mm tt", CultureInfo.CurrentCulture)
        };

        Assert.Equal("—", row.SuddenDeathDisplay);

        row.SuddenDeathMinutes = RoundScheduleService.EightBallSuddenDeathMinutes;
        Assert.Contains("12:45", row.SuddenDeathDisplay);
    }

    [Fact]
    public void DisplaySummary_UsesTheSameSuddenDeathComputation()
    {
        var start = new DateTime(2026, 3, 14, 9, 0, 0);
        var summary = new RoundScheduleSummary("Tournament Start", start, RoundScheduleService.NineBallSuddenDeathMinutes);

        Assert.Equal("3/14 9:00 AM", summary.StartDisplay);
        Assert.Equal("3/14 12:00 PM", summary.SuddenDeathDisplay);
        Assert.Equal("Not scheduled", new RoundScheduleSummary("Bracket Final", null, 180).StartDisplay);
        Assert.Equal("—", new RoundScheduleSummary("Bracket Final", null, 180).SuddenDeathDisplay);
    }
}
