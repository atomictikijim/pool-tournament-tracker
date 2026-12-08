using PoolTournamentManager.Core.Enums;

namespace PoolTournamentManager.Core.Services;

/// <summary>
/// The checks a match score has to pass before it becomes a result. A wrong winner is the most
/// damaging thing that can be typed into the app - it advances through every later round and decides
/// who gets paid - and a typo is easy (two digits instead of one, a negative number, the same number
/// in both boxes). The app does not know the race a table is playing, so it only refuses what cannot
/// be a real result, and asks about what is merely implausible.
/// </summary>
public static class MatchScoreGuard
{
    /// <summary>
    /// The highest winning score treated as ordinary for a game-count format (8-Ball and 10-Ball).
    /// League races top out well below this, so a higher number is far more likely a stray digit
    /// than a result.
    /// </summary>
    public const int GamesCeiling = 15;

    /// <summary>
    /// The highest ordinary winning score for 9-Ball, which the APA scores in points rather than
    /// games (a player's total can reach 75 in one match).
    /// </summary>
    public const int NineBallPointsCeiling = 75;

    /// <summary>
    /// What is wrong with these two scores, or null when they could be a real result: a score can't
    /// be negative, and a match can't end in a tie. The message is the one the director sees.
    /// </summary>
    public static string? Validate(int player1Score, int player2Score)
    {
        if (player1Score < 0 || player2Score < 0)
        {
            return "A score can't be negative.";
        }

        if (player1Score == player2Score)
        {
            return "A match cannot end in a tie; one player must win.";
        }

        return null;
    }

    /// <summary>
    /// A question to ask before recording a score that looks more like a typo than a result, or null
    /// when the score is within the range the game is played to. Deliberately a prompt rather than a
    /// refusal: a director may genuinely be running a longer race than the app assumes.
    /// </summary>
    public static string? DescribeUnusual(GameType gameType, int player1Score, int player2Score)
    {
        var high = Math.Max(player1Score, player2Score);
        var ceiling = gameType == GameType.NineBall ? NineBallPointsCeiling : GamesCeiling;
        if (high <= ceiling)
        {
            return null;
        }

        var game = gameType switch
        {
            GameType.EightBall => "8-Ball",
            GameType.NineBall => "9-Ball",
            GameType.TenBall => "10-Ball",
            _ => "this game"
        };

        return $"That score looks like a typo: {high} is above the {ceiling} the app expects for {game}. Record it anyway?";
    }
}
