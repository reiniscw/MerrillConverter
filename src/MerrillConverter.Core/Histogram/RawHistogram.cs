namespace MerrillConverter.Core.Histogram;

/// <summary>
/// The histogram of the raw data of a file (section 3.14 of the SRS): the
/// number of pixels in each class of the brightness and of red, green and
/// blue in linear sRGB, and the share of the saturated pixels.
/// </summary>
/// <remarks>
/// The classes run from dark to bright. Each is a tenth of a stop wide; the
/// first begins 8 stops below, the last ends 3 stops above the camera white.
/// Pixels outside this range are not counted (SRS-HIS-003).
/// </remarks>
public sealed class RawHistogram
{
    /// <summary>Number of stops below the camera white.</summary>
    public const int StopsBelowWhite = 8;

    /// <summary>Number of stops above the camera white.</summary>
    public const int StopsAboveWhite = 3;

    /// <summary>Number of classes per stop.</summary>
    public const int ClassesPerStop = 10;

    /// <summary>Number of classes of each curve.</summary>
    public const int ClassCount = (StopsBelowWhite + StopsAboveWhite) * ClassesPerStop;

    /// <exception cref="ArgumentException">A curve does not hold <see cref="ClassCount"/> numbers.</exception>
    public RawHistogram(IReadOnlyList<long> brightness, IReadOnlyList<long> red, IReadOnlyList<long> green, IReadOnlyList<long> blue,
        double saturatedShare)
    {
        Brightness = ValueCopy.Exactly(brightness, ClassCount, nameof(brightness));
        Red = ValueCopy.Exactly(red, ClassCount, nameof(red));
        Green = ValueCopy.Exactly(green, ClassCount, nameof(green));
        Blue = ValueCopy.Exactly(blue, ClassCount, nameof(blue));
        SaturatedShare = saturatedShare;
    }

    /// <summary>The number of pixels per class of the brightness.</summary>
    public IReadOnlyList<long> Brightness { get; }

    /// <summary>The number of pixels per class of red.</summary>
    public IReadOnlyList<long> Red { get; }

    /// <summary>The number of pixels per class of green.</summary>
    public IReadOnlyList<long> Green { get; }

    /// <summary>The number of pixels per class of blue.</summary>
    public IReadOnlyList<long> Blue { get; }

    /// <summary>The share of the pixels of the active area with at least one saturated layer, from 0 to 1 (SRS-HIS-005).</summary>
    public double SaturatedShare { get; }
}
