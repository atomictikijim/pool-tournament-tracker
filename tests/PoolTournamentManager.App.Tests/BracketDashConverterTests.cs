using PoolTournamentManager.App.Converters;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App.Tests;

/// <summary>
/// The dash pattern behind the bracket's two line styles. A loser's path is dashed, and the dash has
/// to be fitted to the segment: coarse on the long runs so a board fitted to a 32-entrant screen still
/// reads as dashed, but one dash plus a gap on the stubs, which are shorter than a single coarse dash
/// and used to draw solid.
/// </summary>
public class BracketDashConverterTests
{
    /// <summary>A dash array is in multiples of the pen, so this is what one entry is in pixels.</summary>
    private const double Thickness = BracketDashConverter.StrokeThickness;

    [Fact]
    public void WinnersProgression_IsSolid()
    {
        var segment = new BracketConnectorViewModel(10, 20, 120, 20);

        Assert.Null(BracketDashConverter.PatternFor(segment));
        Assert.Null(BracketDashConverter.PatternFor(null));
    }

    [Fact]
    public void LongRun_TakesTheCoarseDash()
    {
        // A run down a lane is hundreds of pixels; it keeps the projector dash.
        var segment = new BracketConnectorViewModel(300, 40, 300, 420, isDashed: true);

        var pattern = BracketDashConverter.PatternFor(segment);

        Assert.NotNull(pattern);
        Assert.Equal(new[] { 15 / Thickness, 9 / Thickness }, pattern!);
    }

    [Theory]
    [InlineData(10)] // the step out of a box into its drop lane
    [InlineData(11)] // the drop into the top of a box, at the display's 22px row gap
    [InlineData(20)]
    public void StubShorterThanOneDash_StillShowsADashAndAGap(double length)
    {
        var segment = new BracketConnectorViewModel(500, 200, 500, 200 + length, isDashed: true);

        var pattern = BracketDashConverter.PatternFor(segment);

        Assert.NotNull(pattern);
        var dash = pattern![0] * Thickness;
        var gap = pattern[1] * Thickness;

        // A dash and a gap both fit inside the stub, and together they are the stub - so the stub
        // ends solid at neither end and reads as part of a dashed line at any zoom.
        Assert.True(dash > 0, $"A {length}px stub should still start with a dash.");
        Assert.True(gap >= 3, $"A {length}px stub needs a {gap:0.0}px gap - too narrow to see.");
        Assert.Equal(length, dash + gap, precision: 3);
    }

    [Fact]
    public void ADropOnARealBracket_IsDashedAllTheWayIntoItsBox()
    {
        // The stub that drops into a box's top is the one that used to read solid: it is 11px in a
        // 22px row gap, shorter than the 24px coarse period.
        const double rowGap = 22;
        var stub = new BracketConnectorViewModel(640, 300 - (rowGap / 2), 640, 300, isDashed: true);

        var pattern = BracketDashConverter.PatternFor(stub);

        Assert.NotNull(pattern);
        Assert.True(pattern![0] * Thickness < stub.Length, "The dash must not cover the whole stub.");
        Assert.True(pattern[1] * Thickness >= 3, "The gap at the box end must be visible.");
    }
}
