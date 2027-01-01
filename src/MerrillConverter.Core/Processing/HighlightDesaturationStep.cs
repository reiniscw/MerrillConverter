using MerrillConverter.Core.Colour;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Step 8 of the conversion: highlight desaturation (SRS-PRC-022 to
/// SRS-PRC-024). The conversion calls it only when the option is switched
/// on.
/// </summary>
/// <remarks>
/// <para>
/// Details that the SRS leaves open follow the prototype: the camera white
/// in the scale of the white-balanced values is computed first as
/// <c>0.6 / S</c>, and the share as <c>(Y / (0.6 / S) - 0.56) / (0.96 - 0.56)</c>;
/// the border correction of a pixel is taken at its centre; the result is
/// rounded half to even and limited to 0 and the white level of its layer.
/// </para>
/// <para>
/// The step works row-parallel; every row writes only its own pixels, so the
/// result does not depend on the number of threads.
/// </para>
/// </remarks>
public static class HighlightDesaturationStep
{
    /// <summary>Brightness, as a share of the camera white, up to which a pixel is unchanged (SRS-PRC-022).</summary>
    private const double Start = 0.56;

    /// <summary>Brightness, as a share of the camera white, from which a pixel is at its target (SRS-PRC-022).</summary>
    private const double End = 0.96;

    /// <summary>Moves the layer values of bright pixels of the active area towards white or, above it, towards grey.</summary>
    /// <param name="image">The stored image, changed in place inside <paramref name="activeArea"/>.</param>
    /// <param name="levels">Black and white level in the steps of the values of <paramref name="image"/>.</param>
    /// <param name="colorValues">White balance gains, matrix <c>M</c> and ISO scaling of the shot.</param>
    /// <param name="activeArea">The active area; it must lie in the stored image.</param>
    /// <param name="borderCorrection">The border correction tables, or null when they are not available (SRS-PRC-014).</param>
    /// <param name="context">The context of the conversion; the cancellation signal is checked once per row.</param>
    /// <exception cref="ArgumentException">The active area does not lie in the stored image.</exception>
    public static void Apply(RawImage image, BlackAndWhiteLevel levels, ColorValues colorValues, PixelRectangle activeArea,
        BorderCorrectionTables? borderCorrection, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var values = DesaturationValues.Create(image, levels, colorValues, activeArea, nameof(activeArea));

        ushort[] data = image.Data;
        double[] black = values.Black, scale = values.Scale, weight = values.Weight;
        int[] white = values.White;
        double cameraWhite = ToneCurve.CameraWhite / colorValues.IsoScaling;
        var area = activeArea;
        AreaBorderCorrection[] corrections = AreaBorderCorrection.ForLayers(borderCorrection, area, image.Width, image.Height);

        Parallel.For(0, area.Height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var correction0 = corrections[0].GetRow(row);
            var correction1 = corrections[1].GetRow(row);
            var correction2 = corrections[2].GetRow(row);
            int i = ((area.Top + row) * image.Width + area.Left) * 3;
            for (int column = 0; column < area.Width; column++, i += 3)
            {
                double factor0 = scale[0] * correction0[column];
                double factor1 = scale[1] * correction1[column];
                double factor2 = scale[2] * correction2[column];
                double value0 = (data[i] - black[0]) * factor0;
                double value1 = (data[i + 1] - black[1]) * factor1;
                double value2 = (data[i + 2] - black[2]) * factor2;
                double y = 0;
                y += weight[0] * value0;
                y += weight[1] * value1;
                y += weight[2] * value2;

                double share = Math.Clamp((y / cameraWhite - Start) / (End - Start), 0, 1);
                if (share <= 0) continue;

                double target = Math.Max(y, cameraWhite);
                data[i] = Store(value0 + share * (target - value0), factor0, black[0], white[0]);
                data[i + 1] = Store(value1 + share * (target - value1), factor1, black[1], white[1]);
                data[i + 2] = Store(value2 + share * (target - value2), factor2, black[2], white[2]);
            }
        });
    }

    /// <summary>A white-balanced, border-corrected value as a stored layer value, rounded half to even, at most the white level.</summary>
    private static ushort Store(double value, double factor, double black, int white) =>
        (ushort)Math.Clamp(Math.Round(value / factor + black), 0, white);
}
