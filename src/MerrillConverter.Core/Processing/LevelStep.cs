using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Step 2 of the conversion: determines black level and white level
/// (SRS-PRC-001 to SRS-PRC-003).
/// </summary>
public static class LevelStep
{
    /// <summary>Largest <c>ImageDepth</c> whose white level fits the 16-bit layer values.</summary>
    private const int MaxImageDepth = 16;

    /// <summary>
    /// Measures the black level in the light-shielded areas of the stored
    /// image and determines the white level. The image is not changed.
    /// </summary>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="image">The stored image as read, before any other step.</param>
    /// <param name="context">The context of the conversion; the cancellation signal is checked once per row.</param>
    /// <exception cref="ConversionException">
    /// <see cref="CauseCode.ActiveAreaMissing"/>: <c>KeepImageArea</c>, which
    /// places the areas in the stored image, is missing.
    /// <see cref="CauseCode.BlackLevelAreasMissing"/>: none of the areas is
    /// present and in the stored image.
    /// <see cref="CauseCode.WhiteLevelMissing"/>: neither <c>ImageDepth</c>
    /// nor <c>RawSaturationLevel</c> can be used.
    /// </exception>
    public static BlackAndWhiteLevel Determine(CameraData cameraData, RawImage image, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(context);

        double[] blackLevel = MeasureBlackLevel(cameraData, image, context);
        int[] whiteLevel = GetWhiteLevel(cameraData);
        return new BlackAndWhiteLevel(blackLevel, whiteLevel);
    }

    /// <summary>
    /// The mean of the layer values in <c>DarkShieldTop</c>,
    /// <c>DarkShieldBottom</c> and the left column range of
    /// <c>DarkShieldColRange</c> over all rows (SRS-PRC-001). The right column
    /// range is not used.
    /// </summary>
    /// <remarks>
    /// As in the prototype, an area that is missing or does not lie in the
    /// stored image is left out, and the step fails only when no area is
    /// left; the mean is taken over the pixels of all areas, a pixel that lies
    /// in two areas counting twice.
    /// </remarks>
    private static double[] MeasureBlackLevel(CameraData cameraData, RawImage image, StepContext context)
    {
        IReadOnlyList<PixelRectangle> areas = KeepImageArea.Read(cameraData, image).ReadShieldedAreas(cameraData);

        var data = image.Data;
        long sum0 = 0, sum1 = 0, sum2 = 0, pixels = 0;
        foreach (var area in areas)
        {
            for (int y = area.Top; y < area.Bottom; y++)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                int end = (y * image.Width + area.Right) * 3;
                for (int i = (y * image.Width + area.Left) * 3; i < end; i += 3)
                {
                    sum0 += data[i];
                    sum1 += data[i + 1];
                    sum2 += data[i + 2];
                }
            }
            pixels += (long)area.Width * area.Height;
        }
        return [sum0 / (double)pixels, sum1 / (double)pixels, sum2 / (double)pixels];
    }

    /// <summary>
    /// <c>2^ImageDepth - 1</c> for all layers, otherwise the three values of
    /// <c>RawSaturationLevel</c> (SRS-PRC-003). A value that does not fit the
    /// 16-bit layer values counts as not present.
    /// </summary>
    private static int[] GetWhiteLevel(CameraData cameraData)
    {
        if (cameraData.GetInteger("ImageDepth") is { } depth and >= 1 and <= MaxImageDepth)
        {
            int white = (1 << (int)depth) - 1;
            return [white, white, white];
        }
        if (cameraData.GetIntegers("RawSaturationLevel", 3) is { } saturation &&
            saturation.All(value => value is >= 1 and <= ushort.MaxValue))
            return [(int)saturation[0], (int)saturation[1], (int)saturation[2]];

        throw new ConversionException(CauseCode.WhiteLevelMissing,
            "The camera data contain neither ImageDepth nor RawSaturationLevel that can be used.");
    }
}
