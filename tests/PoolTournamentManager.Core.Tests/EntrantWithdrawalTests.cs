using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// Withdrawing an entrant turns "they have gone" into results: every match they had left is a forfeit
/// to the opponent, no scores are invented, and the bracket/standings move on as though the match had
/// been played. The sweep is the part that matters - a withdrawal can only reach a match that has
/// materialized, and a double elimination entrant's losers-bracket match only appears once someone
/// else's result drops an opponent beside them.
/// </summary>
public class EntrantWithdrawalTests
{
    private readonly BracketGenerationService _bracket = new();

    private static Tournament BuildTournament(int entrantCount, TournamentFormat format)
    {
        var tournament = new Tournament { Name = "Test", Format = format };
        for (var i = 1; i <= entrantCount; i++)
        {
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                PlayerId = Guid.NewGuid(),
                SeedNumber = i,
                Player = new Player { FirstName = $"Player", LastName = $"{i}" }
            });
        }
        return tournament;
    }

    private static TournamentEntrant BySeed(Tournament tournament, int seed) =>
        tournament.Entrants.First(e => e.SeedNumber == seed);

    private static bool Involves(Match match, Guid entrantId) =>
        match.Player1EntrantId == entrantId || match.Player2EntrantId == entrantId;

    private void PlayBetween(Tournament tournament, int seedA, int seedB, int winnerSeed)
    {
        var a = BySeed(tournament, seedA);
        var b = BySeed(tournament, seedB);
        var match = tournament.Matches.Single(m =>
            m.Status == MatchStatus.Scheduled &&
            ((m.Player1EntrantId == a.Id && m.Player2EntrantId == b.Id) ||
             (m.Player1EntrantId == b.Id && m.Player2EntrantId == a.Id)));

        var winnerIsPlayer1 = match.Player1EntrantId == BySeed(tournament, winnerSeed).Id;
        match.Status = MatchStatus.InProgress;
        _bracket.RecordMatchResult(tournament, match, winnerIsPlayer1 ? 7 : 3, winnerIsPlayer1 ? 3 : 7);
    }

    [Fact]
    public void WithdrawingFromTheOnlyMatch_ForfeitsItAndCrownsTheOpponent()
    {
        var tournament = BuildTournament(2, TournamentFormat.SingleElimination);
        _bracket.GenerateSingleElimination(tournament);
        var final = Assert.Single(tournament.Matches);

        var outcome = EntrantWithdrawalService.Withdraw(tournament, BySeed(tournament, 1).Id, _bracket);

        Assert.Single(outcome.Forfeited);
        Assert.True(final.IsForfeit);
        Assert.Equal(MatchStatus.Completed, final.Status);
        Assert.Null(final.Player1Score);
        Assert.Null(final.Player2Score);
        Assert.Equal(BySeed(tournament, 2).Id, final.WinnerEntrantId);
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.True(BySeed(tournament, 1).IsWithdrawn);
    }

    [Fact]
    public void WithdrawingFromTheFirstRound_ForfeitsThatMatchOnly_AndTheOpponentMovesOn()
    {
        var tournament = BuildTournament(4, TournamentFormat.SingleElimination);
        _bracket.GenerateSingleElimination(tournament);

        var outcome = EntrantWithdrawalService.Withdraw(tournament, BySeed(tournament, 1).Id, _bracket);

        var walkover = Assert.Single(outcome.Forfeited);
        Assert.True(walkover.IsForfeit);
        Assert.Null(walkover.Player1Score);
        Assert.Equal(BySeed(tournament, 4).Id, walkover.WinnerEntrantId);

        // The other semifinal is played: the final fills with the winner of the walkover.
        PlayBetween(tournament, 2, 3, winnerSeed: 2);
        var final = tournament.Matches.Single(m => m.Status == MatchStatus.Scheduled);
        Assert.True(final.Player1EntrantId == BySeed(tournament, 4).Id
            || final.Player2EntrantId == BySeed(tournament, 4).Id);
    }

    [Fact]
    public void AWithdrawalInDoubleElimination_SettlesTheLosersMatchWhenItMaterializes()
    {
        var tournament = BuildTournament(4, TournamentFormat.DoubleElimination);
        _bracket.GenerateDoubleElimination(tournament);
        var withdrawn = BySeed(tournament, 1);

        var first = EntrantWithdrawalService.Withdraw(tournament, withdrawn.Id, _bracket);

        // Only the winners-bracket match exists yet; their losers-bracket match is still a slot.
        Assert.Single(first.Forfeited);
        Assert.DoesNotContain(tournament.Matches,
            m => m.Status != MatchStatus.Completed && Involves(m, withdrawn.Id));

        // The other winners-bracket match is played, dropping its loser beside the withdrawn entrant.
        PlayBetween(tournament, 2, 3, winnerSeed: 2);
        var second = EntrantWithdrawalService.ForfeitOutstanding(tournament, _bracket);

        var losersWalkover = Assert.Single(second.Forfeited);
        Assert.True(losersWalkover.IsForfeit);
        Assert.Equal(BySeed(tournament, 3).Id, losersWalkover.WinnerEntrantId);
        Assert.DoesNotContain(tournament.Matches,
            m => m.Status != MatchStatus.Completed && Involves(m, withdrawn.Id));
    }

    [Fact]
    public void WithdrawingFromARoundRobin_ForfeitsEveryMatchTheyHadLeft_AndTheStandingsCountThem()
    {
        var tournament = BuildTournament(4, TournamentFormat.RoundRobin);
        new RoundRobinSchedulingService().GenerateSchedule(tournament);
        var withdrawn = BySeed(tournament, 1);

        var outcome = EntrantWithdrawalService.Withdraw(tournament, withdrawn.Id, _bracket);

        Assert.Equal(3, outcome.Forfeited.Count);
        Assert.All(outcome.Forfeited, m => Assert.True(m.IsForfeit));
        Assert.All(outcome.Forfeited, m => Assert.Equal(MatchStatus.Completed, m.Status));
        Assert.All(outcome.Forfeited, m => Assert.Null(m.Player1Score));

        var standings = RoundRobinStandingsService.ComputeStandings(tournament);
        var row = standings.Single(r => r.Entrant.Id == withdrawn.Id);
        Assert.Equal(0, row.Wins);
        Assert.Equal(3, row.Losses);
        Assert.All(tournament.Entrants.Where(e => e.Id != withdrawn.Id), e =>
            Assert.Equal(1, standings.Single(r => r.Entrant.Id == e.Id).Wins));
    }

    [Fact]
    public void WithdrawingFromACompletedTournament_IsRefused()
    {
        var tournament = BuildTournament(2, TournamentFormat.SingleElimination);
        _bracket.GenerateSingleElimination(tournament);
        var final = tournament.Matches.Single();
        final.Status = MatchStatus.InProgress;
        _bracket.RecordMatchResult(tournament, final, 7, 3);
        Assert.Equal(TournamentStatus.Completed, tournament.Status);

        var error = Assert.Throws<InvalidOperationException>(() =>
            EntrantWithdrawalService.Withdraw(tournament, BySeed(tournament, 1).Id, _bracket));

        Assert.Contains("complete", error.Message);
        Assert.False(BySeed(tournament, 1).IsWithdrawn);
    }

    [Fact]
    public void ReopeningAForfeitedMatch_PutsItBackInPlay()
    {
        var tournament = BuildTournament(4, TournamentFormat.SingleElimination);
        _bracket.GenerateSingleElimination(tournament);
        var outcome = EntrantWithdrawalService.Withdraw(tournament, BySeed(tournament, 1).Id, _bracket);
        var walkover = Assert.Single(outcome.Forfeited);

        _bracket.ReopenMatch(tournament, walkover);

        Assert.False(walkover.IsForfeit);
        Assert.Equal(MatchStatus.InProgress, walkover.Status);
        Assert.Null(walkover.WinnerEntrantId);
    }

    [Fact]
    public void ReinstatingAnEntrant_ClearsTheFlagButKeepsTheRecordedForfeits()
    {
        var tournament = BuildTournament(4, TournamentFormat.SingleElimination);
        _bracket.GenerateSingleElimination(tournament);
        var withdrawn = BySeed(tournament, 1);
        var outcome = EntrantWithdrawalService.Withdraw(tournament, withdrawn.Id, _bracket);
        var walkover = Assert.Single(outcome.Forfeited);

        EntrantWithdrawalService.Reinstate(tournament, withdrawn.Id);

        Assert.False(withdrawn.IsWithdrawn);
        Assert.True(walkover.IsForfeit);
        Assert.Equal(MatchStatus.Completed, walkover.Status);
    }
}
