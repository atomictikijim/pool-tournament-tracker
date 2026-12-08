using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Players tab's season drill-down: the words the panel puts around the Core numbers - record,
/// attendance, place - plus the standings and head-to-head rows, and the plain note shown before a
/// player has a result.
/// </summary>
public class PlayerHistoryViewModelTests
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

    private static void Play(Tournament tournament, Player winner, Player loser)
    {
        var winnerEntrant = tournament.Entrants.Single(entrant => entrant.PlayerId == winner.Id);
        var loserEntrant = tournament.Entrants.Single(entrant => entrant.PlayerId == loser.Id);
        tournament.Matches.Add(new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = winnerEntrant.Id,
            Player2EntrantId = loserEntrant.Id,
            WinnerEntrantId = winnerEntrant.Id,
            Status = MatchStatus.Completed
        });
    }

    [Fact]
    public void DescribesTheRecordAttendanceAndPlace()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");

        var monday = NewTournament("Monday", alice, bob);
        Play(monday, alice, bob);
        var tuesday = NewTournament("Tuesday", alice, bob);
        Play(tuesday, alice, bob);

        var vm = PlayerHistoryViewModel.Build(alice, new[] { monday, tuesday });

        Assert.True(vm.HasRecord);
        Assert.Equal("Alice Anderson", vm.PlayerName);
        Assert.Equal("2 matches: 2 won, 0 lost  ·  100% won", vm.Summary);
        Assert.Equal("Played in 2 of 2 events entered", vm.Attendance);
        Assert.Equal("1st of 2 players by matches won", vm.Standing);

        var standingRow = vm.Standings[0];
        Assert.Equal("1", standingRow.Place);
        Assert.Equal("Alice Anderson", standingRow.Name);
        Assert.Equal("2", standingRow.Wins);
        Assert.Equal("100%", standingRow.WinPercentage);

        var headToHead = Assert.Single(vm.HeadToHead);
        Assert.Equal("Bob Baker", headToHead.Opponent);
        Assert.Equal("2", headToHead.Wins);
        Assert.Equal("0", headToHead.Losses);
    }

    [Fact]
    public void APlayerWithoutAResult_GetsANoteAndNoRows()
    {
        var alice = NewPlayer("Alice", "Anderson");
        var bob = NewPlayer("Bob", "Baker");
        var tournament = NewTournament("Next week", alice, bob);
        tournament.Status = TournamentStatus.NotStarted;

        var vm = PlayerHistoryViewModel.Build(alice, new[] { tournament });

        Assert.False(vm.HasRecord);
        Assert.Equal("No completed matches yet.", vm.Summary);
        Assert.Equal(string.Empty, vm.Attendance);
        Assert.Equal(string.Empty, vm.Standing);
        Assert.Empty(vm.Standings);
        Assert.Empty(vm.HeadToHead);
    }
}
