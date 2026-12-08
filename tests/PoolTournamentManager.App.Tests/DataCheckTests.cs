using Microsoft.EntityFrameworkCore;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Data check window's view model against a real SQLite database: it finds a leftover from the old
/// table rules, the repair saves to the database, the rescan comes back clean, a locked tournament is
/// skipped with a note, and a database that cannot be read is reported rather than thrown.
/// </summary>
public class DataCheckTests : IDisposable
{
    private static readonly DateTime Start = new(2026, 12, 8, 18, 0, 0, DateTimeKind.Utc);

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ptm-datacheck-{Guid.NewGuid():N}.db");

    private PoolTournamentDbContext NewContext() =>
        new(new DbContextOptionsBuilder<PoolTournamentDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public DataCheckTests()
    {
        using var context = NewContext();
        context.Database.Migrate();
    }

    private Guid SeedDoubleBookedTable(bool locked = false)
    {
        var tournament = new Tournament
        {
            Name = "Old night",
            Format = TournamentFormat.RoundRobin,
            Status = TournamentStatus.InProgress,
        };
        tournament.Tables.Add(new Table { TournamentId = tournament.Id, Label = "Table 1" });
        var table = tournament.Tables[0];

        // Real entrant rows, because a match's two sides are foreign keys into this tournament.
        for (var i = 0; i < 4; i++)
        {
            tournament.Entrants.Add(new TournamentEntrant { TournamentId = tournament.Id, SeedNumber = i + 1 });
        }

        var earlier = new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = tournament.Entrants[0].Id,
            Player2EntrantId = tournament.Entrants[1].Id,
            Status = MatchStatus.InProgress,
            TableId = table.Id,
            StartedAtUtc = Start,
        };
        var later = new Match
        {
            TournamentId = tournament.Id,
            Player1EntrantId = tournament.Entrants[2].Id,
            Player2EntrantId = tournament.Entrants[3].Id,
            Status = MatchStatus.InProgress,
            TableId = table.Id,
            StartedAtUtc = Start.AddMinutes(5),
        };
        tournament.Matches.AddRange(new[] { earlier, later });

        if (locked)
        {
            tournament.IsLocked = true;
            tournament.LockedAtUtc = Start;
        }

        using var context = NewContext();
        context.Tournaments.Add(tournament);
        context.SaveChanges();
        return tournament.Id;
    }

    [Fact]
    public async Task ATableHeldTwice_IsFound_AndTheRepairSaves()
    {
        var tournamentId = SeedDoubleBookedTable();

        var viewModel = new DataCheckViewModel(_dbPath);
        await viewModel.CheckAsync();

        var row = Assert.Single(viewModel.Issues);
        Assert.Equal("Old night", row.TournamentName);
        Assert.Equal("Table double-booked", row.KindLabel);
        Assert.True(viewModel.CanRepair);
        Assert.Equal("1 problem in 1 tournament.", viewModel.Summary);

        await viewModel.RepairAllAsync();

        Assert.Contains("Repaired 1 problem.", viewModel.StatusMessage);
        Assert.Empty(viewModel.Issues);
        Assert.Equal("No problems found.", viewModel.Summary);

        using var context = NewContext();
        var tournament = context.Tournaments.Include(t => t.Matches).Single(t => t.Id == tournamentId);
        var onTable = tournament.Matches.Where(match => match.TableId is not null).ToList();
        var kept = Assert.Single(onTable);
        Assert.Equal(Start, kept.StartedAtUtc);
        Assert.Equal(TournamentStatus.InProgress, tournament.Status);
    }

    [Fact]
    public async Task ALockedTournament_IsSkipped_WithANote()
    {
        SeedDoubleBookedTable(locked: true);

        var viewModel = new DataCheckViewModel(_dbPath);
        await viewModel.CheckAsync();

        Assert.Empty(viewModel.Issues);
        Assert.Equal("No problems found.", viewModel.Summary);
        Assert.Contains("locked tournament", viewModel.StatusMessage);
    }

    [Fact]
    public async Task ADatabaseThatCannotBeRead_IsReported_NotThrown()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"ptm-datacheck-missing-{Guid.NewGuid():N}.db");
        var viewModel = new DataCheckViewModel(missing);

        await viewModel.CheckAsync();

        Assert.Equal("The check could not be finished.", viewModel.Summary);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.StatusMessage));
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
