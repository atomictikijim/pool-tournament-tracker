using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The lock on a finished tournament: the Core service refuses to reopen a result while the flag is
/// set, so no caller can correct a locked record even if a button were reachable. The lock itself is
/// a flag on the tournament (see the Data tests for the round trip) - this is the rule the app relies
/// on when a locked board is on screen.
/// </summary>
public class TournamentLockTests
{
    private static Tournament NewFinishedFinal()
    {
        var tournament = new Tournament
        {
            Name = "Locked final",
            Format = TournamentFormat.SingleElimination,
        };

        for (var i = 0; i < 2; i++)
        {
            var player = new Player { FirstName = $"P{i}", LastName = "Player" };
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                PlayerId = player.Id,
                Player = player,
            });
        }

        SeedingService.AssignSeeds(tournament.Entrants, RatingSystem.Fargo);
        var service = new BracketGenerationService();
        service.GenerateSingleElimination(tournament);
        var match = tournament.Matches.Single(m => !m.IsBye);
        match.Status = MatchStatus.InProgress;
        match.StartedAtUtc = DateTime.UtcNow.AddMinutes(-20);
        service.RecordMatchResult(tournament, match, 5, 2);
        return tournament;
    }

    [Fact]
    public void ALockedTournament_RefusesToReopenItsResult()
    {
        var tournament = NewFinishedFinal();
        var match = tournament.Matches.Single(m => !m.IsBye);
        var winner = match.WinnerEntrantId;

        tournament.IsLocked = true;
        var error = Assert.Throws<InvalidOperationException>(
            () => new BracketGenerationService().ReopenMatch(tournament, match));

        Assert.Contains("locked", error.Message);
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Equal(MatchStatus.Completed, match.Status);
        Assert.Equal(winner, match.WinnerEntrantId);
        Assert.Equal(0, match.ReopenCount);
    }

    [Fact]
    public void AnUnlockedTournament_ReopensAsBefore()
    {
        var tournament = NewFinishedFinal();
        var match = tournament.Matches.Single(m => !m.IsBye);

        tournament.IsLocked = false;
        new BracketGenerationService().ReopenMatch(tournament, match);

        Assert.Equal(TournamentStatus.InProgress, tournament.Status);
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Equal(1, match.ReopenCount);
    }
}
