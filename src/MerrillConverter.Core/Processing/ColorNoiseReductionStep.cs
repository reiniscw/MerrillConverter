using MerrillConverter.Core.Colour;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Step 4 of the conversion: the colour noise reduction (SRS-PRC-006 to
/// SRS-PRC-008, appendix B of the SRS) with the luminance noise reduction
/// (SRS-PRC-025 to SRS-PRC-027), written in C# in the library
/// (SRS-GEN-009).
/// </summary>
/// <remarks>
/// <para>
/// Without the luminance noise reduction, which the prototype does not have,
/// the step computes the same numbers as the colour noise reduction of the
/// prototype (<c>Prototype/MerrillProto/Denoise.cs</c>): the same formulas
/// with the same number formats in the same order, so that the stored layer
/// values agree exactly. Details that the SRS leaves open are taken from
/// the prototype: the standard deviation of step 1 is measured on the layer
/// values as read, before the defective pixels are replaced
/// (<see cref="MeasureBlackDeviation"/>); the edges of the median and of the
/// cubic interpolation repeat the edge pixels; the cubic interpolation uses
/// the parameter -0.75; the weights come from a table of the sum of the 27
/// differences; the planes are held as 32-bit floating-point numbers.
/// </para>
/// <para>
/// Memory in addition to the image: three planes of <see cref="float"/>
/// values of the size of the active area with a border of 6 pixels and two
/// buffers of 128 rows for each of two planes for the first pass, two
/// buffers of 256 rows for the median; for the second pass three planes of a
/// sixteenth of that size with a border of 11 pixels, two such planes
/// without border and one plane of a quarter of the size of the active area.
/// In full resolution (4704 x 3136 pixels) at most about 200 MB are in use
/// at the same time; 234 MB are allocated in all.
/// </para>
/// </remarks>
public static class ColorNoiseReductionStep
{
    /// <summary>Factor of the finer steps in which the layer values are stored afterwards (SRS-PRC-008).</summary>
    public const int OutputScale = 4;

    /// <summary>Filter strength <c>h</c> of the first pass for both planes (appendix B, step 3).</summary>
    private const double Strength = 100;

    /// <summary>The strengths refer to layer values scaled to 14 bits (appendix B, step 1).</summary>
    private const double IntermediateUnit = 16383;

    /// <summary>The shares of the first, second and third layer in the brightness that the luminance noise reduction keeps (SRS-PRC-025, SRS-PRC-026).</summary>
    private const double FirstShare = 0.15, SecondShare = 0.30, ThirdShare = 0.55;

    /// <summary>Half the side of the square of the first pass: 11 x 11 pixels.</summary>
    private const int FirstRadius = 5;

    /// <summary>Half the side of the square of the second pass: 21 x 21 pixels.</summary>
    private const int SecondRadius = 10;

    /// <summary>
    /// The standard deviation <c>d_k</c> of step 1 of appendix B: of the
    /// layer values in the light-shielded areas of SRS-PRC-001 around the
    /// black level, one value per layer.
    /// </summary>
    /// <remarks>
    /// To be called after <see cref="LevelStep"/> and before the defective
    /// pixels are replaced, as in the prototype, which measures it with the
    /// black level on the layer values as read; the replacement changes
    /// values in these areas. The areas and the order of the sums are those
    /// of the prototype; a pixel that lies in two areas counts twice.
    /// </remarks>
    /// <param name="image">The stored image as read.</param>
    /// <param name="levels">The levels of <see cref="LevelStep"/> for this image.</param>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="context">The context of the conversion; the cancellation signal is checked once per row.</param>
    /// <exception cref="ConversionException">
    /// <see cref="CauseCode.ActiveAreaMissing"/> or
    /// <see cref="CauseCode.BlackLevelAreasMissing"/>: the areas cannot be
    /// placed in the image (as in <see cref="LevelStep"/>).
    /// </exception>
    public static IReadOnlyList<double> MeasureBlackDeviation(RawImage image, BlackAndWhiteLevel levels,
        CameraData cameraData, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(context);

        IReadOnlyList<PixelRectangle> areas = KeepImageArea.Read(cameraData, image).ReadShieldedAreas(cameraData);

        var data = image.Data;
        double black0 = levels.BlackLevel[0], black1 = levels.BlackLevel[1], black2 = levels.BlackLevel[2];
        double squares0 = 0, squares1 = 0, squares2 = 0;
        long pixels = 0;
        foreach (var area in areas)
        {
            for (int row = area.Top; row < area.Bottom; row++)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                int end = (row * image.Width + area.Right) * 3;
                for (int i = (row * image.Width + area.Left) * 3; i < end; i += 3)
                {
                    double d0 = data[i] - black0, d1 = data[i + 1] - black1, d2 = data[i + 2] - black2;
                    squares0 += d0 * d0;
                    squares1 += d1 * d1;
                    squares2 += d2 * d2;
                }
            }
            pixels += (long)area.Width * area.Height;
        }
        return [Math.Sqrt(squares0 / pixels), Math.Sqrt(squares1 / pixels), Math.Sqrt(squares2 / pixels)];
    }

    /// <summary>
    /// Smooths the colour of the active area and leaves the mean of the three
    /// white-balanced layer values of each pixel as it is (SRS-PRC-006), or
    /// their weighted mean with the luminance noise reduction (SRS-PRC-025), with
    /// the fixed strengths of appendix B (SRS-PRC-007). Afterwards all layer
    /// values of the stored image are stored with steps four times as fine
    /// (SRS-PRC-008). The second pass is left out when width or height of the
    /// active area cannot be divided by 4.
    /// </summary>
    /// <param name="image">The stored image after the replacement of the defective pixels; changed in place.</param>
    /// <param name="levels">Black level and white level in the steps of <paramref name="image"/>.</param>
    /// <param name="blackDeviation">The three values of <see cref="MeasureBlackDeviation"/>.</param>
    /// <param name="activeArea">The active area in positions of the stored image.</param>
    /// <param name="colorValues">The colour values of the shot; only the white balance gains are used, not the ISO scaling.</param>
    /// <param name="colorNoiseReduction">
    /// The option. When it is off, the image is not changed and
    /// <paramref name="levels"/> is returned (SRS-PRC-008).
    /// </param>
    /// <param name="luminanceNoiseReduction">
    /// The option that keeps a weighted mean of the three values in place of
    /// their mean (SRS-PRC-025). It has no effect without
    /// <paramref name="colorNoiseReduction"/> (SRS-PRC-027).
    /// </param>
    /// <param name="context">The context of the conversion; the cancellation signal is checked once per row or tile in every pass.</param>
    /// <returns>
    /// The levels in the steps of the image afterwards: when the option is
    /// on, black level and white level multiplied by <see cref="OutputScale"/>.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="blackDeviation"/> does not hold three values, or the
    /// active area does not lie in the image.
    /// </exception>
    public static BlackAndWhiteLevel Apply(RawImage image, BlackAndWhiteLevel levels, IReadOnlyList<double> blackDeviation,
        PixelRectangle activeArea, ColorValues colorValues, bool colorNoiseReduction, bool luminanceNoiseReduction, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(colorValues);
        ArgumentNullException.ThrowIfNull(context);
        double[] deviation = ValueCopy.Exactly(blackDeviation, 3, nameof(blackDeviation));
        if (activeArea.Width <= 0 || activeArea.Height <= 0 || activeArea.Right > image.Width || activeArea.Bottom > image.Height)
            throw new ArgumentException("The active area does not lie in the image.", nameof(activeArea));

        if (!colorNoiseReduction) return levels;

        double[] black = [.. levels.BlackLevel];
        int[] white = [.. levels.WhiteLevel];
        double[] scale = Scale(black, white, deviation, colorValues.WhiteBalanceGains);

        // Step 2: brightness and two colour differences.
        int width = activeArea.Width, height = activeArea.Height;
        var first = new NonLocalMeansFilter(FirstRadius, Strength, Strength);
        var y = new FloatPlane(width, height, first.Pad);
        var u = new FloatPlane(width, height, first.Pad);
        var v = new FloatPlane(width, height, first.Pad);
        ToPlanes(image, activeArea, black, scale, y, u, v, context);

        // Steps 3 and 4.
        y.MirrorBorder(context);
        u.MirrorBorder(context);
        v.MirrorBorder(context);
        first.FilterInPlace(y, u, v, context);
        PlaneFilters.Median3x3InPlace(v, context);

        // Step 5: coarse colour blotches, filtered on a quarter-size copy;
        // what the filter removes there is subtracted from the full-size planes.
        if (width % 4 == 0 && height % 4 == 0) SecondPass(y, u, v, context);

        // Step 6, with the luminance noise reduction after its new brightness.
        if (luminanceNoiseReduction) WeightedBrightness(image, activeArea, black, scale, y, u, v, context);
        FromPlanes(image, activeArea, black, scale, y, u, v, context);
        return new BlackAndWhiteLevel(
            [black[0] * OutputScale, black[1] * OutputScale, black[2] * OutputScale],
            [white[0] * OutputScale, white[1] * OutputScale, white[2] * OutputScale]);
    }

    /// <summary>
    /// The factor of each layer of step 1 of appendix B: white-balanced, so
    /// that grey has no colour difference, and 14 bits wide less the bias.
    /// </summary>
    private static double[] Scale(double[] black, int[] white, double[] deviation, IReadOnlyList<double> gains)
    {
        double maxGain = gains.Max();
        double bias = 0;
        for (int k = 0; k < 3; k++)
        {
            double range = white[k] - black[k];
            bias = Math.Max(bias, 4.0 * deviation[k] * gains[k] / maxGain * IntermediateUnit / range);
        }
        var scale = new double[3];
        for (int k = 0; k < 3; k++) scale[k] = gains[k] / maxGain * (IntermediateUnit - bias) / (white[k] - black[k]);
        return scale;
    }

    /// <summary><c>L = (b + m + t) / 3</c>, <c>U = 2b - 2t</c>, <c>V = b - 2m + t</c> of the scaled layer values (step 2).</summary>
    private static void ToPlanes(RawImage image, PixelRectangle area, double[] black, double[] scale,
        FloatPlane y, FloatPlane u, FloatPlane v, StepContext context)
    {
        var data = image.Data;
        Parallel.For(0, area.Height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            Span<float> rowY = y.Row(row), rowU = u.Row(row), rowV = v.Row(row);
            int i = ((area.Top + row) * image.Width + area.Left) * 3;
            for (int x = 0; x < rowY.Length; x++, i += 3)
            {
                double b = (data[i] - black[0]) * scale[0];
                double m = (data[i + 1] - black[1]) * scale[1];
                double t = (data[i + 2] - black[2]) * scale[2];
                rowY[x] = (float)((b + m + t) / 3);
                rowU[x] = (float)(2 * b - 2 * t);
                rowV[x] = (float)(b - 2 * m + t);
            }
        });
    }

    /// <summary>Step 5: the filter of step 3 on planes reduced to a quarter of width and height.</summary>
    private static void SecondPass(FloatPlane y, FloatPlane u, FloatPlane v, StepContext context)
    {
        int smallWidth = y.Width / 4, smallHeight = y.Height / 4;
        var second = new NonLocalMeansFilter(SecondRadius, Strength / 8, Strength / 4);
        var differenceU = new float[smallWidth * smallHeight];
        var differenceV = new float[smallWidth * smallHeight];
        {
            var smallY = new FloatPlane(smallWidth, smallHeight, second.Pad);
            var smallU = new FloatPlane(smallWidth, smallHeight, second.Pad);
            var smallV = new FloatPlane(smallWidth, smallHeight, second.Pad);
            PlaneFilters.Reduce4(y, smallY, context);
            PlaneFilters.Reduce4(u, smallU, context);
            PlaneFilters.Reduce4(v, smallV, context);
            smallY.MirrorBorder(context);
            smallU.MirrorBorder(context);
            smallV.MirrorBorder(context);

            // The filtered planes, then the difference between the reduced and the filtered planes.
            second.Filter(smallY, smallU, smallV, differenceU, differenceV, context);
            for (int row = 0; row < smallHeight; row++)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                Span<float> reducedU = smallU.Row(row), reducedV = smallV.Row(row);
                Span<float> filteredU = differenceU.AsSpan(row * smallWidth, smallWidth);
                Span<float> filteredV = differenceV.AsSpan(row * smallWidth, smallWidth);
                for (int x = 0; x < smallWidth; x++)
                {
                    filteredU[x] = reducedU[x] - filteredU[x];
                    filteredV[x] = reducedV[x] - filteredV[x];
                }
            }
        }

        var wide = GC.AllocateUninitializedArray<float>(y.Width * smallHeight);
        PlaneFilters.SubtractEnlarged4(u, differenceU, wide, context);
        PlaneFilters.SubtractEnlarged4(v, differenceV, wide, context);
    }

    /// <summary>
    /// Step 6 with the luminance noise reduction (SRS-PRC-025): replaces the
    /// brightness by the one with which the weighted mean of the results is
    /// that of the layer values in the image. The third layer has the least
    /// noise and therefore the largest share.
    /// </summary>
    private static void WeightedBrightness(RawImage image, PixelRectangle area, double[] black, double[] scale,
        FloatPlane y, FloatPlane u, FloatPlane v, StepContext context)
    {
        // The weighted mean of b, m, t of step 6 is L + (share0 - share2) * U/4 + (share0 + share2 - 2 * share1) * V/6.
        const double ShareOfU = (FirstShare - ThirdShare) / 4, ShareOfV = (FirstShare + ThirdShare - 2 * SecondShare) / 6;
        var data = image.Data;
        Parallel.For(0, area.Height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            Span<float> rowY = y.Row(row), rowU = u.Row(row), rowV = v.Row(row);
            int i = ((area.Top + row) * image.Width + area.Left) * 3;
            for (int x = 0; x < rowY.Length; x++, i += 3)
            {
                double mean = FirstShare * (data[i] - black[0]) * scale[0]
                    + SecondShare * (data[i + 1] - black[1]) * scale[1]
                    + ThirdShare * (data[i + 2] - black[2]) * scale[2];
                rowY[x] = (float)(mean - ShareOfU * rowU[x] - ShareOfV * rowV[x]);
            }
        });
    }

    /// <summary>
    /// Step 6: back to layer values, stored with steps four times as fine;
    /// the layer values outside the active area are multiplied by 4 (SRS-PRC-008).
    /// </summary>
    private static void FromPlanes(RawImage image, PixelRectangle area, double[] black, double[] scale,
        FloatPlane y, FloatPlane u, FloatPlane v, StepContext context)
    {
        var data = image.Data;
        int width = image.Width;
        Parallel.For(0, image.Height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var line = data.AsSpan(row * width * 3, width * 3);
            if (row < area.Top || row >= area.Bottom)
            {
                MultiplyOutside(line);
                return;
            }
            MultiplyOutside(line[..(area.Left * 3)]);
            MultiplyOutside(line[(area.Right * 3)..]);

            ReadOnlySpan<float> rowY = y.Row(row - area.Top), rowU = u.Row(row - area.Top), rowV = v.Row(row - area.Top);
            var active = line.Slice(area.Left * 3, area.Width * 3);
            for (int x = 0, i = 0; x < rowY.Length; x++, i += 3)
            {
                // In single precision, as in the prototype.
                float b = rowY[x] + rowU[x] / 4 + rowV[x] / 6;
                float m = rowY[x] - rowV[x] / 3;
                float t = rowY[x] - rowU[x] / 4 + rowV[x] / 6;
                active[i] = ToStored(b / scale[0] + black[0]);
                active[i + 1] = ToStored(m / scale[1] + black[1]);
                active[i + 2] = ToStored(t / scale[2] + black[2]);
            }
        });
    }

    private static void MultiplyOutside(Span<ushort> values)
    {
        for (int i = 0; i < values.Length; i++) values[i] = (ushort)Math.Min(ushort.MaxValue, values[i] * OutputScale);
    }

    private static ushort ToStored(double value) =>
        (ushort)Math.Clamp(Math.Round(value * OutputScale), 0, ushort.MaxValue);
}
