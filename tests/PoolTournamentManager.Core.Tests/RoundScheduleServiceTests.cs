using PoolTournamentManager.Core.Entities;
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

    [Theory]
    [InlineData(null, GameType.EightBall, "225")]
    [InlineData(null, GameType.NineBall, "180")]
    [InlineData("", GameType.EightBall, "225")]
    [InlineData("180", GameType.EightBall, "225")]
    [InlineData("225", GameType.NineBall, "180")]
    public void PrefillSuddenDeathText_StartsFromTheGamesPublishedLimit(string? current, GameType gameType, string expected)
    {
        Assert.Equal(expected, RoundScheduleService.PrefillSuddenDeathText(current, gameType));
    }

    [Theory]
    [InlineData("150", GameType.EightBall, "150")]
    [InlineData("240", GameType.NineBall, "240")]
    [InlineData("90", GameType.TenBall, "90")]
    [InlineData(null, GameType.TenBall, "")]
    public void PrefillSuddenDeathText_KeepsACustomLimitAndLeavesGamesWithoutADefaultAlone(
        string? current, GameType gameType, string expected)
    {
        Assert.Equal(expected, RoundScheduleService.PrefillSuddenDeathText(current, gameType));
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

    [Fact]
    public void FindLiveRound_IsTheFirstPrintedStageWithAMatchStillToPlay()
    {
        // Round 1 has played out, so the sheet's next stage - the round-1 losers' round - is the live
        // one, even though winners round 2 also has a match waiting.
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        var w1 = AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed);
        var l1 = AddNode(bracket, BracketSide.Losers, 1, MatchStatus.Scheduled);
        AddNode(bracket, BracketSide.Winners, 2, MatchStatus.Scheduled);

        var live = RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages);

        Assert.NotNull(live);
        Assert.Equal("Losers Round 1", live!.Stage.Title);
        Assert.Equal(new[] { l1.Id }, live.UnfinishedNodeIds);
        Assert.NotEqual(w1.Id, live.UnfinishedNodeIds.Single());
    }

    [Fact]
    public void FindLiveRound_MovesOnOnlyWhenTheRoundBeforeItHasFinished()
    {
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed);
        AddNode(bracket, BracketSide.Losers, 1, MatchStatus.Completed);
        AddNode(bracket, BracketSide.Winners, 2, MatchStatus.InProgress);

        var live = RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages);

        Assert.Equal("Winners Round 2", live!.Stage.Title);
    }

    [Fact]
    public void FindLiveRound_ReturnsOnlyTheMatchesStillOutstandingInThatRound()
    {
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed, position: 0);
        var running = AddNode(bracket, BracketSide.Winners, 1, MatchStatus.InProgress, position: 1);
        var waiting = AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Scheduled, position: 2);

        var live = RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages);

        Assert.Equal("Tournament Start", live!.Stage.Title);
        Assert.True(live.UnfinishedNodeIds.ToHashSet().SetEquals(new[] { running.Id, waiting.Id }));
    }

    [Fact]
    public void FindLiveRound_IsNullOnceEveryStageHasPlayedOut()
    {
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        foreach (var stage in RoundScheduleService.ModifiedSingleEliminationStages)
        {
            AddNode(bracket, stage.Side, stage.RoundNumber, MatchStatus.Completed);
        }

        Assert.Null(RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages));
    }

    [Fact]
    public void FindLiveRound_SkipsAStageTheBracketDoesNotHave()
    {
        // A pod with no losers round: the next stage that does exist is round 2, not a phantom live
        // round whose nodes were never generated.
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed);
        AddNode(bracket, BracketSide.Winners, 2, MatchStatus.Scheduled);

        var live = RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages);

        Assert.Equal("Winners Round 2", live!.Stage.Title);
    }

    [Fact]
    public void FindLiveRound_TreatsAnUnplayedByeAsDecided()
    {
        // A node whose two slots ended in a bye never gets a match; it must not hold its round open
        // as the live round forever.
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed);
        bracket.Nodes.Add(new BracketNode
        {
            Side = BracketSide.Winners,
            RoundNumber = 1,
            PositionInRound = 1,
            Slot1EntrantId = Guid.NewGuid(),
            Slot2IsBye = true
        });
        AddNode(bracket, BracketSide.Losers, 1, MatchStatus.Scheduled);

        var live = RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages);

        Assert.Equal("Losers Round 1", live!.Stage.Title);
    }

    [Fact]
    public void FindLiveRound_NeedsABracket()
    {
        Assert.Null(RoundScheduleService.FindLiveRound(
            null, RoundScheduleService.ModifiedSingleEliminationStages));
        Assert.Null(RoundScheduleService.FindLiveRound(
            new BracketDetail(), RoundScheduleService.ModifiedSingleEliminationStages));
        Assert.Null(RoundScheduleService.FindLiveRound(
            new BracketDetail(), RoundScheduleService.StagesFor(TournamentFormat.SingleElimination)));
    }

    [Fact]
    public void FindLiveRound_FollowsTheMatchOnATableOverAnEarlierStageStillWaiting()
    {
        // The round-1 losers have not begun, but a winners-round-2 match is already being played:
        // that is the round under way, whatever the sheet's order says.
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed);
        AddNode(bracket, BracketSide.Losers, 1, MatchStatus.Scheduled);
        var playing = AddNode(bracket, BracketSide.Winners, 2, MatchStatus.InProgress);

        var live = RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages);

        Assert.Equal("Winners Round 2", live!.Stage.Title);
        Assert.Equal(new[] { playing.Id }, live.UnfinishedNodeIds);
    }

    [Fact]
    public void FindLiveRound_StaysOnTheEarlierStageWhenBothAreUnderWay()
    {
        // Two rounds on tables at once: the earlier printed one is the round being played, so the
        // answer does not jump back and forth as matches are started.
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed);
        AddNode(bracket, BracketSide.Losers, 1, MatchStatus.InProgress);
        AddNode(bracket, BracketSide.Winners, 2, MatchStatus.InProgress);

        var live = RoundScheduleService.FindLiveRound(
            bracket, RoundScheduleService.ModifiedSingleEliminationStages);

        Assert.Equal("Losers Round 1", live!.Stage.Title);
    }

    [Fact]
    public void UpcomingStages_AreTheRoundsAfterTheLiveOneThatStillHaveWork()
    {
        var bracket = new BracketDetail { Kind = BracketKind.ModifiedSingleElimination };
        AddNode(bracket, BracketSide.Winners, 1, MatchStatus.Completed);
        AddNode(bracket, BracketSide.Losers, 1, MatchStatus.Scheduled);
        AddNode(bracket, BracketSide.Winners, 2, MatchStatus.Completed); // played early
        AddNode(bracket, BracketSide.Losers, 2, MatchStatus.Scheduled);
        AddNode(bracket, BracketSide.Final, 1, MatchStatus.Scheduled);
        AddNode(bracket, BracketSide.Final, 2, MatchStatus.Scheduled);
        var stages = RoundScheduleService.ModifiedSingleEliminationStages;

        var live = RoundScheduleService.FindLiveRound(bracket, stages)!;
        var upcoming = RoundScheduleService.UpcomingStages(bracket, stages, live.Stage);

        // The live round itself is not listed (it has its own box), and the round already played
        // out early is left out too - there is nothing left in it to schedule.
        Assert.Equal(
            new[] { "Losers Round 2", "Final Four", "Bracket Final" },
            upcoming.Select(s => s.Title));
    }

    [Fact]
    public void UpcomingStages_NeedALiveRound()
    {
        Assert.Empty(RoundScheduleService.UpcomingStages(
            new BracketDetail(), RoundScheduleService.ModifiedSingleEliminationStages, null));
        Assert.Empty(RoundScheduleService.UpcomingStages(
            null, RoundScheduleService.ModifiedSingleEliminationStages,
            RoundScheduleService.ModifiedSingleEliminationStages[0]));
    }

    [Fact]
    public void ShiftLaterStarts_MovesOnlyTheScheduledRoundsAfterTheOneThatMoved()
    {
        var stages = RoundScheduleService.ModifiedSingleEliminationStages;
        var schedule = new List<RoundScheduleEntry>
        {
            Entry(stages[0], new DateTime(2026, 3, 14, 9, 0, 0)),   // Tournament Start
            Entry(stages[2], new DateTime(2026, 3, 14, 15, 0, 0)),  // Winners Round 2, just moved to 3 PM
            Entry(stages[4], new DateTime(2026, 3, 14, 17, 0, 0)),  // Final Four
            Entry(stages[5], new DateTime(2026, 3, 14, 19, 0, 0))   // Bracket Final
        };

        var shifted = RoundScheduleService.ShiftLaterStarts(
            schedule, stages, stages[2], TimeSpan.FromHours(1));

        // The rounds after the one that moved follow it; an earlier round stays where it was.
        Assert.Equal(2, shifted.Count);
        Assert.Equal(new DateTime(2026, 3, 14, 9, 0, 0), schedule[0].StartsAtLocal);
        Assert.Equal(new DateTime(2026, 3, 14, 18, 0, 0), schedule[2].StartsAtLocal);
        Assert.Equal(new DateTime(2026, 3, 14, 20, 0, 0), schedule[3].StartsAtLocal);

        // A round with no published start stays unscheduled: moving a time does not invent one.
        Assert.Null(RoundScheduleService.FindFor(schedule, BracketSide.Losers, 1));
    }

    [Fact]
    public void ShiftLaterStarts_DoesNothingForAStageThatIsNotOnTheSheet()
    {
        var stages = RoundScheduleService.ModifiedSingleEliminationStages;
        var entry = Entry(stages[5], new DateTime(2026, 3, 14, 19, 0, 0));
        var schedule = new List<RoundScheduleEntry> { entry };

        Assert.Empty(RoundScheduleService.ShiftLaterStarts(
            schedule, stages, new RoundStage(BracketSide.Winners, 9, "Not a printed round"), TimeSpan.FromHours(1)));
        Assert.Equal(new DateTime(2026, 3, 14, 19, 0, 0), entry.StartsAtLocal);

        // No shift at all leaves everything exactly where it is.
        Assert.Empty(RoundScheduleService.ShiftLaterStarts(
            schedule, stages, stages[0], TimeSpan.Zero));
        Assert.Equal(new DateTime(2026, 3, 14, 19, 0, 0), entry.StartsAtLocal);
    }

    private static RoundScheduleEntry Entry(RoundStage stage, DateTime startsAt) => new()
    {
        Side = stage.Side,
        RoundNumber = stage.RoundNumber,
        StartsAtLocal = startsAt
    };

    private static BracketNode AddNode(
        BracketDetail bracket, BracketSide side, int roundNumber, MatchStatus status, int position = 0)
    {
        var match = new Match { Player1EntrantId = Guid.NewGuid(), Status = status };
        var node = new BracketNode
        {
            Side = side,
            RoundNumber = roundNumber,
            PositionInRound = position,
            Slot1EntrantId = Guid.NewGuid(),
            Slot2EntrantId = Guid.NewGuid(),
            MatchId = match.Id,
            Match = match
        };
        bracket.Nodes.Add(node);
        return node;
    }
}
