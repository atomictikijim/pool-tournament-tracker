using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Export dialog's Table history section: offered as soon as a match has been played on a table,
/// carrying the same numbers the Core service computes (matches run, average minutes, reopened
/// results), and greyed out with a reason when there is nothing to report.
/// </summary>
public class ExportTableHistoryTests : IDisposable
{
    private readonly string _exportDir = Path.Combine(Path.GetTempPath(), $"ptm-tablehistory-{Guid.NewGuid():N}");

    public ExportTableHistoryTests()
    {
        Directory.CreateDirectory(_exportDir);
    }

    private static readonly DateTime Start = new(2026, 12, 8, 18, 0, 0, DateTimeKind.Utc);

    private static Tournament Entrants(params string[] tableLabels)
    {
        var tournament = new Tournament { Name = "League night", Format = TournamentFormat.RoundRobin, EventDate = new DateOnly(2026, 12, 8) };
        foreach (var label in tableLabels)
        {
            tournament.Tables.Add(new Table { TournamentId = tournament.Id, Label = label });
        }

        return tournament;
    }

    private static Match AddMatch(Tournament tournament, Table table, int minutes, int reopenCount = 0)
    {
        var match = new Match
        {
            TournamentId = tournament.Id,
            TableId = table.Id,
            Status = MatchStatus.Completed,
            WinnerEntrantId = Guid.NewGuid(),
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
    public void APlayedTable_OffersTheSection_WithItsNumbers()
    {
        var tournament = Entrants("Table 1", "Table 2");
        AddMatch(tournament, tournament.Tables[0], 20, reopenCount: 1);
        AddMatch(tournament, tournament.Tables[0], 40);

        var vm = new ExportViewModel(tournament, null);

        Assert.True(vm.HasTableHistory);
        Assert.True(vm.ExportTableHistory); // ticked by default, like the other sections
        Assert.True(vm.CanExport);
        Assert.Equal(string.Empty, vm.TableHistoryHint);

        var table = vm.TableHistoryTable!;
        Assert.Equal("Table history", table.Title);
        Assert.Equal(new[] { "Table", "Matches run", "Average (min)", "Disputes" }, table.Headers);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal(new[] { "Table 1", "2", "30", "1" }, table.Rows[0]);
        Assert.Equal(new[] { "Table 2", "0", string.Empty, "0" }, table.Rows[1]);
    }

    [Fact]
    public void ACsvExport_WritesTheTableHistoryBesideTheOtherSections()
    {
        var tournament = Entrants("Table 1");
        AddMatch(tournament, tournament.Tables[0], 25);
        var vm = new ExportViewModel(tournament, null) { SelectedFormat = ExportFormat.Csv };
        vm.ExportStandings = false; // keep the check to the section under test

        var written = vm.Export(Path.Combine(_exportDir, "league night.csv"));

        Assert.Equal(new[] { Path.Combine(_exportDir, "league night-table-history.csv") }, written);
        var csv = File.ReadAllText(written[0]);
        Assert.StartsWith("Table,Matches run,Average (min),Disputes", csv);
        Assert.Contains("Table 1,1,25,0", csv);
    }

    [Fact]
    public void AHtmlExport_PrintsTheSection()
    {
        var tournament = Entrants("Table 1");
        AddMatch(tournament, tournament.Tables[0], 18);
        var vm = new ExportViewModel(tournament, null);
        vm.ExportFinalResults = false;

        var path = Path.Combine(_exportDir, "league night.html");
        vm.Export(path);

        var html = File.ReadAllText(path);
        Assert.Contains("<h2>Table history</h2>", html);
        Assert.Contains("Table 1", html);
        Assert.Contains("18", html);
    }

    [Fact]
    public void NothingPlayedYet_GreysTheSectionOut_AndSaysWhy()
    {
        var played = Entrants("Table 1");
        var beforePlay = new ExportViewModel(played, null);

        Assert.False(beforePlay.HasTableHistory);
        Assert.False(beforePlay.ExportTableHistory);
        Assert.Contains("once a match has been played", beforePlay.TableHistoryHint);

        var noTables = new ExportViewModel(Entrants(), null);
        Assert.False(noTables.HasTableHistory);
        Assert.Contains("no tables", noTables.TableHistoryHint);
    }

    public void Dispose()
    {
        if (Directory.Exists(_exportDir))
        {
            try { Directory.Delete(_exportDir, recursive: true); } catch { }
        }
    }
}
