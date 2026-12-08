using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The "running late" projection: the average comes from this event's own played matches (not a
/// generic time limit), the finish divides what is left across the tables, and the late figure is the
/// round under way projected against its own sudden-death time. A projection with no measured match
/// is no projection at all - a blank line beats an invented average.
/// </summary>
public class TournamentPaceServiceTests
{
    private static readonly DateTime Now = new(2026, 3, 14, 11, 10, 0);

    private static Match Played(DateTime startedAt, int minutes) => new()
    {
        Status = MatchStatus.Completed,
        StartedAtUtc = startedAt,
        FinishedAtUtc = startedAt.AddMinutes(minutes),
        Player1EntrantId = Guid.NewGuid(),
        Player2EntrantId = Guid.NewGuid()
    };

    private static Match Waiting() => new()
    {
        Status = MatchStatus.Scheduled,
        Player1EntrantId = Guid.NewGuid(),
        Player2EntrantId = Guid.NewGuid()
    };

    private static Tournament WithMatches(params Match[] matches) => new()
    {
        Name = "Pace",
        Format = TournamentFormat.SingleElimination,
        Status = TournamentStatus.InProgress,
        Tables = { new Table { Label = "Table 1" }, new Table { Label = "Table 2" } },
        Matches = matches.ToList()
    };

    [Fact]
    public void NothingPlayedOrNothingLeft_MeansNoProjection()
    {
        Assert.Null(TournamentPaceService.Project(null, Now));
        Assert.Null(TournamentPaceService.Project(WithMatches(Waiting()), Now));

        // Everything is played: there is no finish left to estimate.
        Assert.Null(TournamentPaceService.Project(WithMatches(Played(Now.AddHours(-1), 25)), Now));
    }

    [Fact]
    public void TheAverageComesFromPlayedMatches_AndIgnoresForfeitsAndStoppedClocks()
    {
        var forfeit = new Match
        {
            Status = MatchStatus.Completed,
            IsForfeit = true,
            StartedAtUtc = Now.AddHours(-6),
            FinishedAtUtc = Now.AddHours(-1),
            Player1EntrantId = Guid.NewGuid(),
            Player2EntrantId = Guid.NewGuid()
        };
        var stoppedStraightAway = Played(Now.AddHours(-2), 0);

        var pace = TournamentPaceService.Project(
            WithMatches(Played(Now.AddHours(-4), 20), Played(Now.AddHours(-3), 40), forfeit, stoppedStraightAway, Waiting()),
            Now);

        Assert.NotNull(pace);
        Assert.Equal(TimeSpan.FromMinutes(30), pace!.AverageMatchDuration);
        Assert.Equal(2, pace.MeasuredMatchCount);
    }

    [Fact]
    public void TheFinishDividesWhatIsLeftAcrossTheTables()
    {
        // One 30-minute match played, four left over two tables: two waves, so half an hour each.
        var tournament = WithMatches(
            Played(Now.AddHours(-1), 30), Waiting(), Waiting(), Waiting(), Waiting());

        var pace = TournamentPaceService.Project(tournament, Now);

        Assert.NotNull(pace);
        Assert.Equal(4, pace!.RemainingMatchCount);
        Assert.Equal(2, pace.TableCount);
        Assert.Equal(2, pace.WavesRemaining);
        Assert.Equal(Now.AddMinutes(60), pace.EstimatedFinish);
        // No published round schedule on a plain Single Elimination, so there is nothing to be late for.
        Assert.Null(pace.BehindSchedule);
        Assert.Null(pace.LiveRoundScheduledFinish);
    }

    [Fact]
    public void TheLateFigure_ProjectsTheRoundUnderWayAgainstItsSuddenDeathTime()
    {
        var startsAt = new DateTime(2026, 3, 14, 9, 0, 0);
        var tournament = new Tournament
        {
            Name = "APA night",
            Format = TournamentFormat.ModifiedSingleElimination,
            Status = TournamentStatus.InProgress,
            SuddenDeathMinutes = 120,
            Tables = { new Table { Label = "Table 1" } }
        };

        var inProgress = new Match
        {
            Status = MatchStatus.InProgress,
            StartedAtUtc = startsAt.AddMinutes(20),
            Player1EntrantId = Guid.NewGuid(),
            Player2EntrantId = Guid.NewGuid()
        };
        var waiting = Waiting();
        var node1 = new BracketNode { Side = BracketSide.Winners, RoundNumber = 1, Match = inProgress, MatchId = inProgress.Id };
        var node2 = new BracketNode { Side = BracketSide.Winners, RoundNumber = 1, Match = waiting, MatchId = waiting.Id };
        tournament.Bracket = new BracketDetail { Nodes = { node1, node2 } };
        tournament.Matches = new List<Match> { Played(startsAt, 30), inProgress, waiting };
        tournament.RoundSchedule.Add(new RoundScheduleEntry
        {
            TournamentId = tournament.Id,
            Side = BracketSide.Winners,
            RoundNumber = 1,
            StartsAtLocal = startsAt
        });

        // 11:10: the round's two matches, one table, 30-minute average -> 12:10 projected. Its sudden
        // death is 11:00 (start + 120), so the round is projecting 70 minutes past its limit.
        var pace = TournamentPaceService.Project(tournament, Now);

        Assert.NotNull(pace);
        Assert.Equal(startsAt.AddMinutes(120), pace!.LiveRoundScheduledFinish);
        Assert.Equal(TimeSpan.FromMinutes(70), pace.BehindSchedule!.Value);

        // Before the official start nothing has slipped yet: there is no late figure to give.
        var beforeStart = TournamentPaceService.Project(tournament, startsAt.AddMinutes(-10));
        Assert.NotNull(beforeStart);
        Assert.Null(beforeStart!.BehindSchedule);
    }

    [Fact]
    public void AFormatWithNoPublishedRounds_NeverReportsBeingLate()
    {
        var tournament = WithMatches(Played(Now.AddHours(-1), 30), Waiting(), Waiting());
        tournament.Format = TournamentFormat.RoundRobin;
        tournament.SuddenDeathMinutes = 120;
        tournament.RoundSchedule.Add(new RoundScheduleEntry
        {
            TournamentId = tournament.Id,
            Side = BracketSide.Winners,
            RoundNumber = 1,
            StartsAtLocal = Now.AddHours(-2)
        });

        var pace = TournamentPaceService.Project(tournament, Now);

        Assert.NotNull(pace);
        Assert.Null(pace!.BehindSchedule);
    }
}
