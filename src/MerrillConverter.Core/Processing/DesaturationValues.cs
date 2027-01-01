using MerrillConverter.Core.Colour;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// What both desaturations need to turn a stored layer value into a
/// white-balanced, border-corrected layer value and back (SRS-PRC-024).
/// </summary>
/// <remarks>
/// A stored value <c>x</c> of layer <c>k</c> becomes
/// <c>v = (x - black_k) * factor_k</c> with
/// <c>factor_k = scale_k * border correction</c> and
/// <c>scale_k = gain_k / (white_k - black_k)</c>; the brightness is
/// <c>Y = w_0 * v_0 + w_1 * v_1 + w_2 * v_2</c> with the second row of the
/// matrix <c>M</c>. A result <c>r</c> is stored as
/// <c>round(r / factor_k + black_k)</c>, rounded half to even. The order of
/// these operations is that of the prototype, so that the stored values
/// agree with its output exactly.
/// </remarks>
internal sealed class DesaturationValues
{
    private DesaturationValues(double[] black, double[] scale, double[] weight, int[] white)
    {
        Black = black;
        Scale = scale;
        Weight = weight;
        White = white;
    }

    /// <summary>Black level per layer.</summary>
    public double[] Black { get; }

    /// <summary><c>gain_k / (white_k - black_k)</c> per layer.</summary>
    public double[] Scale { get; }

    /// <summary>The weights of the brightness: the second row of the matrix <c>M</c>.</summary>
    public double[] Weight { get; }

    /// <summary>White level per layer.</summary>
    public int[] White { get; }

    /// <exception cref="ArgumentException">The active area does not lie in the stored image.</exception>
    public static DesaturationValues Create(RawImage image, BlackAndWhiteLevel levels, ColorValues colorValues,
        PixelRectangle activeArea, string activeAreaName)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(colorValues);
        if (activeArea.Right > image.Width || activeArea.Bottom > image.Height)
            throw new ArgumentException("The active area does not lie in the stored image.", activeAreaName);

        var black = new double[3];
        var scale = new double[3];
        var white = new int[3];
        for (int k = 0; k < 3; k++)
        {
            black[k] = levels.BlackLevel[k];
            white[k] = levels.WhiteLevel[k];
            scale[k] = colorValues.WhiteBalanceGains[k] / (white[k] - black[k]);
        }
        double[] weight = [colorValues.CameraToXyz[3], colorValues.CameraToXyz[4], colorValues.CameraToXyz[5]];
        return new DesaturationValues(black, scale, weight, white);
    }

    /// <summary>
    /// The border correction of a layer at a position of the stored image
    /// given relative to its size; 1 without border correction (SRS-PRC-014).
    /// </summary>
    public static double BorderCorrection(BorderCorrectionTables? tables, int layer, double relativeX, double relativeY) =>
        tables is null ? 1.0 : tables.Layers[layer].Interpolate(relativeX, relativeY);
}
