namespace PoolTournamentManager.Data.Persistence;

/// <summary>
/// What a test read of one backup found: the row counts in its main tables. A copy that fails the
/// test throws instead, so a result only ever describes a file that opened and passed its check.
/// </summary>
public sealed record BackupTestResult(string Path, int Tournaments, int Players, int Teams, int Matches)
{
    public string FileName => System.IO.Path.GetFileName(Path);

    /// <summary>
    /// One line for the Backups window, e.g. "This copy is readable: 12 tournaments, 84 players,
    /// 6 teams, 310 matches."
    /// </summary>
    public string Summary =>
        $"This copy is readable: {Count(Tournaments, "tournament", "tournaments")}, "
        + $"{Count(Players, "player", "players")}, {Count(Teams, "team", "teams")}, "
        + $"{Count(Matches, "match", "matches")}.";

    private static string Count(int value, string singular, string plural) =>
        $"{value} {(value == 1 ? singular : plural)}";
}
