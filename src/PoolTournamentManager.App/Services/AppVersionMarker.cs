using System.IO;

namespace PoolTournamentManager.App.Services;

/// <summary>
/// Remembers which app version last opened the database, in a small file beside it. The app reads
/// it at startup: when it differs from the running version, an upgrade (or a downgrade) is about to
/// run migrations, so a protected copy of the database is taken first (see App.xaml.cs). Every
/// failure is quiet: a missing or unreadable file means "unknown version", and a marker that cannot
/// be written must never stop the app from starting.
/// </summary>
public sealed class AppVersionMarker
{
    private const string FileName = "last-version.txt";

    /// <summary>%LOCALAPPDATA%\PoolTournamentManager\last-version.txt, beside the database.</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PoolTournamentManager",
        FileName);

    private readonly string _path;

    public AppVersionMarker(string? path = null)
    {
        _path = path ?? DefaultPath;
    }

    public string FilePath => _path;

    /// <summary>The version the last run recorded, or null when none is recorded or readable.</summary>
    public string? Read()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            var text = File.ReadAllText(_path).Trim();
            return text.Length == 0 ? null : text;
        }
        catch
        {
            // An unreadable marker counts as absent: the next start takes the protected backup again.
            return null;
        }
    }

    /// <summary>
    /// Records the running version. The app calls this only after migrations have succeeded, so a
    /// failed upgrade tries the protected backup again on the next start.
    /// </summary>
    public void Write(string version)
    {
        try
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_path, version.Trim());
        }
        catch
        {
            // Without a marker the next start takes another protected backup; the app still works.
        }
    }
}
