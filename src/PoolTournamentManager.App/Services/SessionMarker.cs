using System.Globalization;
using System.IO;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// The small file that tells the app whether its last run ended cleanly. A run writes its start
/// time into it as it opens and deletes it on a normal exit, so a marker still on disk at startup
/// means the last run was cut short - a crash, a power cut, or the hostile end of Windows. Nothing
/// else is kept in it, and every failure is quiet: a marker that cannot be written must never stop
/// the app from starting.
/// </summary>
public sealed class SessionMarker
{
    private const string FileName = "session.txt";

    /// <summary>%LOCALAPPDATA%\PoolTournamentManager\session.txt, beside the database and backups.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PoolTournamentManager",
        FileName);

    private readonly string _path;

    public SessionMarker(string? path = null)
    {
        _path = path ?? DefaultPath;
    }

    public string FilePath => _path;

    /// <summary>
    /// Reads the previous run's start and starts this run's marker. Returns null when this is the
    /// first run, when the last run exited cleanly, or when the file cannot be read or written.
    /// </summary>
    public DateTime? Begin(DateTime nowUtc)
    {
        DateTime? previous = null;
        try
        {
            if (File.Exists(_path)
                && DateTime.TryParse(
                    File.ReadAllText(_path).Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out var parsed))
            {
                previous = parsed.ToUniversalTime();
            }
        }
        catch
        {
            // A marker that cannot be read is treated as absent: never a reason to fail startup.
        }

        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(
                _path,
                nowUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        }
        catch
        {
            // Without a marker the next run cannot know about this one; the app still works.
        }

        return previous;
    }

    /// <summary>Removes the marker: called on a normal exit, so the next start stays quiet.</summary>
    public void Clear()
    {
        try
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }
        catch
        {
            // A marker left behind by a failed delete only costs one unnecessary note.
        }
    }
}
