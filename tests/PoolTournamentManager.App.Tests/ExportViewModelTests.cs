using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Export dialog's view model: which sections a format actually offers, what the file names are,
/// and what lands on disk. The table content itself is covered in the Core suite; here the point is
/// that the dialog never offers an empty section and that a CSV export leaves one file per section
/// rather than three tables stacked in one file.
/// </summary>
public class ExportViewModelTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-export-{Guid.NewGuid():N}.db");
    private readonly string _exportDir = Path.Combine(Path.GetTempPath(), $"ptm-export-files-{Guid.NewGuid():N}");

    public ExportViewModelTests()
    {
        Directory.CreateDirectory(_exportDir);
    }

    // ---- fixtures ---------------------------------------------------------------

    private static TournamentEntrant NewEntrant(Tournament tournament, string first, int seed) =>
        new()
        {
            TournamentId = tournament.Id,
            PlayerId = Guid.NewGuid(),
            Player = new Player { FirstName = first, LastName = "P" },
            SeedNumber = seed
        };

    private static Tournament Bracket(TournamentFormat format, int count, bool complete)
    {
        var tournament = new Tournament { Name = "Forfeit check", Format = format, EventDate = new DateOnly(2026, 12, 8) };
        for (var i = 1; i <= count; i++)
        {
            tournament.Entrants.Add(NewEntrant(tournament, $"Seed{i}", i));
        }

        var service = new BracketGenerationService();
        service.GenerateSingleElimination(tournament);
        if (!complete)
        {
            return tournament;
        }

        void Play(int a, int b, int winner)
        {
            var ea = tournament.Entrants.First(e => e.SeedNumber == a);
            var eb = tournament.Entrants.First(e => e.SeedNumber == b);
            var match = tournament.Matches.Single(m =>
                m.Status == MatchStatus.Scheduled &&
                ((m.Player1EntrantId == ea.Id && m.Player2EntrantId == eb.Id) ||
                 (m.Player1EntrantId == eb.Id && m.Player2EntrantId == ea.Id)));
            var winnerIsPlayer1 = match.Player1EntrantId == tournament.Entrants.First(e => e.SeedNumber == winner).Id;
            match.Status = MatchStatus.InProgress;
            service.RecordMatchResult(tournament, match, winnerIsPlayer1 ? 7 : 3, winnerIsPlayer1 ? 3 : 7);
        }

        Play(1, 4, 1);
        Play(2, 3, 2);
        Play(1, 2, 1);
        return tournament;
    }

    private static Tournament RoundRobin()
    {
        var tournament = new Tournament { Name = "RR night", Format = TournamentFormat.RoundRobin };
        var a = NewEntrant(tournament, "Ann", 1);
        var b = NewEntrant(tournament, "Ben", 2);
        tournament.Entrants.AddRange(new[] { a, b });
        tournament.Matches.Add(new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = a.Id,
            Player2EntrantId = b.Id,
            Player1Score = 7,
            Player2Score = 2,
            WinnerEntrantId = a.Id,
            Status = MatchStatus.Completed
        });
        return tournament;
    }

    private static Tournament RingGame()
    {
        var tournament = new Tournament { Name = "Ring", Format = TournamentFormat.RingGame };
        tournament.Entrants.Add(NewEntrant(tournament, "Ann", 1));
        tournament.Entrants.Add(NewEntrant(tournament, "Ben", 2));
        new RingGameService().StartRingGame(tournament, RingGameType.NineBall, 20m, 5m, 10m);
        return tournament;
    }

    /// <summary>The tab's real round sheet for a four-player bracket, built over a real database -
    /// the sheet is derived from the board, so it can't be faked with a stub.</summary>
    private async Task<RoundTableSheetViewModel?> SheetForBracketAsync()
    {
        var options = new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options;
        using var context = new PoolTournamentDbContext(options);
        context.Database.Migrate();

        var tournamentRepo = new TournamentRepository(context);
        var playerRepo = new PlayerRepository(context);
        var teamRepo = new TeamRepository(context);
        var state = new PoolTournamentManager.App.Services.TournamentStateService(tournamentRepo);
        var vm = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);

        foreach (var fullName in new[] { "Alice Anderson", "Ben Baker", "Cara Chen", "Dan Diaz" })
        {
            var parts = fullName.Split(' ');
            await playerRepo.AddAsync(new Player { FirstName = parts[0], LastName = parts[1] });
        }

        await vm.InitializeAsync();
        vm.NewTournamentName = "Sheet night";
        vm.NewTournamentFormat = TournamentFormat.SingleElimination;
        vm.NewTournamentTableCount = 2;
        foreach (var candidate in vm.EntrantCandidates)
        {
            candidate.IsSelected = true;
        }

        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)vm.CreateTournamentCommand).ExecuteAsync(null);
        return vm.RoundSheet;
    }

    // ---- what each format offers -------------------------------------------------

    [Fact]
    public void ACompletedBracket_OffersFinalResults_AndNoStandingsOrSheet()
    {
        var vm = new ExportViewModel(Bracket(TournamentFormat.SingleElimination, 4, complete: true), null);

        Assert.True(vm.HasFinalResults);
        Assert.True(vm.ExportFinalResults);
        Assert.False(vm.HasStandings);
        Assert.False(vm.ExportStandings);
        Assert.False(vm.HasRoundSheet);
        Assert.True(vm.CanExport);
        Assert.Empty(vm.FinalResultsHint);

        // The row is still shown, greyed out, with the reason: an elimination bracket's finishing
        // order is the final results, so it has no separate standings to export.
        Assert.Contains("Round Robin", vm.StandingsHint);
    }

    [Fact]
    public void AnIncompleteBracket_ExplainsWhyItHasNoResults_AndCannotExport()
    {
        var vm = new ExportViewModel(Bracket(TournamentFormat.SingleElimination, 4, complete: false), null);

        Assert.False(vm.HasFinalResults);
        Assert.False(vm.ExportFinalResults);
        Assert.False(vm.CanExport);
        Assert.Contains("deciding match", vm.FinalResultsHint);
        Assert.NotNull(vm.DefaultFileName); // still names a file, in case another section is available
    }

    [Fact]
    public void ARoundRobin_OffersBothFinalResultsAndStandings()
    {
        var vm = new ExportViewModel(RoundRobin(), null);

        Assert.True(vm.HasFinalResults);
        Assert.True(vm.HasStandings);
        Assert.True(vm.CanExport);
        Assert.Equal("Standings", vm.StandingsTable!.Title);
    }

    [Fact]
    public void ARingGame_OffersStandingsOnly()
    {
        var vm = new ExportViewModel(RingGame(), null);

        Assert.False(vm.HasFinalResults);
        Assert.False(vm.ExportFinalResults);
        Assert.True(vm.HasStandings);
        Assert.True(vm.ExportStandings);
        Assert.True(vm.CanExport);
    }

    [Fact]
    public async Task TheRoundSheet_IsOffered_WithItsOwnNumberOfMatches()
    {
        var sheet = await SheetForBracketAsync();
        Assert.NotNull(sheet);

        var vm = new ExportViewModel(Bracket(TournamentFormat.SingleElimination, 4, complete: true), sheet);

        Assert.True(vm.HasRoundSheet);
        Assert.True(vm.ExportRoundSheet);
        var table = vm.RoundSheetTable!;
        Assert.Equal("Round table sheet - Semifinals", table.Title);
        Assert.Equal(new[] { "Match", "Players", "Table", "State" }, table.Headers);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("M1", table.Rows[0][0]);
        Assert.Equal("To play", table.Rows[0][3]);
    }

    [Fact]
    public void WithoutASheet_TheSheetSectionIsDisabled()
    {
        var vm = new ExportViewModel(Bracket(TournamentFormat.SingleElimination, 4, complete: true), null);

        Assert.False(vm.HasRoundSheet);
        Assert.False(vm.ExportRoundSheet);
        Assert.Contains("round left to play", vm.RoundSheetHint);
    }

    [Fact]
    public void APaidPlace_IsOfferedOnThePayoutsSheet_AndWrittenWithTheDayItWasPaid()
    {
        var tournament = RoundRobin();
        tournament.EntryFee = 10m;
        tournament.PrizePlaces.Add(new TournamentPrizePlace
        {
            TournamentId = tournament.Id,
            Place = 1,
            Percentage = 100m
        });
        var winner = tournament.Entrants.First(e => e.DisplayName == "Ann P");
        winner.PrizePaid = 20m;
        winner.PrizePaidAtUtc = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc);

        var vm = new ExportViewModel(tournament, null);

        Assert.True(vm.HasPayouts);
        Assert.True(vm.ExportPayouts);
        Assert.Empty(vm.PayoutsHint);
        Assert.Equal("Payouts", vm.PayoutsTable!.Title);
        Assert.Equal(new[] { "Place", "Entrant", "Prize ($)", "Paid ($)", "Paid on" }, vm.PayoutsTable.Headers);
        Assert.Single(vm.PayoutsTable.Rows);
        Assert.Equal("1", vm.PayoutsTable.Rows[0][0]);
        Assert.Equal("20", vm.PayoutsTable.Rows[0][2]);

        vm.SelectedFormat = ExportFormat.Csv;
        var written = vm.Export(Path.Combine(_exportDir, "money.csv"));
        var payouts = written.Single(file => file.EndsWith("-payouts.csv"));

        var csv = File.ReadAllText(payouts);
        Assert.StartsWith("Place,Entrant,Prize ($),Paid ($),Paid on\r\n", csv);
        Assert.Contains("1,Ann P,20,20,", csv);
    }

    [Fact]
    public void WithoutAPrize_ThePayoutsSectionIsGreyedOut_AndSaysWhy()
    {
        var vm = new ExportViewModel(RoundRobin(), null);

        Assert.False(vm.HasPayouts);
        Assert.False(vm.ExportPayouts);
        Assert.Contains("prize to pay", vm.PayoutsHint);
        Assert.True(vm.CanExport); // Final results and standings are still there
    }

    // ---- names -------------------------------------------------------------------

    [Fact]
    public void TheDefaultFileName_UsesTheEventDate_AndFollowsTheChosenFormat()
    {
        var tournament = Bracket(TournamentFormat.SingleElimination, 4, complete: true);
        var vm = new ExportViewModel(tournament, null);

        Assert.Equal("Forfeit check 2026-12-08.html", vm.DefaultFileName);

        vm.SelectedFormat = ExportFormat.Csv;

        Assert.Equal("Forfeit check 2026-12-08.csv", vm.DefaultFileName);
        Assert.False(vm.ShowOpenAfterExport); // several files, so there is no single one to open
    }

    // ---- writing -----------------------------------------------------------------

    [Fact]
    public void AHtmlExport_WritesOnePage_WithEveryTickedSection()
    {
        var vm = new ExportViewModel(RoundRobin(), null);
        var path = Path.Combine(_exportDir, "rr night.html");

        var written = vm.Export(path);

        Assert.Equal(new[] { path }, written);
        var html = File.ReadAllText(path);
        Assert.Contains("<title>RR night</title>", html);
        Assert.Contains("<h2>Final results</h2>", html);
        Assert.Contains("<h2>Standings</h2>", html);
        Assert.Contains("Exported", vm.StatusMessage);
    }

    [Fact]
    public void ACsvExport_WritesOneFilePerSection_BesideTheChosenName()
    {
        var vm = new ExportViewModel(RoundRobin(), null);
        vm.SelectedFormat = ExportFormat.Csv;

        var written = vm.Export(Path.Combine(_exportDir, "rr night.csv"));

        Assert.Equal(2, written.Count);
        Assert.Equal(
            new[] { Path.Combine(_exportDir, "rr night-final-results.csv"), Path.Combine(_exportDir, "rr night-standings.csv") },
            written);
        Assert.All(written, file => Assert.True(File.Exists(file)));
        Assert.StartsWith("Place,Entrant", File.ReadAllText(written[1]));
        Assert.Contains("Ann P", File.ReadAllText(written[1]));
    }

    [Fact]
    public void UntickingASection_LeavesItOutOfThePage()
    {
        var vm = new ExportViewModel(RoundRobin(), null);
        vm.ExportFinalResults = false;
        var path = Path.Combine(_exportDir, "only-standings.html");

        vm.Export(path);

        var html = File.ReadAllText(path);
        Assert.DoesNotContain("Final results", html);
        Assert.Contains("Standings", html);
    }

    [Fact]
    public void WithNothingTicked_NothingIsWritten_AndTheDialogSaysWhy()
    {
        var vm = new ExportViewModel(RoundRobin(), null);
        vm.ExportFinalResults = false;
        vm.ExportStandings = false;
        var path = Path.Combine(_exportDir, "nothing.html");

        Assert.False(vm.CanExport);
        var written = vm.Export(path);

        Assert.Empty(written);
        Assert.False(File.Exists(path));
        Assert.Contains("Tick at least one section", vm.StatusMessage);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            if (File.Exists(file))
            {
                try { File.Delete(file); } catch { }
            }
        }

        if (Directory.Exists(_exportDir))
        {
            try { Directory.Delete(_exportDir, recursive: true); } catch { }
        }
    }
}
