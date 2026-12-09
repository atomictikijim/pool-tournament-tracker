using Microsoft.Data.Sqlite;
using PoolTournamentManager.App.ViewModels;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The Backups window's view model against a real temp folder: a manual backup shows up in the
/// list, and restoring puts the chosen copy back while keeping a safety copy of the replaced data.
/// </summary>
public class BackupsViewModelTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), $"ptm-backupsvm-{Guid.NewGuid():N}");

    private string DatabasePath => Path.Combine(_directory, "tournaments.db");

    public BackupsViewModelTests()
    {
        Directory.CreateDirectory(_directory);
    }

    private void CreateDatabase(params string[] tournamentNames)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Pooling = false,
        }.ToString());
        connection.Open();
        using (var create = connection.CreateCommand())
        {
            create.CommandText = "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY, Name TEXT NOT NULL);";
            create.ExecuteNonQuery();
        }

        foreach (var name in tournamentNames)
        {
            using var insert = connection.CreateCommand();
            insert.CommandText = "INSERT INTO Tournaments (Id, Name) VALUES ($id, $name);";
            insert.Parameters.AddWithValue("$id", Guid.NewGuid().ToString());
            insert.Parameters.AddWithValue("$name", name);
            insert.ExecuteNonQuery();
        }
    }

    private long TournamentCount()
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Tournaments;";
        return Convert.ToInt64(command.ExecuteScalar());
    }

    [Fact]
    public void Refresh_WithNoBackups_SaysTheyHappenAutomatically()
    {
        var viewModel = new BackupsViewModel(new DatabaseBackupService(DatabasePath));

        Assert.Empty(viewModel.Backups);
        Assert.Null(viewModel.SelectedBackup);
        Assert.False(viewModel.HasSelection);
        Assert.Contains("automatically", viewModel.StatusMessage);
    }

    [Fact]
    public void BackupNow_CreatesACopyAndSelectsIt()
    {
        CreateDatabase("Wednesday 8-ball");
        var viewModel = new BackupsViewModel(new DatabaseBackupService(DatabasePath));

        viewModel.BackupNowCommand.Execute(null);

        var backup = Assert.Single(viewModel.Backups);
        Assert.Same(backup, viewModel.SelectedBackup);
        Assert.True(viewModel.HasSelection);
        Assert.True(File.Exists(backup.Path));
        Assert.Contains("Backed up", viewModel.StatusMessage);
    }

    [Fact]
    public void RestoreSelected_PutsTheChosenCopyBackAndKeepsTheReplacedData()
    {
        CreateDatabase("Before");
        var service = new DatabaseBackupService(DatabasePath);
        service.CreateBackup(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));

        using (var connection = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            connection.Open();
            using var insert = connection.CreateCommand();
            insert.CommandText = "INSERT INTO Tournaments (Id, Name) VALUES ('later', 'After');";
            insert.ExecuteNonQuery();
        }

        var viewModel = new BackupsViewModel(service);
        viewModel.SelectedBackup = Assert.Single(viewModel.Backups);

        viewModel.RestoreSelected();

        Assert.Equal(1, TournamentCount());          // back to the backed-up state
        Assert.Equal(2, viewModel.Backups.Count);    // the safety copy of "After" is kept
        Assert.Contains("Restored", viewModel.StatusMessage);
    }

    [Fact]
    public void TestSelected_ReportsTheCountsInTheChosenCopy()
    {
        CreateDatabase("Wednesday 8-ball", "Thursday 9-ball");
        var viewModel = new BackupsViewModel(new DatabaseBackupService(DatabasePath));
        viewModel.BackupNowCommand.Execute(null);

        Assert.True(viewModel.TestSelectedCommand.CanExecute(null));
        viewModel.TestSelectedCommand.Execute(null);

        Assert.Contains("readable", viewModel.StatusMessage);
        Assert.Contains("2 tournaments", viewModel.StatusMessage);
    }

    [Fact]
    public void TestSelected_OnADamagedCopy_SaysSoAndKeepsTheData()
    {
        CreateDatabase("Wednesday 8-ball");
        var service = new DatabaseBackupService(DatabasePath);
        var backup = service.CreateBackup(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        File.WriteAllText(backup!.Path, "not a database");

        var viewModel = new BackupsViewModel(service);
        viewModel.SelectedBackup = Assert.Single(viewModel.Backups);

        viewModel.TestSelectedCommand.Execute(null);

        Assert.Contains("could not be read", viewModel.StatusMessage);
        Assert.Single(viewModel.Backups);
        Assert.Equal(1, TournamentCount());
    }

    [Fact]
    public void TestSelected_WithNoBackup_IsNotAvailable()
    {
        var viewModel = new BackupsViewModel(new DatabaseBackupService(DatabasePath));

        Assert.False(viewModel.TestSelectedCommand.CanExecute(null));
    }

    [Fact]
    public void CopySelectedTo_WritesTheCopyAndSaysWhereItWent()
    {
        CreateDatabase("Wednesday 8-ball");
        var viewModel = new BackupsViewModel(new DatabaseBackupService(DatabasePath));
        viewModel.BackupNowCommand.Execute(null);

        var stick = Path.Combine(_directory, "stick");
        Directory.CreateDirectory(stick);
        viewModel.CopySelectedTo(stick);

        Assert.Single(Directory.GetFiles(stick, "*.db"));
        Assert.Contains("Saved a copy to", viewModel.StatusMessage);
        Assert.Contains(stick, viewModel.StatusMessage);
        Assert.Contains("readable", viewModel.StatusMessage);
        // Both folders are on this test machine's one drive, so the warning must be there.
        Assert.Contains("same drive", viewModel.StatusMessage);
    }

    [Fact]
    public void CopySelectedTo_OnAMissingFolder_SaysSoAndKeepsTheData()
    {
        CreateDatabase("Wednesday 8-ball");
        var viewModel = new BackupsViewModel(new DatabaseBackupService(DatabasePath));
        viewModel.BackupNowCommand.Execute(null);

        viewModel.CopySelectedTo(Path.Combine(_directory, "no-drive"));

        Assert.Contains("could not be saved", viewModel.StatusMessage);
        Assert.Contains("drive is connected", viewModel.StatusMessage);
        Assert.Single(viewModel.Backups);
        Assert.Equal(1, TournamentCount());
    }

    [Fact]
    public void CopySelectedTo_WithNoBackup_DoesNothing()
    {
        var viewModel = new BackupsViewModel(new DatabaseBackupService(DatabasePath));

        viewModel.CopySelectedTo(_directory);

        // No selection, so the "no backups yet" line is left alone and nothing is written.
        Assert.Contains("No backups yet", viewModel.StatusMessage);
        Assert.Empty(Directory.GetFiles(_directory, "*.db"));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
