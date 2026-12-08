using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The cross-tournament record: wins and losses from completed two-sided matches, the season order
/// they produce, attendance (an entry is not a table), and head-to-head meetings grouped across
/// events. A bye, a running match and a waitlisted entrant are never results.
/// </summary>
public class PlayerHistoryServiceTests
{
    private static Player NewPlayer(string first, string last) =>
        new() { FirstName = first, LastName = last };

    private static Tournament NewTournament(string name, params Player[] players)
    {
        var tournament = new Tournament { Name = name, Status = TournamentStatus.Completed };
        foreach (var player in players)
        {
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                PlayerId = player.Id,
                Player = player
            });
        }

        return tournament;
    }

    private static TournamentEntrant Entrant(Tournament tournament, Player player) =>
        tournament.Entrants.Single(entrant => entrant.PlayerId == player.Id);

    private static Match Play(Tournament tournament, Player winner, Player loser)
    {
        var match = new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = Entrant(tournament, winner).Id,
            Player2EntrantId = Entrant(tournament, loser).Id,
            WinnerEntrantId = Entrant(tournament, winner).Id,
            Status = MatchStatus.Completed
        };
        tournament.Matches.Add(match);
        return match;
    }

    [Fact]
    public void StandingsCountEveryEvent_AndRankByWins()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");
        var carol = NewPlayer("Carol", "Clark");

        var monday = NewTournament("Monday", alice, bob, carol);
        Play(monday, alice, bob);
        Play(monday, alice, carol);
        Play(monday, bob, carol);

        var tuesday = NewTournament("Tuesday", alice, bob, carol);
        Play(tuesday, bob, alice);

        var standings = PlayerHistoryService.BuildStandings(new[] { monday, tuesday });

        Assert.Equal(new[] { "Alice Anderson", "Bob Baker", "Carol Clark" },
            standings.Select(row => row.Name));
        Assert.Equal(1, standings[0].Place);
        Assert.Equal(3, standings[0].FieldSize);
        Assert.Equal(2, standings[0].MatchesWon);
        Assert.Equal(1, standings[0].MatchesLost);
        Assert.Equal(2, standings[0].EventsEntered);
        Assert.Equal(2, standings[0].EventsAttended);
        Assert.Equal(2, standings[1].MatchesWon);
        Assert.Equal(1, standings[1].MatchesLost);
        Assert.Equal(0, standings[2].MatchesWon);
        Assert.Equal(2, standings[2].MatchesLost);
    }

    [Fact]
    public void ByesRunningMatchesAndWaitlistedEntrantsAreNotResults()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");
        var waitlisted = NewPlayer("Wendy", "Waite");

        var tournament = NewTournament("Monday", alice, bob, waitlisted);
        Entrant(tournament, waitlisted).IsWaitlisted = true;

        Play(tournament, alice, bob);

        var bye = new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = Entrant(tournament, alice).Id,
            Status = MatchStatus.Completed,
            WinnerEntrantId = Entrant(tournament, alice).Id
        };
        tournament.Matches.Add(bye);

        var running = new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = Entrant(tournament, alice).Id,
            Player2EntrantId = Entrant(tournament, bob).Id,
            Status = MatchStatus.InProgress
        };
        tournament.Matches.Add(running);

        var standings = PlayerHistoryService.BuildStandings(new[] { tournament });

        Assert.Equal(2, standings.Count);
        Assert.Equal(1, standings[0].MatchesWon);
        Assert.Equal(0, standings[0].MatchesLost);
        Assert.Equal(1, standings[1].MatchesLost);
        Assert.DoesNotContain(standings, row => row.Name == "Wendy Waite");
        Assert.Equal(1, standings[0].EventsEntered); // a waitlisted entry is not in the field
    }

    [Fact]
    public void AForfeitIsTheResultTheBracketGaveIt()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");

        var tournament = NewTournament("Monday", alice, bob);
        var forfeit = Play(tournament, alice, bob);
        forfeit.IsForfeit = true;

        var standings = PlayerHistoryService.BuildStandings(new[] { tournament });

        Assert.Equal(1, standings[0].MatchesWon);
        Assert.Equal(1, standings[1].MatchesLost);
    }

    [Fact]
    public void AttendanceNeedsATable_NotJustAnEntry()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");

        var played = NewTournament("Monday", alice, bob);
        Play(played, alice, bob);

        // Entered but not started: an entry without an attendance.
        var nextWeek = NewTournament("Next week", alice, bob);
        nextWeek.Status = TournamentStatus.NotStarted;

        var row = PlayerHistoryService.BuildStandings(new[] { played, nextWeek })
            .Single(standing => standing.Name == "Alice Anderson");

        Assert.Equal(2, row.EventsEntered);
        Assert.Equal(1, row.EventsAttended);
    }

    [Fact]
    public void AMatchOnATable_CountsAsAttendance_BeforeItFinishes()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");

        var tournament = NewTournament("Monday", alice, bob);
        var running = Play(tournament, alice, bob);
        running.Status = MatchStatus.InProgress;
        running.WinnerEntrantId = null;

        // No completed result yet, so there is nothing to rank - and nobody appears.
        Assert.Empty(PlayerHistoryService.BuildStandings(new[] { tournament }));
    }

    [Fact]
    public void HeadToHeadGroupsMeetingsAcrossEvents()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");
        var carol = NewPlayer("Carol", "Clark");

        var monday = NewTournament("Monday", alice, bob, carol);
        Play(monday, alice, bob);
        Play(monday, alice, carol);

        var tuesday = NewTournament("Tuesday", alice, bob);
        Play(tuesday, bob, alice);

        var rows = PlayerHistoryService.BuildHeadToHead(alice.Id, new[] { monday, tuesday });

        Assert.Equal(2, rows.Count);
        Assert.Equal("Bob Baker", rows[0].OpponentName);
        Assert.Equal(1, rows[0].Wins);
        Assert.Equal(1, rows[0].Losses);
        Assert.Equal(2, rows[0].Matches);
        Assert.Equal("Carol Clark", rows[1].OpponentName);
        Assert.Equal(1, rows[1].Wins);
        Assert.Equal(0, rows[1].Losses);
    }

    [Fact]
    public void AnUnknownPlayerHasNoMeetings()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");
        var tournament = NewTournament("Monday", alice, bob);
        Play(tournament, alice, bob);

        Assert.Empty(PlayerHistoryService.BuildHeadToHead(Guid.NewGuid(), new[] { tournament }));
    }
}
