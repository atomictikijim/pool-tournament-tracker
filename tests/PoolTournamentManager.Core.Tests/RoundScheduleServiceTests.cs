using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using Xunit;

namespace PoolTournamentManager.Core.Tests;

public class RoundScheduleServiceTests
{
    [Theory]
    [InlineData(GameType.EightBall, 225)]
    [InlineData(GameType.NineBall, 180)]
    public void ApaDefaultSuddenDeathMinutes_MatchesThePublishedTeamLimits(GameType gameType, int expected)
    {
        Assert.Equal(expected, RoundScheduleService.ApaDefaultSuddenDeathMinutes(gameType));
    }

    [Fact]
    public void ApaDefaultSuddenDeathMinutes_LeavesOtherGamesOff()
    {
        Assert.Null(RoundScheduleService.ApaDefaultSuddenDeathMinutes(GameType.TenBall));
    }

    [Fact]
    public void SuddenDeathAt_IsTheOfficialStartPlusTheNormalTimeLimit()
    {
        var start = new DateTime(2026, 3, 14, 9, 0, 0);

        var suddenDeath = RoundScheduleService.SuddenDeathAt(start, 225);

        Assert.Equal(start.AddMinutes(225), suddenDeath);
    }

    [Fact]
    public void SuddenDeathAt_IsOffWithoutAStartOrATimeLimit()
    {
        Assert.Null(RoundScheduleService.SuddenDeathAt(null, 225));
        Assert.Null(RoundScheduleService.SuddenDeathAt(new DateTime(2026, 3, 14, 9, 0, 0), null));
        Assert.Null(RoundScheduleService.SuddenDeathAt(new DateTime(2026, 3, 14, 9, 0, 0), 0));
    }

    [Fact]
    public void StatusAt_IsNotScheduledUntilTheRoundHasAnOfficialStart()
    {
        Assert.Equal(
            RoundTimeStatus.NotScheduled,
            RoundScheduleService.StatusAt(null, 225, new DateTime(2026, 3, 14, 12, 0, 0)));
    }

    [Fact]
    public void StatusAt_StaysInsideTheTimeLimitUntilTheMarkAndSwitchesAtIt()
    {
        var start = new DateTime(2026, 3, 14, 9, 0, 0);

        Assert.Equal(
            RoundTimeStatus.WithinTimeLimit,
            RoundScheduleService.StatusAt(start, 225, start.AddMinutes(224)));
        // The APA mark itself is the deadline: at exactly 3 h 45 m the round is in sudden death.
        Assert.Equal(
            RoundTimeStatus.SuddenDeath,
            RoundScheduleService.StatusAt(start, 225, start.AddMinutes(225)));
    }

    [Fact]
    public void StatusAt_NeverGoesToSuddenDeathWithoutATimeLimit()
    {
        var start = new DateTime(2026, 3, 14, 9, 0, 0);

        Assert.Equal(
            RoundTimeStatus.WithinTimeLimit,
            RoundScheduleService.StatusAt(start, null, start.AddDays(2)));
    }

    [Fact]
    public void ModifiedSingleEliminationStages_AreTheSixPrintedRoundsInSheetOrder()
    {
        var stages = RoundScheduleService.ModifiedSingleEliminationStages;

        Assert.Equal(
            new[]
            {
                (BracketSide.Winners, 1, "Tournament Start"),
                (BracketSide.Losers, 1, "Losers Round 1"),
                (BracketSide.Winners, 2, "Winners Round 2"),
                (BracketSide.Losers, 2, "Losers Round 2"),
                (BracketSide.Final, 1, "Final Four"),
                (BracketSide.Final, 2, "Bracket Final")
            },
            stages.Select(s => (s.Side, s.RoundNumber, s.Title)));
    }

    [Fact]
    public void StagesFor_IsOnlyTheApaTeamFormat()
    {
        Assert.Equal(6, RoundScheduleService.StagesFor(TournamentFormat.ModifiedSingleElimination).Count);
        Assert.Empty(RoundScheduleService.StagesFor(TournamentFormat.SingleElimination));
        Assert.Empty(RoundScheduleService.StagesFor(TournamentFormat.DoubleElimination));
        Assert.Empty(RoundScheduleService.StagesFor(TournamentFormat.RoundRobin));
    }
}
