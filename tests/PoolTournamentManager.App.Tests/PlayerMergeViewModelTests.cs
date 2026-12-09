using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.Services;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Merge players window's state and what the Players tab does with it: the summary names both
/// rows and says results do not change, the button stays off until two different rows are picked,
/// and the merge moves the entry, re-reads the roster and reports it in the status line.
/// </summary>
public class PlayerMergeViewModelTests : IDisposable
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"ptm-mergeview-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public PlayerMergeViewModelTests()
    {
        using var ctx = NewContext();
        ctx.Database.Migrate();
    }

    private static MainWindowViewModel NewViewModel(PoolTournamentDbContext ctx)
    {
        var playerRepo = new PlayerRepository(ctx);
        var teamRepo = new TeamRepository(ctx);
        var tournamentRepo = new TournamentRepository(ctx);
        var state = new TournamentStateService(tournamentRepo);
        var tournament = new TournamentViewModel(
            tournamentRepo, playerRepo, teamRepo,
            new BracketGenerationService(), new RoundRobinSchedulingService(),
            new RingGameService(), new ChipGameService(), state);
        return new MainWindowViewModel(playerRepo, teamRepo, tournamentRepo, tournament, new ThemeService());
    }

    [Fact]
    public void Summary_NamesBothRows_AndSaysResultsStay()
    {
        var keep = new Player { FirstName = "John", LastName = "Smith" };
        var duplicate = new Player { FirstName = "Jon", LastName = "Smith" };
        var viewModel = new PlayerMergeViewModel(new[] { keep, duplicate }, duplicate);

        viewModel.KeepPlayer = keep;

        Assert.True(viewModel.CanMerge);
        Assert.Equal(duplicate, viewModel.DuplicatePlayer);
        Assert.Contains("\"Jon Smith\"", viewModel.Summary);
        Assert.Contains("\"John Smith\"", viewModel.Summary);
        Assert.Contains("stay as they are", viewModel.Summary);
    }

    [Fact]
    public void CanMerge_IsOffUntilTwoDifferentRowsArePicked()
    {
        var keep = new Player { FirstName = "John", LastName = "Smith" };
        var duplicate = new Player { FirstName = "Jon", LastName = "Smith" };
        var viewModel = new PlayerMergeViewModel(new[] { keep, duplicate });

        Assert.False(viewModel.CanMerge);
        Assert.Equal("Pick the row to keep and the row to merge away.", viewModel.Summary);

        viewModel.KeepPlayer = keep;
        viewModel.DuplicatePlayer = keep;
        Assert.False(viewModel.CanMerge);
        Assert.Equal("Pick two different rows.", viewModel.Summary);

        viewModel.DuplicatePlayer = duplicate;
        Assert.True(viewModel.CanMerge);
    }

    [Fact]
    public async Task MergePlayers_MovesTheEntry_AndSaysSoInTheStatusLine()
    {
        using var ctx = NewContext();
        var viewModel = NewViewModel(ctx);
        var repository = new PlayerRepository(ctx);
        var keep = new Player { FirstName = "John", LastName = "Smith" };
        var duplicate = new Player { FirstName = "Jon", LastName = "Smith" };
        await repository.AddAsync(keep);
        await repository.AddAsync(duplicate);

        var tournament = new Tournament { Name = "Cup", Format = TournamentFormat.RoundRobin };
        ctx.Tournaments.Add(tournament);
        ctx.TournamentEntrants.Add(new TournamentEntrant
        {
            TournamentId = tournament.Id,
            PlayerId = duplicate.Id,
        });
        await ctx.SaveChangesAsync();
        await viewModel.LoadPlayersAsync();

        await viewModel.MergePlayersAsync(keep, duplicate);

        Assert.Single(viewModel.Players);
        Assert.Equal(keep.Id, viewModel.Players[0].Id);
        Assert.Equal(keep.Id, viewModel.SelectedPlayer?.Id);
        Assert.Contains("Moved 1 tournament entry to John Smith.", viewModel.StatusMessage);
        Assert.Contains("is deleted", viewModel.StatusMessage);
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
    }
}
