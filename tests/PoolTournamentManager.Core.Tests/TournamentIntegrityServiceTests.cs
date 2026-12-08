using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The data check's three rules and their repairs: a table held by two unfinished matches (the one in
/// progress keeps it), a completed match whose feeder never finished (it is reopened), and a status
/// that disagrees with the matches (it is set from them). A locked tournament is left alone, because a
/// repair is an edit and the record is final.
/// </summary>
public class TournamentIntegrityServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 8, 18, 0, 0, DateTimeKind.Utc);

    private static Tournament NewTournament(
        string name = "League",
        TournamentFormat format = TournamentFormat.RoundRobin,
        TournamentStatus status = TournamentStatus.InProgress)
        => new() { Name = name, Format = format, Status = status };

    private static Table NewTable(Tournament tournament, string label)
    {
        var table = new Table { TournamentId = tournament.Id, Label = label };
        tournament.Tables.Add(table);
        return table;
    }

    private static Match NewMatch(Tournament tournament, MatchStatus status = MatchStatus.Scheduled)
    {
        var match = new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = Guid.NewGuid(),
            Player2EntrantId = Guid.NewGuid(),
            Status = status,
        };
        tournament.Matches.Add(match);
        return match;
    }

    [Fact]
    public void TwoUnfinishedMatchesOnOneTable_KeepTheOneInProgress_AndReleaseTheOther()
    {
        var tournament = NewTournament();
        var table = NewTable(tournament, "Table 1");

        var picked = NewMatch(tournament);
        picked.TableId = table.Id;

        var playing = NewMatch(tournament, MatchStatus.InProgress);
        playing.TableId = table.Id;
        playing.StartedAtUtc = Start;

        var issue = Assert.Single(TournamentIntegrityService.Check(tournament));
        Assert.Equal(IntegrityIssueKind.TableDoubleBooked, issue.Kind);
        Assert.Equal(new[] { picked.Id }, issue.MatchIds);
        Assert.Contains("Table 1", issue.Description);

        Assert.True(TournamentIntegrityService.Repair(tournament, issue));

        Assert.Equal(table.Id, playing.TableId);
        Assert.Null(picked.TableId);
        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void AFinishedMatchDoesNotHoldItsTable()
    {
        var tournament = NewTournament();
        var table = NewTable(tournament, "Table 2");

        var finished = NewMatch(tournament, MatchStatus.Completed);
        finished.TableId = table.Id;
        finished.StartedAtUtc = Start;
        finished.FinishedAtUtc = Start.AddMinutes(10);

        var picked = NewMatch(tournament);
        picked.TableId = table.Id;

        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void AMatchFinishedBeforeItsFeeder_IsReopened()
    {
        var tournament = NewTournament(format: TournamentFormat.SingleElimination);
        var bracket = new BracketDetail { TournamentId = tournament.Id, Kind = BracketKind.SingleElimination };
        tournament.Bracket = bracket;

        var firstSemi = NewMatch(tournament);
        var secondSemi = NewMatch(tournament);
        var final = NewMatch(tournament);

        BracketNode Node(int round, int position, Match match) => new()
        {
            BracketDetailId = bracket.Id,
            Side = BracketSide.Winners,
            RoundNumber = round,
            PositionInRound = position,
            MatchId = match.Id,
            Match = match,
        };

        var first = Node(1, 0, firstSemi);
        var second = Node(1, 1, secondSemi);
        var deciding = Node(2, 0, final);
        bracket.Nodes.AddRange(new[] { first, second, deciding });
        first.FeedsIntoWinnerNodeId = deciding.Id;
        second.FeedsIntoWinnerNodeId = deciding.Id;

        // Leftover from an old bracket bug: the final is in although the second semi never finished.
        firstSemi.Status = MatchStatus.Completed;
        firstSemi.WinnerEntrantId = firstSemi.Player1EntrantId;
        firstSemi.StartedAtUtc = Start;
        firstSemi.FinishedAtUtc = Start.AddMinutes(10);
        secondSemi.Status = MatchStatus.InProgress;
        secondSemi.StartedAtUtc = Start.AddMinutes(10);
        final.Status = MatchStatus.Completed;
        final.WinnerEntrantId = final.Player1EntrantId;

        var issue = Assert.Single(TournamentIntegrityService.Check(tournament));
        Assert.Equal(IntegrityIssueKind.FeederUnfinished, issue.Kind);
        Assert.Equal(new[] { final.Id }, issue.MatchIds);

        Assert.True(TournamentIntegrityService.Repair(tournament, issue));

        Assert.Equal(MatchStatus.InProgress, final.Status);
        Assert.Null(final.WinnerEntrantId);
        Assert.Equal(1, final.ReopenCount);
        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void AStatusThatDisagreesWithTheMatches_IsSetFromThem()
    {
        var tournament = NewTournament(status: TournamentStatus.NotStarted);
        var played = NewMatch(tournament, MatchStatus.Completed);
        played.StartedAtUtc = Start;
        played.FinishedAtUtc = Start.AddMinutes(5);

        var issue = Assert.Single(TournamentIntegrityService.Check(tournament));
        Assert.Equal(IntegrityIssueKind.StatusMismatch, issue.Kind);
        Assert.Empty(issue.MatchIds);

        Assert.True(TournamentIntegrityService.Repair(tournament, issue));
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void AStatusAheadOfTheMatches_IsNeverMovedBack()
    {
        // A director's Completed (or In Progress) must never be undone by Repair all, even when a
        // match is still open: only a status that fell behind its matches is corrected.
        var completed = NewTournament(status: TournamentStatus.Completed);
        var played = NewMatch(completed, MatchStatus.Completed);
        played.StartedAtUtc = Start;
        played.FinishedAtUtc = Start.AddMinutes(5);
        NewMatch(completed, MatchStatus.Scheduled);
        Assert.Empty(TournamentIntegrityService.Check(completed));

        var inProgress = NewTournament();
        NewMatch(inProgress, MatchStatus.Scheduled);
        Assert.Empty(TournamentIntegrityService.Check(inProgress));
    }

    [Fact]
    public void AFinishedMatchWithoutTimestamps_StillCountsAsPlayed()
    {
        // Old rows saved Completed matches with no times at all; In Progress is right for them.
        var tournament = NewTournament();
        var finished = NewMatch(tournament, MatchStatus.Completed);
        finished.WinnerEntrantId = finished.Player1EntrantId;
        NewMatch(tournament, MatchStatus.Scheduled);

        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void AnInProgressTournamentWithEveryBracketMatchDone_IsRaisedToCompleted()
    {
        var tournament = NewTournament(format: TournamentFormat.SingleElimination);
        var bracket = new BracketDetail { TournamentId = tournament.Id, Kind = BracketKind.SingleElimination };
        tournament.Bracket = bracket;
        var final = NewMatch(tournament, MatchStatus.Completed);
        final.WinnerEntrantId = final.Player1EntrantId;
        bracket.Nodes.Add(new BracketNode
        {
            BracketDetailId = bracket.Id,
            Side = BracketSide.Winners,
            RoundNumber = 1,
            PositionInRound = 0,
            MatchId = final.Id,
            Match = final,
        });

        var issue = Assert.Single(TournamentIntegrityService.Check(tournament));
        Assert.Equal(IntegrityIssueKind.StatusMismatch, issue.Kind);

        Assert.True(TournamentIntegrityService.Repair(tournament, issue));
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
    }

    [Fact]
    public void AStrayMatchLeftOutOfTheBracket_DoesNotHoldTheStatusBack()
    {
        // A match from an earlier bracket is not part of this event any more.
        var tournament = NewTournament(format: TournamentFormat.SingleElimination, status: TournamentStatus.Completed);
        var bracket = new BracketDetail { TournamentId = tournament.Id, Kind = BracketKind.SingleElimination };
        tournament.Bracket = bracket;
        var final = NewMatch(tournament, MatchStatus.Completed);
        final.WinnerEntrantId = final.Player1EntrantId;
        NewMatch(tournament, MatchStatus.Scheduled); // not in any node
        bracket.Nodes.Add(new BracketNode
        {
            BracketDetailId = bracket.Id,
            Side = BracketSide.Winners,
            RoundNumber = 1,
            PositionInRound = 0,
            MatchId = final.Id,
            Match = final,
        });

        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void ALockedTournament_IsNotCheckedOrRepaired()
    {
        var tournament = NewTournament(status: TournamentStatus.Completed);
        tournament.IsLocked = true;
        tournament.LockedAtUtc = Start;
        var table = NewTable(tournament, "Table 1");
        var first = NewMatch(tournament, MatchStatus.Completed);
        first.TableId = table.Id;
        NewMatch(tournament).TableId = table.Id;

        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void CleanTournament_HasNoIssues()
    {
        var tournament = NewTournament();
        var table = NewTable(tournament, "Table 1");
        var finished = NewMatch(tournament, MatchStatus.Completed);
        finished.TableId = table.Id;
        finished.StartedAtUtc = Start;
        finished.FinishedAtUtc = Start.AddMinutes(10);
        NewMatch(tournament).TableId = table.Id;

        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }

    [Fact]
    public void RingGameStatus_IsLeftToItsOwnGameState()
    {
        var tournament = NewTournament(format: TournamentFormat.RingGame, status: TournamentStatus.NotStarted);
        NewMatch(tournament, MatchStatus.Completed);

        Assert.Empty(TournamentIntegrityService.Check(tournament));
    }
}
