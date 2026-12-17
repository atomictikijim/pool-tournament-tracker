using System.IO;
using PoolTournamentManager.App.Services;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The small file that records which app version last opened the database: it starts empty, it
/// remembers the written version, and a path that cannot be written never throws.
/// </summary>
public class AppVersionMarkerTests : IDisposable
{
    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), $"ptm-version-{Guid.NewGuid():N}");

    private string MarkerPath => Path.Combine(_directory, "last-version.txt");

    [Fact]
    public void Read_ReturnsNullBeforeAVersionIsWritten()
    {
        var marker = new AppVersionMarker(MarkerPath);

        Assert.Null(marker.Read());
    }

    [Fact]
    public void WriteThenRead_ReturnsTheWrittenVersion_WithoutSurroundingSpace()
    {
        var marker = new AppVersionMarker(MarkerPath);

        marker.Write(" 0.97 ");

        Assert.Equal("0.97", marker.Read());
        Assert.Equal("0.97", new AppVersionMarker(MarkerPath).Read());
    }

    [Fact]
    public void AnEmptyMarker_CountsAsAbsent()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(MarkerPath, "   ");

        Assert.Null(new AppVersionMarker(MarkerPath).Read());
    }

    [Fact]
    public void AWriteThatCannotHappen_DoesNotThrow()
    {
        Directory.CreateDirectory(_directory);
        var blocker = Path.Combine(_directory, "not-a-folder");
        File.WriteAllText(blocker, "x");
        var marker = new AppVersionMarker(Path.Combine(blocker, "last-version.txt"));

        marker.Write("0.97");

        Assert.Null(marker.Read());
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
