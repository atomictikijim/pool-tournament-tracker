using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PoolTournamentManager.Data.Persistence;

/// <summary>One timestamped copy of the database in the backups folder.</summary>
public sealed record DatabaseBackupFile(string Path, DateTime CreatedUtc, long SizeBytes)
{
    public string FileName => System.IO.Path.GetFileName(Path);

    public string CreatedDisplay => CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

    public string SizeDisplay => SizeBytes >= 1024 * 1024
        ? $"{SizeBytes / 1024d / 1024d:0.0} MB"
        : $"{Math.Max(1, SizeBytes / 1024)} KB";
}

/// <summary>
/// Protects the SQLite database with timestamped copies and restores one on demand. The app runs
/// this before migrations at startup (a bad migration is the failure that would otherwise destroy
/// the season's data) and the Backups window exposes the same service for manual backups/restores.
///
/// Copies are made with SQLite's online backup API rather than <see cref="System.IO.File.Copy(string,string)"/>:
/// in WAL mode committed pages can still live in the -wal file, so a file copy can produce a backup
/// that is missing the most recent results.
/// </summary>
public sealed class DatabaseBackupService
{
    /// <summary>
    /// How many copies are kept. The app takes one at startup and then every ten minutes while it is
    /// open (see App.xaml.cs), so twelve copies cover a couple of hours of play - enough to recover
    /// from a crash in the middle of a tournament rather than only from the moment it began. Each copy
    /// is a whole small database, so a dozen is still a handful of megabytes.
    /// </summary>
    public const int DefaultKeepCount = 12;

    private const string FilePrefix = "tournaments-";
    private const string FileSearchPattern = FilePrefix + "*.db";
    private const string PreUpgradeMarker = "-before-";

    /// <summary>
    /// Copies that the clean-up must leave alone for the rest of this run. A repair takes one because
    /// twelve newer copies (about two hours of play, with a copy every ten minutes) would otherwise
    /// delete the only file that can undo it. The list lives in memory, so it dies with the process
    /// and the copy is an ordinary backup again after the next start.
    /// </summary>
    private static readonly HashSet<string> SessionKeptPaths = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object SessionKeptLock = new();

    public DatabaseBackupService(string databasePath, int keepCount = DefaultKeepCount)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("A database path is required.", nameof(databasePath));
        }

        if (keepCount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(keepCount), "Keep at least one backup.");
        }

        DatabasePath = databasePath;
        KeepCount = keepCount;
    }

    public string DatabasePath { get; }

    /// <summary>How many copies are kept; older ones are pruned after each backup.</summary>
    public int KeepCount { get; }

    public string BackupDirectory =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DatabasePath))!, "backups");

    /// <summary>
    /// Copies the database into the backups folder and prunes old copies. Returns null when there is
    /// no database yet (a fresh install has nothing worth protecting, and inspecting it must not
    /// create an empty file). Set <paramref name="keepUntilAppCloses"/> for a copy that must not be
    /// pruned during this run, such as the one taken before a repair.
    /// </summary>
    public DatabaseBackupFile? CreateBackup(DateTime? nowUtc = null, bool keepUntilAppCloses = false)
    {
        if (!File.Exists(DatabasePath))
        {
            return null;
        }

        Directory.CreateDirectory(BackupDirectory);
        var createdUtc = nowUtc ?? DateTime.UtcNow;
        var path = NextFreePath(createdUtc);

        CopyDatabaseTo(path);

        if (keepUntilAppCloses)
        {
            KeepForSession(path);
        }

        Prune();
        return new DatabaseBackupFile(path, createdUtc, new FileInfo(path).Length);
    }

    /// <summary>
    /// Copies the database into the backups folder under a name that says which version is about to
    /// open it: <c>tournaments-&lt;stamp&gt;-before-&lt;version&gt;.db</c>. The app calls this before
    /// migrations when the recorded version differs from the running version (an upgrade or a
    /// downgrade), so the state from before the schema change stays restorable after any amount of
    /// later play: clean-up never deletes a copy whose name carries that marker. Returns null when
    /// there is no database yet.
    /// </summary>
    public DatabaseBackupFile? CreatePreUpgradeBackup(string version, DateTime? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            throw new ArgumentException("A version is required.", nameof(version));
        }

        var label = version.Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(label, @"^[0-9A-Za-z][0-9A-Za-z._-]*$"))
        {
            throw new ArgumentException($"Version '{version}' is not a plain version label.", nameof(version));
        }

        if (!File.Exists(DatabasePath))
        {
            return null;
        }

        Directory.CreateDirectory(BackupDirectory);
        var createdUtc = nowUtc ?? DateTime.UtcNow;
        var path = NextFreePreUpgradePath(createdUtc, label);
        CopyDatabaseTo(path);
        return new DatabaseBackupFile(path, createdUtc, new FileInfo(path).Length);
    }

    /// <summary>Existing backups, newest first.</summary>
    public IReadOnlyList<DatabaseBackupFile> ListBackups()
    {
        if (!Directory.Exists(BackupDirectory))
        {
            return Array.Empty<DatabaseBackupFile>();
        }

        // Order by the timestamp in the file name, not the filesystem mtime: several copies can be
        // written inside one second (startup backup plus a manual one), and mtime can't separate them.
        return Directory.EnumerateFiles(BackupDirectory, FileSearchPattern)
            .Select(p => new FileInfo(p))
            .Select(f => new DatabaseBackupFile(f.FullName, StampOf(f), f.Length))
            .OrderByDescending(b => b.CreatedUtc)
            .ThenByDescending(b => b.FileName, StringComparer.Ordinal)
            .ToList();
    }

    private static DateTime StampOf(FileInfo file)
    {
        var name = Path.GetFileNameWithoutExtension(file.Name);
        var stamp = name.Length >= FilePrefix.Length + 15
            ? name.Substring(FilePrefix.Length, 15)
            : null;
        return stamp is not null && DateTime.TryParseExact(
            stamp, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : file.LastWriteTimeUtc;
    }

    /// <summary>
    /// Replaces the live database with a backup. Refuses a file that isn't an intact copy of this
    /// app's database, and takes a safety backup of the current data first, so a mistaken restore
    /// can itself be undone. The caller must make sure nothing has the database open (in the app,
    /// that means exiting and reopening after the restore).
    /// </summary>
    public void Restore(string backupPath)
    {
        if (!File.Exists(backupPath))
        {
            throw new FileNotFoundException("That backup file no longer exists.", backupPath);
        }

        ValidateBackup(backupPath);
        CreateBackup(); // safety net for the data being replaced

        // The app's DbContext keeps pooled connections to the live file, and Windows won't replace a
        // file another handle has open. Clearing the pools releases those handles; the caller must
        // then restart the app, because the DbContext is looking at the old file contents.
        SqliteConnection.ClearAllPools();

        // A stale -wal/-shm belongs to the database being replaced; leaving it next to the restored
        // file would let SQLite replay pages from the old database into the new one.
        DeleteSidecarFiles(DatabasePath);
        File.Copy(backupPath, DatabasePath, overwrite: true);
    }

    /// <summary>
    /// Opens a backup read-only, runs the same integrity and "is this one of our backups" checks
    /// that a restore uses, and counts its rows. The live database is never opened, so testing a
    /// copy cannot change anything. Throws when the file is missing or cannot be read, so a bad
    /// copy is found now rather than at the moment it is needed.
    /// </summary>
    public BackupTestResult TestBackup(string backupPath)
    {
        if (!File.Exists(backupPath))
        {
            throw new FileNotFoundException("That backup file no longer exists.", backupPath);
        }

        ValidateBackup(backupPath);

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = backupPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        connection.Open();

        return new BackupTestResult(
            backupPath,
            CountRows(connection, "Tournaments"),
            CountRows(connection, "Players"),
            CountRows(connection, "Teams"),
            CountRows(connection, "Matches"));
    }

    /// <summary>
    /// Rows in one table of a backup. A table the copy predates counts as none: Teams arrived after
    /// the first release, so an old copy must still test clean instead of failing on a missing table.
    /// </summary>
    private static int CountRows(SqliteConnection connection, string table)
    {
        using var exists = connection.CreateCommand();
        exists.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";
        exists.Parameters.AddWithValue("$name", table);
        if (Convert.ToInt64(exists.ExecuteScalar()) == 0)
        {
            return 0;
        }

        using var count = connection.CreateCommand();
        count.CommandText = $"SELECT COUNT(*) FROM \"{table}\";";
        return Convert.ToInt32(count.ExecuteScalar());
    }

    /// <summary>
    /// Writes one backup as a file in another folder - a memory stick, a second drive, a folder the
    /// cloud app syncs - then checks the copy by opening it and counting its rows. A file of the same
    /// name in that folder is never replaced: the copy takes the next free name instead, so an older
    /// copy on the stick survives. A copy that fails its check is deleted rather than left behind as
    /// something that looks usable.
    /// </summary>
    public BackupTestResult CopyBackupTo(string backupPath, string destinationFolder)
    {
        if (!File.Exists(backupPath))
        {
            throw new FileNotFoundException("That backup file no longer exists.", backupPath);
        }

        if (!Directory.Exists(destinationFolder))
        {
            throw new DirectoryNotFoundException(
                "That folder is not there. Check that the drive is connected.");
        }

        var destination = NextFreeCopyPath(destinationFolder, Path.GetFileNameWithoutExtension(backupPath));
        File.Copy(backupPath, destination);

        try
        {
            return TestBackup(destination);
        }
        catch
        {
            TryDelete(destination);
            throw;
        }
    }

    /// <summary>The copy's name, or the next free one when that name is already taken in the folder.</summary>
    private static string NextFreeCopyPath(string folder, string nameWithoutExtension)
    {
        var candidate = Path.Combine(folder, nameWithoutExtension + ".db");
        for (var n = 2; File.Exists(candidate); n++)
        {
            candidate = Path.Combine(folder, $"{nameWithoutExtension}-{n}.db");
        }

        return candidate;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string ConnectionString(string path) => new SqliteConnectionStringBuilder
    {
        DataSource = path,
        Pooling = false,
    }.ToString();

    private static void ValidateBackup(string backupPath)
    {
        try
        {
            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = backupPath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString());
            connection.Open();

            using var integrity = connection.CreateCommand();
            integrity.CommandText = "PRAGMA integrity_check;";
            var result = integrity.ExecuteScalar() as string;
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"That backup failed its integrity check ({result}).");
            }

            // A well-formed but unrelated SQLite file must not be copied over the app's database.
            using var table = connection.CreateCommand();
            table.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Tournaments';";
            if (Convert.ToInt64(table.ExecuteScalar()) == 0)
            {
                throw new InvalidOperationException("That file isn't a Pool Tournament Manager backup.");
            }
        }
        catch (SqliteException ex)
        {
            throw new InvalidOperationException("That file isn't a readable database backup.", ex);
        }
    }

    private static void DeleteSidecarFiles(string databasePath)
    {
        foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
        {
            var sidecar = databasePath + suffix;
            if (File.Exists(sidecar))
            {
                File.Delete(sidecar);
            }
        }
    }

    // Pooling is off for these two connections: a pooled destination handle would keep the new
    // backup file locked after Dispose, so pruning (and a later restore) couldn't touch it.
    private void CopyDatabaseTo(string path)
    {
        using var source = new SqliteConnection(ConnectionString(DatabasePath));
        using var destination = new SqliteConnection(ConnectionString(path));
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
    }

    private string NextFreePath(DateTime createdUtc)
    {
        // UTC in the file name: it sorts correctly and doesn't shift with the machine's time zone.
        var stamp = createdUtc.ToString("yyyyMMdd-HHmmss");
        var candidate = Path.Combine(BackupDirectory, $"{FilePrefix}{stamp}.db");
        for (var n = 2; File.Exists(candidate); n++)
        {
            candidate = Path.Combine(BackupDirectory, $"{FilePrefix}{stamp}-{n}.db");
        }

        return candidate;
    }

    private string NextFreePreUpgradePath(DateTime createdUtc, string version)
    {
        var stamp = createdUtc.ToString("yyyyMMdd-HHmmss");
        var candidate = Path.Combine(BackupDirectory, $"{FilePrefix}{stamp}{PreUpgradeMarker}{version}.db");
        for (var n = 2; File.Exists(candidate); n++)
        {
            candidate = Path.Combine(BackupDirectory, $"{FilePrefix}{stamp}{PreUpgradeMarker}{version}-{n}.db");
        }

        return candidate;
    }

    /// <summary>True when this run's clean-up leaves the copy alone.</summary>
    public static bool IsKeptForSession(string path)
    {
        lock (SessionKeptLock)
        {
            return SessionKeptPaths.Contains(Path.GetFullPath(path));
        }
    }

    /// <summary>
    /// Ends the protection early. The app never calls this - closing it drops the list - so this is
    /// for tests that check what the next start does with a copy a repair took.
    /// </summary>
    public static void ForgetSessionCopies()
    {
        lock (SessionKeptLock)
        {
            SessionKeptPaths.Clear();
        }
    }

    private static void KeepForSession(string path)
    {
        lock (SessionKeptLock)
        {
            SessionKeptPaths.Add(Path.GetFullPath(path));
        }
    }

    private void Prune()
    {
        foreach (var stale in ListBackups().Skip(KeepCount))
        {
            // A repair's copy is only useful as an undo, so the clean-up must not take it while the
            // director can still notice the mistake and restore it.
            if (IsKeptForSession(stale.Path))
            {
                continue;
            }

            // A copy taken before an upgrade stays until the user removes it: it is the one copy
            // from before the schema change and has to survive the later play of the night.
            if (stale.FileName.Contains(PreUpgradeMarker, StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                File.Delete(stale.Path);
            }
            catch (IOException)
            {
                // A file we can't delete (locked, read-only) is harmless; it just stays one cycle longer.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
