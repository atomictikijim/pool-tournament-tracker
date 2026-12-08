using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The score guard: what can't be a result is refused, and what merely looks unlikely is questioned.
/// A wrong winner is the one mistake that carries through every later round and into the payout list,
/// so these are the checks every Finish goes through.
/// </summary>
public class MatchScoreGuardTests
{
    [Theory]
    [InlineData(7, 5)]
    [InlineData(0, 5)]
    [InlineData(5, 0)]
    [InlineData(1, 2)]
    public void Validate_AcceptsAnyTwoDifferentNonNegativeScores(int player1, int player2)
    {
        Assert.Null(MatchScoreGuard.Validate(player1, player2));
    }

    [Fact]
    public void Validate_RefusesATie()
    {
        Assert.Equal(
            "A match cannot end in a tie; one player must win.",
            MatchScoreGuard.Validate(5, 5));
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(5, -1)]
    public void Validate_RefusesANegativeScore(int player1, int player2)
    {
        Assert.Equal("A score can't be negative.", MatchScoreGuard.Validate(player1, player2));
    }

    [Theory]
    [InlineData(GameType.EightBall, 7, 5)]
    [InlineData(GameType.EightBall, 15, 13)]
    [InlineData(GameType.TenBall, 9, 2)]
    [InlineData(GameType.NineBall, 60, 45)]
    [InlineData(GameType.NineBall, 75, 20)]
    public void DescribeUnusual_IsQuietWithinTheGamesRange(GameType game, int player1, int player2)
    {
        Assert.Null(MatchScoreGuard.DescribeUnusual(game, player1, player2));
    }

    [Theory]
    [InlineData(GameType.EightBall, 51, 3)]   // a stray digit on a race to 5
    [InlineData(GameType.TenBall, 3, 21)]     // ... in either box
    [InlineData(GameType.NineBall, 100, 2)]   // above the APA's 75-point maximum
    public void DescribeUnusual_FlagsAScoreAboveTheGamesRange(GameType game, int player1, int player2)
    {
        var question = MatchScoreGuard.DescribeUnusual(game, player1, player2);

        Assert.NotNull(question);
        Assert.Contains("typo", question);
        Assert.Contains(Math.Max(player1, player2).ToString(), question);
    }
}
