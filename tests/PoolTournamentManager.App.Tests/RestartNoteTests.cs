using System.IO;
using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The banner a start shows when the last run was cut short: the view model reads the marker and the
/// saved tournaments, fills the note, and keeps quiet on a normal start.
/// </summary>
public class RestartNoteTests : IDisposable
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"ptm-restart-{Guid.NewGuid():N}.db");

    private readonly string _markerPath =
        Path.Combine(Path.GetTempPath(), $"ptm-restart-{Guid.NewGuid():N}.session");

    private PoolTournamentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public RestartNoteTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private MainWindowViewModel NewViewModel(PoolTournamentDbContext ctx) =>
        NewViewModel(ctx, new SessionMarker(_markerPath));

    private static MainWindowViewModel NewViewModel(PoolTournamentDbContext ctx, SessionMarker marker)
    {
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var tournamentRepo = new TournamentRepository(ctx);
        var tournament = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(),
            new TournamentStateService(tournamentRepo));
        return new MainWindowViewModel(
            playerRepo, teamRepo, tournamentRepo, tournament, new ThemeService(),
            updateCheck: null, sessionMarker: marker);
    }

    /// <summary>A running event with one match on a table, scores on the board.</summary>
    private static Tournament NewRunningTournament(PoolTournamentDbContext ctx)
    {
        var tournament = new Tournament
        {
            Name = "Cup",
            Format = TournamentFormat.RoundRobin,
            Status = TournamentStatus.InProgress,
            EntryFee = 10m
        };
        for (var i = 1; i <= 2; i++)
        {
            tournament.Entrants.Add(new TournamentEntrant
            {
                TournamentId = tournament.Id,
                SeedNumber = i,
                Player = new Player { FirstName = "Player", LastName = i.ToString() }
            });
        }

        var table = new Table { Label = "Table 2" };
        tournament.Tables.Add(table);
        tournament.Matches.Add(new Match
        {
            TournamentId = tournament.Id,
            RoundNumber = 1,
            Player1EntrantId = tournament.Entrants[0].Id,
            Player2EntrantId = tournament.Entrants[1].Id,
            Player1Score = 3,
            Player2Score = 1,
            Status = MatchStatus.InProgress,
            TableId = table.Id,
            StartedAtUtc = DateTime.UtcNow.AddMinutes(-20)
        });
        ctx.Tournaments.Add(tournament);
        return tournament;
    }

    [Fact]
    public async Task ACutShortRun_ShowsWhatWasInPlay_AndDismissingHidesIt()
    {
        using var ctx = NewContext();
        NewRunningTournament(ctx);
        await ctx.SaveChangesAsync();

        // The last run wrote its marker and never reached a clean exit.
        var started = DateTime.UtcNow.AddHours(-2);
        new SessionMarker(_markerPath).Begin(started);

        var viewModel = NewViewModel(ctx);
        await viewModel.LoadRestartNoteAsync();

        Assert.True(viewModel.HasRestartNote);
        Assert.Contains("did not shut down", viewModel.RestartHeadline);
        var line = Assert.Single(viewModel.RestartInPlayLines);
        Assert.Contains("Player 1 3 - 1 Player 2 on Table 2", line);
        Assert.Contains("round 1", line);
        Assert.Contains("Look at each score", viewModel.RestartCheckText);

        viewModel.DismissRestartNote();

        Assert.False(viewModel.HasRestartNote);
        Assert.Null(viewModel.RestartHeadline);
        Assert.Empty(viewModel.RestartInPlayLines);
    }

    [Fact]
    public async Task ANormalStart_ShowsNoNote_ButLeavesItsMarkerForThisRun()
    {
        using var ctx = NewContext();
        NewRunningTournament(ctx);
        await ctx.SaveChangesAsync();

        var viewModel = NewViewModel(ctx);
        await viewModel.LoadRestartNoteAsync();

        Assert.False(viewModel.HasRestartNote);
        Assert.Empty(viewModel.RestartInPlayLines);
        // This run is now the one a crash would point back to.
        Assert.True(File.Exists(_markerPath));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm", _markerPath })
        {
            if (File.Exists(file))
            {
                try { File.Delete(file); } catch { }
            }
        }
    }
}
