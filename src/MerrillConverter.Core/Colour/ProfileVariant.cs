namespace MerrillConverter.Core.Colour;

/// <summary>
/// What distinguishes the colour profiles of a DNG from each other
/// (SRS-COL-019 to SRS-COL-021): name, matrices and whether the profile has
/// the hue table of the blue tone adjustment. Matrices are nine values row by
/// row.
/// </summary>
public sealed class ProfileVariant
{
    private readonly double[] _colorMatrix1;
    private readonly double[] _forwardMatrix1;

    /// <param name="colorMatrix1">See <see cref="ColorMatrix1"/>; nine values.</param>
    /// <param name="forwardMatrix1">See <see cref="ForwardMatrix1"/>; nine values.</param>
    /// <param name="blueToneAdjustment">See <see cref="BlueToneAdjustment"/>.</param>
    /// <param name="colorModeMatrix">See <see cref="ColorModeMatrix"/>.</param>
    /// <exception cref="ArgumentException">A list does not hold the number of values named.</exception>
    public ProfileVariant(IReadOnlyList<double> colorMatrix1, IReadOnlyList<double> forwardMatrix1, bool blueToneAdjustment, bool colorModeMatrix)
    {
        _colorMatrix1 = ValueCopy.Exactly(colorMatrix1, 9, nameof(colorMatrix1));
        _forwardMatrix1 = ValueCopy.Exactly(forwardMatrix1, 9, nameof(forwardMatrix1));
        BlueToneAdjustment = blueToneAdjustment;
        ColorModeMatrix = colorModeMatrix;
    }

    /// <summary>
    /// <c>ProfileName</c> (SRS-COL-020). A raw converter stores this name with
    /// an edited image and finds the profile by it in a DNG that is converted
    /// again; the names must therefore stay as they are.
    /// </summary>
    public string Name => (BlueToneAdjustment, ColorModeMatrix) switch
    {
        (true, false) => "Merrill Converter",
        (false, false) => "Merrill Converter Blue Off",
        (true, true) => "Merrill Converter Color Mode",
        (false, true) => "Merrill Converter Color Mode Blue Off",
    };

    /// <summary><c>ColorMatrix1</c>: the inverse of <c>M</c>, from XYZ (D65) to the layers (SRS-COL-007).</summary>
    public IReadOnlyList<double> ColorMatrix1 => _colorMatrix1;

    /// <summary>
    /// <c>ForwardMatrix1</c>: <c>M</c> adapted from D65 to D50 by the Bradford
    /// method, from the white-balanced layers to XYZ (D50) (SRS-COL-007).
    /// </summary>
    public IReadOnlyList<double> ForwardMatrix1 => _forwardMatrix1;

    /// <summary>Whether the profile has the hue table of the blue tone adjustment (SRS-COL-015).</summary>
    public bool BlueToneAdjustment { get; }

    /// <summary>Whether the matrix of the colour mode is part of <c>M</c> (SRS-COL-004).</summary>
    public bool ColorModeMatrix { get; }
}
