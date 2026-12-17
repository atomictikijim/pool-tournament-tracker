using Microsoft.Data.Sqlite;
using PoolTournamentManager.Data.Persistence;

namespace PoolTournamentManager.Data.Tests;

/// <summary>
/// Covers the safety net around the database: timestamped copies made with SQLite's online backup
/// API (so WAL content is included), pruning, and a restore that validates the file and keeps the
/// replaced data recoverable.
/// </summary>
public class DatabaseBackupTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), $"ptm-backup-{Guid.NewGuid():N}");

    private string DatabasePath => Path.Combine(_directory, "tournaments.db");

    public DatabaseBackupTests()
    {
        Directory.CreateDirectory(_directory);
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static long Scalar(string databasePath, string sql, SqliteOpenMode mode = SqliteOpenMode.ReadOnly)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = mode,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }

    [Fact]
    public void CreateBackup_WhenNoDatabaseExists_ReturnsNullAndWritesNothing()
    {
        var service = new DatabaseBackupService(DatabasePath);

        var backup = service.CreateBackup();

        Assert.Null(backup);
        Assert.False(Directory.Exists(service.BackupDirectory));
    }

    [Fact]
    public void CreateBackup_IncludesCommittedRowsStillSittingInTheWalFile()
    {
        // A connection left open in WAL mode keeps the newest row in the -wal sidecar, which is the
        // case a plain File.Copy would silently miss.
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "PRAGMA journal_mode=WAL;");
            Execute(live, "CREATE TABLE WalProbe (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);");
            Execute(live, "INSERT INTO WalProbe (Name) VALUES ('uncheckpointed');");

            Assert.True(File.Exists(DatabasePath + "-wal"));

            var service = new DatabaseBackupService(DatabasePath);
            var backup = service.CreateBackup(new DateTime(2026, 12, 2, 15, 30, 45, DateTimeKind.Utc));

            Assert.NotNull(backup);
            Assert.Equal("tournaments-20261202-153045.db", backup!.FileName);
            Assert.Equal(1, Scalar(backup.Path, "SELECT COUNT(*) FROM WalProbe;"));
        }
    }

    [Fact]
    public void CreateBackup_KeepsTheConfiguredNumberOfCopiesAndPrunesTheOldest()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Probe (Id INTEGER PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath, keepCount: 3);
        var times = new[]
        {
            new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 2, 10, 1, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 2, 10, 2, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 2, 10, 3, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 2, 10, 4, 0, DateTimeKind.Utc),
        };
        foreach (var time in times)
        {
            service.CreateBackup(time);
        }

        var remaining = service.ListBackups();

        Assert.Equal(3, remaining.Count);
        Assert.Equal(
            new[] { "tournaments-20261202-100400.db", "tournaments-20261202-100300.db", "tournaments-20261202-100200.db" },
            remaining.Select(b => b.FileName));
    }

    [Fact]
    public void CreateBackup_KeepsARepairCopyUntilTheAppCloses()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Probe (Id INTEGER PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath, keepCount: 3);
        var repair = service.CreateBackup(
            new DateTime(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc), keepUntilAppCloses: true);
        Assert.NotNull(repair);

        for (var minute = 1; minute <= 4; minute++)
        {
            service.CreateBackup(new DateTime(2026, 12, 2, 10, minute, 0, DateTimeKind.Utc));
        }

        // Four newer copies than the limit exist, so ordinary pruning would have deleted it.
        Assert.True(File.Exists(repair!.Path));
        Assert.True(DatabaseBackupService.IsKeptForSession(repair.Path));
        Assert.Equal(3, service.ListBackups().Count(b => !DatabaseBackupService.IsKeptForSession(b.Path)));

        // Closing the app drops the list that protected it, so the next clean-up can take it.
        DatabaseBackupService.ForgetSessionCopies();
        service.CreateBackup(new DateTime(2026, 12, 2, 10, 5, 0, DateTimeKind.Utc));

        Assert.False(File.Exists(repair.Path));
    }

    [Fact]
    public void ListBackups_ReturnsNewestFirst()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Probe (Id INTEGER PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath);
        service.CreateBackup(new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc));
        service.CreateBackup(new DateTime(2026, 12, 2, 11, 0, 0, DateTimeKind.Utc));

        var backups = service.ListBackups();

        Assert.Equal(2, backups.Count);
        Assert.Equal("tournaments-20261202-110000.db", backups[0].FileName);
        Assert.Equal("tournaments-20261202-090000.db", backups[1].FileName);
    }

    [Fact]
    public void Restore_ReplacesTheLiveDatabaseAndKeepsASafetyCopyOfTheReplacedData()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY, Name TEXT NOT NULL);");
            Execute(live, "INSERT INTO Tournaments (Id, Name) VALUES ('a', 'Before');");
        }

        var service = new DatabaseBackupService(DatabasePath);
        var backup = service.CreateBackup(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        Assert.NotNull(backup);

        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "INSERT INTO Tournaments (Id, Name) VALUES ('b', 'After');");
        }

        service.Restore(backup!.Path);

        Assert.Equal(1, Scalar(DatabasePath, "SELECT COUNT(*) FROM Tournaments;"));
        Assert.Equal(1, Scalar(DatabasePath, "SELECT COUNT(*) FROM Tournaments WHERE Name = 'Before';"));
        // The state that was replaced is recoverable, not lost.
        Assert.Equal(2, service.ListBackups().Count);
    }

    [Fact]
    public void Restore_RejectsAFileThatIsNotOneOfOurBackups()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY);");
        }

        var foreign = Path.Combine(_directory, "not-ours.db");
        using (var connection = new SqliteConnection($"Data Source={foreign}"))
        {
            connection.Open();
            Execute(connection, "CREATE TABLE SomethingElse (Id INTEGER PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath);

        var error = Assert.Throws<InvalidOperationException>(() => service.Restore(foreign));
        Assert.Contains("Pool Tournament Manager backup", error.Message);
    }

    [Fact]
    public void Restore_RejectsGarbageInsteadOfCopyingItOverTheDatabase()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY);");
        }

        var junk = Path.Combine(_directory, "junk.db");
        File.WriteAllText(junk, "this is not a database");

        var service = new DatabaseBackupService(DatabasePath);

        Assert.Throws<InvalidOperationException>(() => service.Restore(junk));
        Assert.Equal(0, Scalar(DatabasePath, "SELECT COUNT(*) FROM Tournaments;"));
    }

    [Fact]
    public void TestBackup_CountsTheRowsInTheCopy()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY, Name TEXT NOT NULL);");
            Execute(live, "CREATE TABLE Players (Id TEXT PRIMARY KEY, Name TEXT NOT NULL);");
            Execute(live, "CREATE TABLE Teams (Id TEXT PRIMARY KEY, Name TEXT NOT NULL);");
            Execute(live, "CREATE TABLE Matches (Id TEXT PRIMARY KEY);");
            Execute(live, "INSERT INTO Tournaments (Id, Name) VALUES ('t1', 'Thursday'), ('t2', 'Friday');");
            Execute(live, "INSERT INTO Players (Id, Name) VALUES ('p1', 'Ann'), ('p2', 'Dan'), ('p3', 'Eve');");
            Execute(live, "INSERT INTO Teams (Id, Name) VALUES ('m1', 'Rack Pack');");
            Execute(live, "INSERT INTO Matches (Id) VALUES ('x1'), ('x2'), ('x3'), ('x4');");
        }

        var service = new DatabaseBackupService(DatabasePath);
        var backup = service.CreateBackup(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        Assert.NotNull(backup);

        var result = service.TestBackup(backup!.Path);

        Assert.Equal(2, result.Tournaments);
        Assert.Equal(3, result.Players);
        Assert.Equal(1, result.Teams);
        Assert.Equal(4, result.Matches);
        Assert.Equal("This copy is readable: 2 tournaments, 3 players, 1 team, 4 matches.", result.Summary);
    }

    [Fact]
    public void TestBackup_CountsATableTheCopyPredatesAsNone()
    {
        // Teams arrived after the first release, so an old copy must still test clean.
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY, Name TEXT NOT NULL);");
            Execute(live, "INSERT INTO Tournaments (Id, Name) VALUES ('t1', 'Thursday');");
        }

        var service = new DatabaseBackupService(DatabasePath);
        var backup = service.CreateBackup(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));

        var result = service.TestBackup(backup!.Path);

        Assert.Equal(1, result.Tournaments);
        Assert.Equal(0, result.Teams);
        Assert.Equal(0, result.Matches);
    }

    [Fact]
    public void TestBackup_RejectsGarbageAndLeavesTheLiveDatabaseAlone()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY);");
        }

        var junk = Path.Combine(_directory, "junk.db");
        File.WriteAllText(junk, "this is not a database");

        var service = new DatabaseBackupService(DatabasePath);

        var error = Assert.Throws<InvalidOperationException>(() => service.TestBackup(junk));
        Assert.Contains("readable database backup", error.Message);
        Assert.Equal(0, Scalar(DatabasePath, "SELECT COUNT(*) FROM Tournaments;"));
    }

    [Fact]
    public void TestBackup_RejectsAFileThatIsNotOneOfOurBackups()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY);");
        }

        var foreign = Path.Combine(_directory, "not-ours.db");
        using (var connection = new SqliteConnection($"Data Source={foreign}"))
        {
            connection.Open();
            Execute(connection, "CREATE TABLE SomethingElse (Id INTEGER PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath);

        var error = Assert.Throws<InvalidOperationException>(() => service.TestBackup(foreign));
        Assert.Contains("Pool Tournament Manager backup", error.Message);
    }

    [Fact]
    public void TestBackup_RejectsAMissingFile()
    {
        var service = new DatabaseBackupService(DatabasePath);

        Assert.Throws<FileNotFoundException>(() => service.TestBackup(Path.Combine(_directory, "gone.db")));
    }

    [Fact]
    public void CopyBackupTo_WritesTheFileIntoAnotherFolderAndChecksIt()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY, Name TEXT NOT NULL);");
            Execute(live, "INSERT INTO Tournaments (Id, Name) VALUES ('t1', 'Thursday'), ('t2', 'Friday');");
        }

        var service = new DatabaseBackupService(DatabasePath);
        var backup = service.CreateBackup(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        var stick = Path.Combine(_directory, "stick");
        Directory.CreateDirectory(stick);

        var copy = service.CopyBackupTo(backup!.Path, stick);

        Assert.True(File.Exists(copy.Path));
        Assert.Equal(backup.FileName, Path.GetFileName(copy.Path));
        Assert.Equal(stick, Path.GetDirectoryName(copy.Path));
        Assert.Equal(2, copy.Tournaments);
        Assert.True(File.Exists(backup.Path));            // the original stays where it was
        Assert.Single(service.ListBackups());
    }

    [Fact]
    public void CopyBackupTo_NeverReplacesAFileAlreadyInThatFolder()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath);
        var backup = service.CreateBackup(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        var stick = Path.Combine(_directory, "stick");
        Directory.CreateDirectory(stick);

        var first = service.CopyBackupTo(backup!.Path, stick);
        var second = service.CopyBackupTo(backup.Path, stick);

        Assert.NotEqual(first.Path, second.Path);
        Assert.Equal("tournaments-20261202-120000-2.db", Path.GetFileName(second.Path));
        Assert.Equal(2, Directory.GetFiles(stick, "*.db").Length);
    }

    [Fact]
    public void CopyBackupTo_RejectsAFolderThatIsNotThere()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Tournaments (Id TEXT PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath);
        var backup = service.CreateBackup();

        var error = Assert.Throws<DirectoryNotFoundException>(
            () => service.CopyBackupTo(backup!.Path, Path.Combine(_directory, "no-drive")));
        Assert.Contains("drive is connected", error.Message);
    }

    [Fact]
    public void CopyBackupTo_RejectsAMissingSource()
    {
        var service = new DatabaseBackupService(DatabasePath);

        Assert.Throws<FileNotFoundException>(
            () => service.CopyBackupTo(Path.Combine(_directory, "gone.db"), _directory));
    }

    [Fact]
    public void CreatePreUpgradeBackup_NamesTheCopyForTheVersion_AndPruningNeverDeletesIt()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Probe (Id INTEGER PRIMARY KEY);");
            Execute(live, "INSERT INTO Probe (Id) VALUES (1);");
        }

        var service = new DatabaseBackupService(DatabasePath, keepCount: 3);
        var upgrade = service.CreatePreUpgradeBackup(
            "0.97", new DateTime(2026, 12, 17, 9, 30, 0, DateTimeKind.Utc));

        Assert.NotNull(upgrade);
        Assert.Equal("tournaments-20261217-093000-before-0.97.db", upgrade!.FileName);
        Assert.Equal(1, Scalar(upgrade.Path, "SELECT COUNT(*) FROM Probe;"));
        Assert.Equal(new DateTime(2026, 12, 17, 9, 30, 0, DateTimeKind.Utc), service.ListBackups()[0].CreatedUtc);

        // Four newer ordinary copies than the limit: pruning would have deleted the oldest by now.
        for (var minute = 1; minute <= 4; minute++)
        {
            service.CreateBackup(new DateTime(2026, 12, 17, 9, 30 + minute, 0, DateTimeKind.Utc));
        }

        var backups = service.ListBackups();
        Assert.True(File.Exists(upgrade.Path));
        Assert.Contains(backups, b => b.FileName == upgrade.FileName);
        Assert.Equal(3, backups.Count(b => !b.FileName.Contains("-before-")));
    }

    [Fact]
    public void CreatePreUpgradeBackup_WhenTheSameStampAndVersionExist_AddsASuffix()
    {
        using (var live = new SqliteConnection($"Data Source={DatabasePath}"))
        {
            live.Open();
            Execute(live, "CREATE TABLE Probe (Id INTEGER PRIMARY KEY);");
        }

        var service = new DatabaseBackupService(DatabasePath);
        var time = new DateTime(2026, 12, 17, 9, 30, 0, DateTimeKind.Utc);
        var first = service.CreatePreUpgradeBackup("0.97", time);
        var second = service.CreatePreUpgradeBackup("0.97", time);

        Assert.Equal("tournaments-20261217-093000-before-0.97.db", first!.FileName);
        Assert.Equal("tournaments-20261217-093000-before-0.97-2.db", second!.FileName);
    }

    [Fact]
    public void CreatePreUpgradeBackup_WhenNoDatabaseExists_ReturnsNullAndWritesNothing()
    {
        var service = new DatabaseBackupService(DatabasePath);

        var backup = service.CreatePreUpgradeBackup("0.97");

        Assert.Null(backup);
        Assert.False(Directory.Exists(service.BackupDirectory));
    }

    [Fact]
    public void CreatePreUpgradeBackup_RejectsAVersionWithPathCharacters()
    {
        var service = new DatabaseBackupService(DatabasePath);

        Assert.Throws<ArgumentException>(() => service.CreatePreUpgradeBackup("../0.97"));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        DatabaseBackupService.ForgetSessionCopies();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
