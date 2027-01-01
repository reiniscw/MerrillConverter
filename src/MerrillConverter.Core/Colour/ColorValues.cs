namespace MerrillConverter.Core.Colour;

/// <summary>
/// The colour values of a shot that the processing steps, the preview
/// images and the colour profile use (section 3.3 of the SRS). Index 0 of a
/// layer list is the first (bottom) layer, 1 the second, 2 the third.
/// </summary>
public sealed class ColorValues
{
    private readonly double[] _whiteBalanceGains;
    private readonly double[] _overcastGains;
    private readonly double[] _cameraToXyz;
    private readonly double[]? _otherCameraToXyz;

    /// <param name="whiteBalanceGains">See <see cref="WhiteBalanceGains"/>; three values.</param>
    /// <param name="overcastGains">See <see cref="OvercastGains"/>; three values.</param>
    /// <param name="cameraToXyz">See <see cref="CameraToXyz"/>; nine values.</param>
    /// <param name="isoScaling">See <see cref="IsoScaling"/>.</param>
    /// <param name="hasColorModeMatrix">See <see cref="HasColorModeMatrix"/>.</param>
    /// <param name="otherCameraToXyz">See <see cref="OtherCameraToXyz"/>; nine values, or null.</param>
    /// <exception cref="ArgumentException">A list does not hold the number of values named.</exception>
    public ColorValues(IReadOnlyList<double> whiteBalanceGains, IReadOnlyList<double> overcastGains,
        IReadOnlyList<double> cameraToXyz, double isoScaling,
        bool hasColorModeMatrix = false, IReadOnlyList<double>? otherCameraToXyz = null)
    {
        _whiteBalanceGains = ValueCopy.Exactly(whiteBalanceGains, 3, nameof(whiteBalanceGains));
        _overcastGains = ValueCopy.Exactly(overcastGains, 3, nameof(overcastGains));
        _cameraToXyz = ValueCopy.Exactly(cameraToXyz, 9, nameof(cameraToXyz));
        _otherCameraToXyz = otherCameraToXyz is null ? null : ValueCopy.Exactly(otherCameraToXyz, 9, nameof(otherCameraToXyz));
        IsoScaling = isoScaling;
        HasColorModeMatrix = hasColorModeMatrix;
    }

    /// <summary>
    /// The white balance gains of the shot, one per layer, with the gain
    /// factors applied (SRS-COL-002). A normalised layer value multiplied by
    /// its gain is the white-balanced layer value.
    /// </summary>
    public IReadOnlyList<double> WhiteBalanceGains => _whiteBalanceGains;

    /// <summary>
    /// The white balance gains for the white balance setting "Overcast", one
    /// per layer, with the gain factors applied (SRS-COL-002, SRS-COL-009).
    /// </summary>
    public IReadOnlyList<double> OvercastGains => _overcastGains;

    /// <summary>
    /// The matrix <c>M</c> of section 3.3 of the SRS, nine values row by row:
    /// it converts the white-balanced layer values (first, second, third
    /// layer) to CIE XYZ with the white point D65 (X, Y, Z). It is the matrix
    /// from the colour space of the shot, linear sRGB or Adobe RGB
    /// (SRS-COL-014), to XYZ multiplied by the colour matrix of SRS-COL-003,
    /// itself multiplied from the left by the matrix of the colour mode when
    /// that is switched on and present (SRS-COL-004). The second row (values
    /// 3 to 5) gives the brightness. All steps and the preview images use this
    /// matrix, that of the main colour profile (SRS-COL-021).
    /// </summary>
    public IReadOnlyList<double> CameraToXyz => _cameraToXyz;

    /// <summary>Whether the matrix of the colour mode is part of <see cref="CameraToXyz"/>.</summary>
    public bool HasColorModeMatrix { get; }

    /// <summary>
    /// The matrix <c>M</c> for the colour profiles with the other position of
    /// the switch (SRS-COL-019): with the matrix of the colour mode when
    /// <see cref="CameraToXyz"/> is without it, and the reverse. Null when the
    /// camera data hold no usable matrix of the colour mode.
    /// </summary>
    public IReadOnlyList<double>? OtherCameraToXyz => _otherCameraToXyz;

    /// <summary>
    /// The ISO scaling <c>CaptureISO / SensorISO</c>, without unit; 1 when
    /// one of the two is missing (SRS-COL-005).
    /// </summary>
    public double IsoScaling { get; }
}
