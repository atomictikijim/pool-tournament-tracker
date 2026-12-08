using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// Assigning a whole round's tables in one action: the picker's one rule, applied in bulk. Each
/// match still to start takes the next free table in match order, a pick the director already made is
/// never shuffled, and a match left over when the tables run out waits rather than sharing one that
/// is in play or already picked.
/// </summary>
public class TableAssignmentPlanningTests
{
    private static Tournament NewTournament(int tableCount)
    {
        var tournament = new Tournament { Name = "Round plan", Format = TournamentFormat.SingleElimination };
        for (var i = 1; i <= tableCount; i++)
        {
            tournament.Tables.Add(new Table { TournamentId = tournament.Id, Label = $"Table {i}" });
        }

        return tournament;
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
    public void EveryMatchStillToStart_TakesTheFreeTables_InMatchOrder()
    {
        var tournament = NewTournament(4);
        var first = NewMatch(tournament);
        var second = NewMatch(tournament);

        var plan = TableAssignmentService.PlanAssignments(
            tournament, new[] { first, second }, tournament.Tables.ToList());

        Assert.Equal(2, plan.Count);
        Assert.Same(first, plan[0].Match);
        Assert.Equal("Table 1", plan[0].Table.Label);
        Assert.Same(second, plan[1].Match);
        Assert.Equal("Table 2", plan[1].Table.Label);

        // Planning alone changes nothing - the caller applies each pair.
        Assert.Null(first.TableId);
        Assert.Null(second.TableId);
    }

    [Fact]
    public void ATableAnUnfinishedMatchHolds_IsNeverHandedOut()
    {
        var tournament = NewTournament(3);
        var playing = NewMatch(tournament, MatchStatus.InProgress);
        playing.TableId = tournament.Tables[0].Id; // Table 1 is in play
        var waiting = NewMatch(tournament);

        var plan = TableAssignmentService.PlanAssignments(
            tournament, new[] { waiting }, tournament.Tables.ToList());

        var only = Assert.Single(plan);
        Assert.Same(waiting, only.Match);
        Assert.Equal("Table 2", only.Table.Label);
    }

    [Fact]
    public void APickAlreadyMade_IsKept_AndTheRestFillTheTablesLeft()
    {
        var tournament = NewTournament(3);
        var picked = NewMatch(tournament);
        picked.TableId = tournament.Tables[2].Id; // Table 3, picked before the round started
        var waiting = NewMatch(tournament);

        var plan = TableAssignmentService.PlanAssignments(
            tournament, new[] { picked, waiting }, tournament.Tables.ToList());

        var only = Assert.Single(plan);
        Assert.Same(waiting, only.Match);
        Assert.Equal("Table 1", only.Table.Label);
        Assert.Equal(tournament.Tables[2].Id, picked.TableId);
    }

    [Fact]
    public void MatchesLeftOver_WhenTheTablesRunOut_StayUnassigned()
    {
        var tournament = NewTournament(2);
        var matches = new[] { NewMatch(tournament), NewMatch(tournament), NewMatch(tournament) };

        var plan = TableAssignmentService.PlanAssignments(
            tournament, matches, tournament.Tables.ToList());

        Assert.Equal(2, plan.Count);
        Assert.DoesNotContain(plan, p => ReferenceEquals(p.Match, matches[2]));
    }

    [Fact]
    public void MatchesThatCannotPlayYet_AreLeftOut()
    {
        var tournament = NewTournament(2);
        var inPlay = NewMatch(tournament, MatchStatus.InProgress);
        // A later-round box whose opponent hasn't arrived: IsBye by definition, so no table is
        // burned on a match nobody can start.
        var noOpponentYet = new Match { TournamentId = tournament.Id, Player1EntrantId = Guid.NewGuid() };
        tournament.Matches.Add(noOpponentYet);
        var ready = NewMatch(tournament);

        var plan = TableAssignmentService.PlanAssignments(
            tournament, new[] { inPlay, noOpponentYet, ready }, tournament.Tables.ToList());

        var only = Assert.Single(plan);
        Assert.Same(ready, only.Match);
        Assert.Equal("Table 1", only.Table.Label);
    }
}
