using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

/// <summary>
/// The export page's content and formatting: the final results and standings tables are projections
/// of the same services the tab's panels use, the CSV is RFC 4180, and the HTML is one self-contained
/// printable page. Formatting only, no files - writing is the app's job and is tested there.
/// </summary>
public class TournamentExportServiceTests
{
    // ---- fixtures ----------------------------------------------------------------

    private static TournamentEntrant NewEntrant(Tournament tournament, string first, int seed) =>
        new()
        {
            TournamentId = tournament.Id,
            PlayerId = Guid.NewGuid(),
            Player = new Player { FirstName = first, LastName = "P" },
            SeedNumber = seed
        };

    private static Tournament BuildBracket(TournamentFormat format, int entrantCount)
    {
        var tournament = new Tournament { Name = "Test", Format = format };
        for (var i = 1; i <= entrantCount; i++)
        {
            tournament.Entrants.Add(NewEntrant(tournament, $"Seed{i}", i));
        }

        return tournament;
    }

    private static TournamentEntrant BySeed(Tournament tournament, int seed) =>
        tournament.Entrants.First(e => e.SeedNumber == seed);

    private static void Play(BracketGenerationService service, Tournament tournament, int seedA, int seedB, int winnerSeed)
    {
        var a = BySeed(tournament, seedA);
        var b = BySeed(tournament, seedB);
        var match = tournament.Matches.Single(m =>
            m.Status == MatchStatus.Scheduled &&
            ((m.Player1EntrantId == a.Id && m.Player2EntrantId == b.Id) ||
             (m.Player1EntrantId == b.Id && m.Player2EntrantId == a.Id)));

        var winnerIsPlayer1 = match.Player1EntrantId == BySeed(tournament, winnerSeed).Id;
        match.Status = MatchStatus.InProgress;
        service.RecordMatchResult(tournament, match, winnerIsPlayer1 ? 7 : 3, winnerIsPlayer1 ? 3 : 7);
    }

    /// <summary>A played-out four-player single elimination: seeds 1 and 2 in the final, 3 and 4
    /// tied for 3rd-4th, with 50/30/20 configured on a $40 pool.</summary>
    private static Tournament CompletedBracket()
    {
        var service = new BracketGenerationService();
        var tournament = BuildBracket(TournamentFormat.SingleElimination, 4);
        service.GenerateSingleElimination(tournament);
        Play(service, tournament, 1, 4, winnerSeed: 1);
        Play(service, tournament, 2, 3, winnerSeed: 2);
        Play(service, tournament, 1, 2, winnerSeed: 1);

        tournament.EntryFee = 10m;
        tournament.PrizePlaces = new List<TournamentPrizePlace>
        {
            new() { TournamentId = tournament.Id, Place = 1, Percentage = 50m },
            new() { TournamentId = tournament.Id, Place = 2, Percentage = 30m },
            new() { TournamentId = tournament.Id, Place = 3, Percentage = 20m }
        };
        return tournament;
    }

    private static Tournament CompletedRoundRobin()
    {
        var tournament = new Tournament { Name = "Test", Format = TournamentFormat.RoundRobin };
        var a = NewEntrant(tournament, "A", 1);
        var b = NewEntrant(tournament, "B", 2);
        var c = NewEntrant(tournament, "C", 3);
        tournament.Entrants.AddRange(new[] { a, b, c });

        tournament.Matches.Add(new Match { TournamentId = tournament.Id, Player1EntrantId = a.Id, Player2EntrantId = b.Id, Player1Score = 7, Player2Score = 2, WinnerEntrantId = a.Id, Status = MatchStatus.Completed });
        tournament.Matches.Add(new Match { TournamentId = tournament.Id, Player1EntrantId = a.Id, Player2EntrantId = c.Id, Player1Score = 7, Player2Score = 3, WinnerEntrantId = a.Id, Status = MatchStatus.Completed });
        tournament.Matches.Add(new Match { TournamentId = tournament.Id, Player1EntrantId = b.Id, Player2EntrantId = c.Id, Player1Score = 7, Player2Score = 1, WinnerEntrantId = b.Id, Status = MatchStatus.Completed });
        return tournament;
    }

    private static ExportTable Table(string title, params string[][] rows) =>
        new(title, new[] { "A", "B" }, rows.Select(r => (IReadOnlyList<string>)r).ToList());

    // ---- final results -----------------------------------------------------------

    [Fact]
    public void FinalResults_ListEveryPlaceWithItsPrize_InPlaceOrder()
    {
        var table = TournamentExportService.FinalResults(CompletedBracket());

        Assert.NotNull(table);
        Assert.Equal("Final results", table.Title);
        Assert.Equal(new[] { "Place", "Entrant", "Prize ($)" }, table.Headers);

        Assert.Equal(4, table.Rows.Count);
        Assert.Equal(new[] { "1", "Seed1 P", "20" }, table.Rows[0]);
        Assert.Equal(new[] { "2", "Seed2 P", "12" }, table.Rows[1]);

        // The two semifinal losers share 3rd-4th, so the place reads as the range they occupy.
        Assert.Equal("3-4", table.Rows[2][0]);
        Assert.Equal("4", table.Rows[2][2]);
        Assert.Equal("3-4", table.Rows[3][0]);
        Assert.Equal("4", table.Rows[3][2]);
    }

    [Fact]
    public void FinalResults_AreNull_UntilAnEliminationBracketCompletes()
    {
        var tournament = BuildBracket(TournamentFormat.SingleElimination, 4);
        new BracketGenerationService().GenerateSingleElimination(tournament);

        Assert.Null(TournamentExportService.FinalResults(tournament));
    }

    [Fact]
    public void ModifiedSingleElimination_CallsItsResultsQualifiers()
    {
        var service = new BracketGenerationService();
        var tournament = BuildBracket(TournamentFormat.ModifiedSingleElimination, 16);
        service.GenerateModifiedSingleElimination(tournament);

        for (var guard = 0; guard < 2000 && tournament.Status != TournamentStatus.Completed; guard++)
        {
            var match = tournament.Matches.FirstOrDefault(m => m.Status == MatchStatus.Scheduled);
            if (match is null)
            {
                break;
            }

            match.Status = MatchStatus.InProgress;
            service.RecordMatchResult(tournament, match, 7, 3);
        }

        var table = TournamentExportService.FinalResults(tournament);

        Assert.NotNull(table);
        Assert.Equal("Qualifiers", table.Title);
        Assert.Equal(2, table.Rows.Count);
        Assert.All(table.Rows, row => Assert.Equal("1", row[0]));
    }

    // ---- payouts -----------------------------------------------------------------

    [Fact]
    public void Payouts_ListEachFundedPlace_WithWhatWasPaidAndTheDay()
    {
        var tournament = CompletedBracket();
        var champion = BySeed(tournament, 1);
        champion.PrizePaid = 20m;
        champion.PrizePaidAtUtc = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc);

        var table = TournamentExportService.Payouts(tournament);

        Assert.NotNull(table);
        Assert.Equal("Payouts", table.Title);
        Assert.Equal(new[] { "Place", "Entrant", "Prize ($)", "Paid ($)", "Paid at" }, table.Headers);

        Assert.Equal(4, table.Rows.Count);
        Assert.Equal("1", table.Rows[0][0]);
        Assert.Equal("Seed1 P", table.Rows[0][1]);
        Assert.Equal("20", table.Rows[0][2]);
        Assert.Equal("20", table.Rows[0][3]);
        // The day and the time in local time: two prizes paid in one evening must read apart.
        var paidAtLocal = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc).ToLocalTime();
        Assert.Equal(
            paidAtLocal.ToString("d MMMM yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            table.Rows[0][4]);

        // An unpaid place keeps the amount it pays and leaves the two hand-out cells empty.
        Assert.Equal("2", table.Rows[1][0]);
        Assert.Equal("12", table.Rows[1][2]);
        Assert.Equal(string.Empty, table.Rows[1][3]);
        Assert.Equal(string.Empty, table.Rows[1][4]);
    }

    [Fact]
    public void Payouts_KeepATakenBackHandOut_AndSayTheTickWasCleared()
    {
        var tournament = CompletedBracket();
        var champion = BySeed(tournament, 1);
        champion.PrizePaid = 20m;
        champion.PrizePaidAtUtc = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc);
        champion.PrizePaidClearedAtUtc = new DateTime(2026, 12, 9, 20, 40, 0, DateTimeKind.Utc);

        var table = TournamentExportService.Payouts(tournament)!;

        Assert.Equal("20", table.Rows[0][3]);
        Assert.Contains("taken back", table.Rows[0][4]);
        var paidAtLocal = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc).ToLocalTime();
        Assert.Contains(
            paidAtLocal.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            table.Rows[0][4]);
    }

    [Fact]
    public void Payouts_AreNull_UntilAPlaceHasAPrize()
    {
        // A bracket pays nothing until its final is played, and a finished one with no fee pays nothing at all.
        var unfinished = BuildBracket(TournamentFormat.SingleElimination, 4);
        new BracketGenerationService().GenerateSingleElimination(unfinished);
        Assert.Null(TournamentExportService.Payouts(unfinished));

        var tournament = CompletedBracket();
        tournament.EntryFee = 0m;
        Assert.Null(TournamentExportService.Payouts(tournament));
    }

    // ---- standings ---------------------------------------------------------------

    [Fact]
    public void RoundRobinStandings_RankByWins_WithGamesAndDifferential()
    {
        var table = TournamentExportService.Standings(CompletedRoundRobin());

        Assert.NotNull(table);
        Assert.Equal("Standings", table.Title);
        Assert.Equal(new[] { "Place", "Entrant", "Wins", "Losses", "Games won", "Games lost", "Game +/-", "Games won %" }, table.Headers);

        Assert.Equal(new[] { "1", "A P", "2", "0", "14", "5", "+9", "74%" }, table.Rows[0]);
        Assert.Equal(new[] { "2", "B P", "1", "1", "9", "8", "+1", "53%" }, table.Rows[1]);
        Assert.Equal(new[] { "3", "C P", "0", "2", "4", "14", "-10", "22%" }, table.Rows[2]);
    }

    [Fact]
    public void RingGameStandings_ShowBuyInsWinningsAndNet()
    {
        var tournament = new Tournament { Name = "Ring", Format = TournamentFormat.RingGame };
        var a = NewEntrant(tournament, "A", 1);
        var b = NewEntrant(tournament, "B", 2);
        tournament.Entrants.AddRange(new[] { a, b });

        var service = new RingGameService();
        service.StartRingGame(tournament, RingGameType.NineBall, buyInAmount: 20m, fiveBallPayout: 5m, nineBallPayout: 10m);
        service.RecordMoneyBall(tournament, a.Id, RingMoneyBall.Five);

        var table = TournamentExportService.Standings(tournament);

        Assert.NotNull(table);
        Assert.Equal(new[] { "Rotation", "Entrant", "Buy-in ($)", "Winnings ($)", "Net ($)", "Cashed out" }, table.Headers);
        Assert.Equal(new[] { "1", "A P", "20", "5", "-15", "No" }, table.Rows[0]);
        Assert.Equal(new[] { "2", "B P", "20", "0", "-20", "No" }, table.Rows[1]);
    }

    [Fact]
    public void ChipStandings_ShowChipsPlacesAndWinPercentage()
    {
        var tournament = new Tournament { Name = "Chips", Format = TournamentFormat.ChipTournament };
        var a = NewEntrant(tournament, "A", 1);
        var b = NewEntrant(tournament, "B", 2);
        var c = NewEntrant(tournament, "C", 3);
        tournament.Entrants.AddRange(new[] { a, b, c });
        var tableEntity = new Table { TournamentId = tournament.Id, Label = "Table 1" };
        tournament.Tables.Add(tableEntity);

        var service = new ChipGameService();
        service.StartChipTournament(tournament, startingChips: 1);
        service.RecordGame(tournament, tableEntity.Id, a.Id, b.Id);
        service.RecordGame(tournament, tableEntity.Id, a.Id, c.Id);

        var table = TournamentExportService.Standings(tournament);

        Assert.NotNull(table);
        Assert.Equal(new[] { "Place", "Entrant", "Chips left", "Matches won", "Matches played", "Win %", "Out" }, table.Headers);

        var champion = table.Rows.Single(row => row[1] == "A P");
        Assert.Equal("1", champion[0]);
        Assert.Equal("2", champion[3]);
        Assert.Equal("100%", champion[5]);
        Assert.Equal(string.Empty, champion[6]);
    }

    [Fact]
    public void EliminationBrackets_HaveNoStandingsTable()
    {
        Assert.Null(TournamentExportService.Standings(CompletedBracket()));
        Assert.Null(TournamentExportService.Standings(BuildBracket(TournamentFormat.DoubleElimination, 4)));
    }

    // ---- CSV ---------------------------------------------------------------------

    [Fact]
    public void Csv_IsAHeaderRowThenOneRowPerLine_WithCrLfLineEndings()
    {
        var csv = TournamentExportService.ToCsv(Table("T", new[] { "1", "Ann" }, new[] { "2", "Ben" }));

        Assert.Equal("A,B\r\n1,Ann\r\n2,Ben\r\n", csv);
    }

    [Fact]
    public void Csv_QuotesOnlyTheCellsThatNeedIt_AndDoublesInnerQuotes()
    {
        var table = new ExportTable(
            "T",
            new[] { "Name", "Note" },
            new List<IReadOnlyList<string>> { new[] { "Smith, Jr.", "said \"hi\"" } });

        var csv = TournamentExportService.ToCsv(table);

        Assert.Equal("Name,Note\r\n\"Smith, Jr.\",\"said \"\"hi\"\"\"\r\n", csv);
    }

    [Fact]
    public void Csv_QuotesACellWithALineBreak()
    {
        var table = new ExportTable("T", new[] { "Note" }, new List<IReadOnlyList<string>> { new[] { "one\ntwo" } });

        Assert.Equal("Note\r\n\"one\ntwo\"\r\n", TournamentExportService.ToCsv(table));
    }

    // ---- HTML --------------------------------------------------------------------

    [Fact]
    public void Html_IsOneSelfContainedPage_WithEverySectionInTheOrderGiven()
    {
        var tournament = CompletedBracket();
        tournament.EventDate = new DateOnly(2026, 12, 8);
        var document = TournamentExportService.BuildDocument(
            tournament,
            new[]
            {
                TournamentExportService.FinalResults(tournament)!,
                TournamentExportService.Standings(CompletedRoundRobin())!
            },
            new DateTime(2026, 12, 8, 19, 5, 0));

        var html = TournamentExportService.ToHtml(document);

        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<h1>Test</h1>", html);
        Assert.Contains("Event date: 8 December 2026", html);
        Assert.Contains("Single Elimination", html);
        Assert.Contains("8-Ball", html);
        Assert.Contains("4 entrants", html);
        Assert.Contains("<h2>Final results</h2>", html);
        Assert.Contains("<h2>Standings</h2>", html);
        Assert.True(html.IndexOf("Final results", StringComparison.Ordinal) < html.IndexOf("Standings", StringComparison.Ordinal));
        Assert.Contains("Exported 8 December 2026 19:05 by Pool Tournament Manager", html);

        // Everything the page needs is in the page: no stylesheet, script or font to fetch.
        Assert.DoesNotContain("http://", html);
        Assert.DoesNotContain("https://", html);
        Assert.Contains("<style>", html);
    }

    [Fact]
    public void Html_EscapesPlayerNamesAndHeaders()
    {
        var tournament = new Tournament { Name = "Friday <Night> & \"Friends\"", Format = TournamentFormat.RoundRobin };
        var entrant = NewEntrant(tournament, "O'Brien & Sons <b>", 1);
        tournament.Entrants.Add(entrant);
        var table = new ExportTable(
            "R&D",
            new[] { "<Name>" },
            new List<IReadOnlyList<string>> { new[] { "A & B <script>" } });

        var html = TournamentExportService.ToHtml(
            TournamentExportService.BuildDocument(tournament, new[] { table }, DateTime.Now));

        Assert.Contains("Friday &lt;Night&gt; &amp; &quot;Friends&quot;", html);
        Assert.Contains("<h2>R&amp;D</h2>", html);
        Assert.Contains("&lt;Name&gt;", html);
        Assert.Contains("A &amp; B &lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
    }

    [Fact]
    public void EventDateLine_SaysSoWhenTheTournamentNeverRecordedOne()
    {
        var tournament = new Tournament { Name = "Test", Format = TournamentFormat.RoundRobin, CreatedAtUtc = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc) };

        var line = TournamentExportService.DescribeDate(tournament);

        Assert.Contains("Event date not recorded", line);
        Assert.Contains("created", line);
    }

    [Fact]
    public void EventDateLine_PrefersTheRecordedEventDate()
    {
        var tournament = new Tournament
        {
            Name = "Test",
            Format = TournamentFormat.RoundRobin,
            CreatedAtUtc = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc),
            EventDate = new DateOnly(2026, 12, 8)
        };

        Assert.Equal("Event date: 8 December 2026", TournamentExportService.DescribeDate(tournament));
    }

    // ---- names -------------------------------------------------------------------

    [Fact]
    public void FileStem_IsTheTournamentNameAndItsEventDate_WithIllegalCharactersReplaced()
    {
        var tournament = new Tournament
        {
            Name = "Fri: night/8-ball",
            Format = TournamentFormat.SingleElimination,
            EventDate = new DateOnly(2026, 12, 8)
        };

        var stem = TournamentExportService.FileStem(tournament);

        Assert.Equal("Fri- night-8-ball 2026-12-08", stem);
        Assert.DoesNotContain(Path.GetInvalidFileNameChars(), c => stem.Contains(c));
    }

    [Fact]
    public void DefaultFileName_UsesTheEventDate_AndFallsBackToTheCreationDate()
    {
        var tournament = new Tournament
        {
            Name = "Forfeit check",
            Format = TournamentFormat.SingleElimination,
            CreatedAtUtc = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc),
            EventDate = new DateOnly(2026, 12, 8)
        };

        Assert.Equal("Forfeit check 2026-12-08.html", TournamentExportService.DefaultFileName(tournament, "html"));
        Assert.Equal("Forfeit check 2026-12-08.csv", TournamentExportService.DefaultFileName(tournament, ".csv"));

        tournament.EventDate = null;
        Assert.Equal("Forfeit check 2026-11-01.html", TournamentExportService.DefaultFileName(tournament, "html"));
    }

    [Fact]
    public void Describe_NamesTheFormatGameAndPlayingField()
    {
        var tournament = new Tournament { Name = "Test", Format = TournamentFormat.DoubleElimination, GameType = GameType.NineBall };
        tournament.Entrants.Add(NewEntrant(tournament, "A", 1));
        tournament.Entrants.Add(NewEntrant(tournament, "B", 2));
        var waitlisted = NewEntrant(tournament, "C", 3);
        waitlisted.IsWaitlisted = true;
        tournament.Entrants.Add(waitlisted);

        // The waitlisted entrant never plays, so the field is two - as the pool and the sheet count it.
        Assert.Equal("Double Elimination  ·  9-Ball  ·  2 entrants", TournamentExportService.Describe(tournament));
    }
}
