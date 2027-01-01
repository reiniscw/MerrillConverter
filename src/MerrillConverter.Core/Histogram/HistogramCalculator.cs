using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Histogram;

/// <summary>
/// Computes the histogram of the raw data of a file for display (section 3.14
/// of the SRS). It uses the steps of the conversion for levels, active area,
/// colour values and saturated pixels; no other step and no option has an
/// effect (SRS-HIS-001).
/// </summary>
public static class HistogramCalculator
{
    /// <summary>The curves: brightness, red, green and blue.</summary>
    private const int Curves = 4;

    // The limits of the range of the classes, as multiples of the camera white.
    private const double Lowest = 1.0 / (1 << RawHistogram.StopsBelowWhite);
    private const double Highest = 1 << RawHistogram.StopsAboveWhite;

    /// <summary>Reads a file and computes its histogram.</summary>
    /// <param name="path">The full path of the X3F file; it is opened for reading only.</param>
    /// <param name="cancellationToken">Ends the reading and the computation.</param>
    /// <exception cref="ConversionException">There is no histogram; the exception carries the cause (SRS-HIS-004).</exception>
    /// <exception cref="OperationCanceledException">The computation was cancelled.</exception>
    public static RawHistogram Compute(string path, CancellationToken cancellationToken)
    {
        X3fContent content;
        try
        {
            content = X3fReader.Read(path, cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ConversionException(CauseCode.SourceFileNotReadable, exception.Message, exception);
        }
        return Compute(content, cancellationToken);
    }

    /// <summary>Computes the histogram of the content of a file.</summary>
    /// <param name="content">
    /// What was read from the X3F file. The saturated pixels in its raw image
    /// are set to the white level in place (SRS-PRC-009, SRS-PRC-010).
    /// </param>
    /// <param name="cancellationToken">Ends the computation; checked once per row.</param>
    /// <exception cref="ConversionException">There is no histogram; the exception carries the cause (SRS-HIS-004).</exception>
    /// <exception cref="OperationCanceledException">The computation was cancelled.</exception>
    public static RawHistogram Compute(X3fContent content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        // The notes of the steps, for example on missing ISO values, are not used.
        var context = new StepContext(cancellationToken);
        RawImage image = content.RawImage;
        BlackAndWhiteLevel levels = LevelStep.Determine(content.CameraData, image, context);
        PixelRectangle area = ActiveAreaStep.Determine(content.CameraData, image, context);
        ColorValues colors = ColorValuesStep.Compute(content.CameraData, content.Header, content.Properties, colorModeMatrix: false, context);
        SaturatedPixelStep.Apply(content.CameraData, image, levels, context);

        double[] matrix = Matrix(levels, colors);
        var counts = new long[Curves * RawHistogram.ClassCount];
        long saturated = 0;
        Parallel.For(0, area.Height, context.ParallelOptions,
            () => new Counts(),
            (row, _, local) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                int start = ((area.Top + row) * image.Width + area.Left) * 3;
                CountRow(image.Data.AsSpan(start, area.Width * 3), levels, matrix, local);
                return local;
            },
            local =>
            {
                lock (counts)
                {
                    for (int i = 0; i < counts.Length; i++) counts[i] += local.Classes[i];
                    saturated += local.Saturated;
                }
            });

        long[] Curve(int curve) => counts[(curve * RawHistogram.ClassCount)..((curve + 1) * RawHistogram.ClassCount)];
        return new RawHistogram(Curve(0), Curve(1), Curve(2), Curve(3), saturated / ((double)area.Width * area.Height));
    }

    /// <summary>
    /// The matrix from the layer values less their black level to brightness,
    /// red, green and blue as multiples of the camera white (SRS-HIS-002):
    /// four rows of three values.
    /// </summary>
    private static double[] Matrix(BlackAndWhiteLevel levels, ColorValues colors)
    {
        // The second row of M gives the brightness Y.
        double[] matrix = [.. colors.CameraToXyz.Skip(3).Take(3), .. Matrix3.Multiply(Matrix3.XyzToSrgb, colors.CameraToXyz)];
        for (int k = 0; k < 3; k++)
        {
            double scale = colors.WhiteBalanceGains[k] * colors.IsoScaling / ToneCurve.CameraWhite / (levels.WhiteLevel[k] - levels.BlackLevel[k]);
            for (int curve = 0; curve < Curves; curve++) matrix[3 * curve + k] *= scale;
        }
        return matrix;
    }

    private static void CountRow(ReadOnlySpan<ushort> row, BlackAndWhiteLevel levels, double[] matrix, Counts counts)
    {
        double black0 = levels.BlackLevel[0], black1 = levels.BlackLevel[1], black2 = levels.BlackLevel[2];
        int white0 = levels.WhiteLevel[0], white1 = levels.WhiteLevel[1], white2 = levels.WhiteLevel[2];
        for (int i = 0; i < row.Length; i += 3)
        {
            if (row[i] >= white0 || row[i + 1] >= white1 || row[i + 2] >= white2) counts.Saturated++;

            double value0 = row[i] - black0, value1 = row[i + 1] - black1, value2 = row[i + 2] - black2;
            for (int curve = 0; curve < Curves; curve++)
            {
                double value = matrix[3 * curve] * value0 + matrix[3 * curve + 1] * value1 + matrix[3 * curve + 2] * value2;
                if (!(value >= Lowest && value < Highest)) continue;
                int number = (int)((Math.Log2(value) + RawHistogram.StopsBelowWhite) * RawHistogram.ClassesPerStop);
                counts.Classes[curve * RawHistogram.ClassCount + Math.Min(number, RawHistogram.ClassCount - 1)]++;
            }
        }
    }

    /// <summary>The numbers that one thread has counted: the classes of all curves one after the other, and the saturated pixels.</summary>
    private sealed class Counts
    {
        public long[] Classes { get; } = new long[Curves * RawHistogram.ClassCount];

        public long Saturated { get; set; }
    }
}
