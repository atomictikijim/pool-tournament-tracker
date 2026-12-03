using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using PoolTournamentManager.App.ViewModels;

namespace PoolTournamentManager.App.Converters;

/// <summary>
/// Turns one bracket connector segment into the dash pattern the canvas draws it with: no pattern
/// (a solid line) for winners progression, and a dashed pattern for a loser's path.
/// </summary>
/// <remarks>
/// The pattern is fitted to the segment rather than fixed, because the two kinds of dashed segment
/// on this board are nothing like each other in length. A run down a lane or across the corridor is
/// hundreds of pixels and wants a coarse dash, so it survives the whole board being scaled down to
/// fit a 32-entrant screen. A stub - the 11px drop into the top of a box, the 10px step out of a box
/// into its drop lane - is shorter than a single dash, so the coarse pattern covers it completely and
/// it reads as a solid tick, which blurs the one thing the two line styles exist to say. Those get a
/// pattern fitted to their own length instead: one dash, then a gap.
/// </remarks>
public sealed class BracketDashConverter : IValueConverter
{
    /// <summary>
    /// The dashed stroke's thickness, in the layout's own pixels. WPF measures a dash array in
    /// multiples of the pen, so every length below is divided by this to get the array.
    /// </summary>
    public const double StrokeThickness = 1.5;

    /// <summary>One coarse dash for the long runs: 15px on, 9px off at 100% - a 24px period.</summary>
    private const double DashPixels = 15;
    private const double GapPixels = 9;
    private const double PeriodPixels = DashPixels + GapPixels;

    /// <summary>
    /// The narrowest gap still worth drawing. A round dash cap grows a dash by half the stroke at
    /// each end, so it eats the whole stroke out of the gap between two dashes.
    /// </summary>
    private const double MinGapPixels = 3;

    /// <summary>
    /// The dash array for a segment, in multiples of the stroke thickness - or <see langword="null"/>
    /// when the segment is a solid line. Split out from <see cref="Convert"/> so the fit can be
    /// checked without building WPF brushes and collections off the UI thread.
    /// </summary>
    public static IReadOnlyList<double>? PatternFor(BracketConnectorViewModel? connector)
    {
        if (connector is not { IsDashed: true })
        {
            return null;
        }

        var length = connector.Length;
        if (length >= PeriodPixels)
        {
            return new[] { DashPixels / StrokeThickness, GapPixels / StrokeThickness };
        }

        // Shorter than one dash and its gap, so the pattern is fitted to the segment: the dash starts
        // at the feeder and the gap lands at the far end. At these lengths it is one dash and one gap,
        // which is the most a stub has room for and enough to read as part of a dashed line.
        var gap = Math.Clamp(length * 0.45, MinGapPixels, Math.Max(MinGapPixels, length - MinGapPixels));
        var dash = Math.Max(1, length - gap);
        return new[] { dash / StrokeThickness, gap / StrokeThickness };
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (PatternFor(value as BracketConnectorViewModel) is not { } pattern)
        {
            return null; // no dash array at all, so the line draws solid
        }

        var array = new DoubleCollection(pattern.Count);
        foreach (var length in pattern)
        {
            array.Add(length);
        }
        return array;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
