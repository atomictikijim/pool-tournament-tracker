using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The per-table record: finished matches grouped by the table they kept, their average length under
/// the pacing rule (played matches of a believable length only), and the matches whose result was
/// reopened. Running and scheduled matches are not a table's history yet, and a table that has run
/// nothing is still listed.
/// </summary>
public class TableHistoryServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 8, 18, 0, 0, DateTimeKind.Utc);

    private static Tournament NewTournament(params string[] tableLabels)
    {
        var tournament = new Tournament { Name = "Table history" };
        foreach (var label in tableLabels)
        {
            tournament.Tables.Add(new Table { TournamentId = tournament.Id, Label = label });
        }

        return tournament;
    }

    private static Match Played(Tournament tournament, Table? table, int minutes, bool forfeit = false, int reopenCount = 0)
    {
        var match = new Match
        {
            TournamentId = tournament.Id,
            TableId = table?.Id,
            Status = MatchStatus.Completed,
            IsForfeit = forfeit,
            ReopenCount = reopenCount,
            StartedAtUtc = Start,
            FinishedAtUtc = Start.AddMinutes(minutes),
            Player1EntrantId = Guid.NewGuid(),
            Player2EntrantId = Guid.NewGuid(),
        };
        tournament.Matches.Add(match);
        return match;
    }

    [Fact]
    public void GroupsFinishedMatchesByTable_AndAveragesTheirDurations()
    {
        var tournament = NewTournament("Table 1", "Table 2");
        var one = tournament.Tables[0];

        Played(tournament, one, 20);
        Played(tournament, one, 40);

        var history = TableHistoryService.Build(tournament);

        Assert.Equal(2, history.Count);
        Assert.Equal("Table 1", history[0].TableLabel);
        Assert.Equal(2, history[0].MatchesRun);
        Assert.Equal(2, history[0].MeasuredMatchCount);
        Assert.Equal(TimeSpan.FromMinutes(30), history[0].AverageDuration);

        // A table that has not run a match is still reported, with no average to give.
        Assert.Equal("Table 2", history[1].TableLabel);
        Assert.Equal(0, history[1].MatchesRun);
        Assert.Null(history[1].AverageDuration);
        Assert.Equal(0, history[1].Disputes);
    }

    [Fact]
    public void RunningScheduledAndByesAreNotMatchesRun()
    {
        var tournament = NewTournament("Table 1");
        var table = tournament.Tables[0];

        var finished = Played(tournament, table, 20);
        var running = Played(tournament, table, 20);
        running.Status = MatchStatus.InProgress;
        running.FinishedAtUtc = null;
        var scheduled = Played(tournament, table, 20);
        scheduled.Status = MatchStatus.Scheduled;
        scheduled.StartedAtUtc = null;
        scheduled.FinishedAtUtc = null;
        var bye = Played(tournament, table, 5);
        bye.Player2EntrantId = null;

        var row = Assert.Single(TableHistoryService.Build(tournament));

        Assert.Equal(1, row.MatchesRun);
        Assert.Equal(TimeSpan.FromMinutes(20), row.AverageDuration);
        Assert.NotEqual(Guid.Empty, finished.Id);
    }

    [Fact]
    public void ForfeitsAndBlipsCountAsRunButNotInTheAverage()
    {
        var tournament = NewTournament("Table 1");
        var table = tournament.Tables[0];

        Played(tournament, table, 20);
        Played(tournament, table, 30, forfeit: true);

        // A match stopped a few seconds after it started is not a match length.
        var blip = Played(tournament, table, 0);
        blip.FinishedAtUtc = blip.StartedAtUtc!.Value.AddSeconds(5);

        var row = Assert.Single(TableHistoryService.Build(tournament));

        Assert.Equal(3, row.MatchesRun);
        Assert.Equal(1, row.MeasuredMatchCount);
        Assert.Equal(TimeSpan.FromMinutes(20), row.AverageDuration);
    }

    [Fact]
    public void DisputesAreTheFinishedMatchesThatWereReopened()
    {
        var tournament = NewTournament("Table 1", "Table 2");
        var one = tournament.Tables[0];
        var two = tournament.Tables[1];

        Played(tournament, one, 25, reopenCount: 1);
        Played(tournament, one, 35);
        Played(tournament, one, 45, reopenCount: 2);
        Played(tournament, two, 30);

        var history = TableHistoryService.Build(tournament);

        // Two disputed matches on Table 1, even though one of them was reopened twice.
        Assert.Equal(2, history[0].Disputes);
        Assert.Equal(0, history[1].Disputes);
    }

    [Fact]
    public void TablesAreListedInBoardOrder_AndNoneAreDropped()
    {
        var tournament = NewTournament("Table 10", "Table 2", "Banquet");

        var history = TableHistoryService.Build(tournament);

        Assert.Equal(
            new[] { "Table 2", "Table 10", "Banquet" },
            history.Select(row => row.TableLabel));
    }

    [Fact]
    public void NoTables_MeansNoHistory()
    {
        Assert.Empty(TableHistoryService.Build(NewTournament()));
    }
}
