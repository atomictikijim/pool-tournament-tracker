using System.IO;
using PoolTournamentManager.App.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The small file that tells a start whether the last run closed cleanly: a start writes its time
/// and returns the previous one, a normal exit removes it, and a damaged file never stops the app.
/// </summary>
public class SessionMarkerTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), $"ptm-session-{Guid.NewGuid():N}");

    private string PathFor(string name = "session.txt") => Path.Combine(_directory, name);

    [Fact]
    public void TheFirstRun_HasNoPreviousStart_AndLeavesAMarker()
    {
        var marker = new SessionMarker(PathFor());
        var now = new DateTime(2026, 12, 9, 21, 14, 0, DateTimeKind.Utc);

        var previous = marker.Begin(now);

        Assert.Null(previous);
        Assert.True(File.Exists(PathFor()));
        Assert.Equal(now, marker.Begin(now.AddMinutes(5))!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void AMarkerLeftBehind_ReturnsTheStartOfTheRunThatNeverClosed()
    {
        var marker = new SessionMarker(PathFor());
        var started = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc);
        marker.Begin(started);

        var next = marker.Begin(started.AddHours(2));

        Assert.Equal(started, next!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(DateTimeKind.Utc, next!.Value.Kind);
    }

    [Fact]
    public void ACleanExit_RemovesTheMarker_SoTheNextStartIsQuiet()
    {
        var marker = new SessionMarker(PathFor());
        marker.Begin(DateTime.UtcNow);

        marker.Clear();

        Assert.False(File.Exists(PathFor()));
        Assert.Null(new SessionMarker(PathFor()).Begin(DateTime.UtcNow));
    }

    [Fact]
    public void ADamagedMarker_IsTreatedAsAbsent_AndIsReplaced()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(PathFor(), "not a date");

        var marker = new SessionMarker(PathFor());
        var previous = marker.Begin(new DateTime(2026, 12, 9, 21, 14, 0, DateTimeKind.Utc));

        Assert.Null(previous);
        Assert.NotEqual("not a date", File.ReadAllText(PathFor()));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch
        {
            // A leftover temp folder is harmless.
        }
    }
}
