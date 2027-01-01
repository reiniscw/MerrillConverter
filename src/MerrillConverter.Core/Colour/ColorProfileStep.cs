namespace MerrillConverter.Core.Colour;

/// <summary>
/// Step 9 of the conversion: computes the values of the colour profiles of the
/// DNG (SRS-COL-006, SRS-COL-007, SRS-COL-009, SRS-COL-011, SRS-COL-019). The
/// fixed values of the profiles and the tone curve (<see cref="ToneCurve"/>)
/// are written by the DNG writer.
/// </summary>
public static class ColorProfileStep
{
    /// <summary>Computes the values of the colour profiles.</summary>
    /// <param name="colorValues">The colour values of the shot.</param>
    /// <param name="blueToneAdjustment">Whether the main profile has the blue tone adjustment (SRS-COL-019): whether it acts on the shot (SRS-COL-022).</param>
    /// <param name="context">The context of the conversion.</param>
    /// <exception cref="ConversionException">
    /// <see cref="CauseCode.ColorMatrixMissing"/>: the matrix <c>M</c> cannot be inverted.
    /// </exception>
    public static ColorProfile Compute(ColorValues colorValues, bool blueToneAdjustment, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(colorValues);
        ArgumentNullException.ThrowIfNull(context);

        var gains = colorValues.WhiteBalanceGains;
        bool colorMode = colorValues.HasColorModeMatrix;
        // In the order of SRS-COL-020; without a second matrix only the two profiles of the first.
        var variants = new List<ProfileVariant>(4);
        foreach (bool withColorMode in new[] { false, true })
        {
            if ((withColorMode == colorMode ? colorValues.CameraToXyz : colorValues.OtherCameraToXyz) is not { } m) continue;
            foreach (bool withBlueTones in new[] { true, false })
                variants.Add(Variant(m, withBlueTones, withColorMode));
        }
        ProfileVariant main = variants.Single(variant => variant.BlueToneAdjustment == blueToneAdjustment && variant.ColorModeMatrix == colorMode);

        return new ColorProfile(
            asShotNeutral: Reciprocals(gains),
            cameraCalibration1: Matrix3.Diagonal(Reciprocals(colorValues.OvercastGains)),
            baselineExposure: Math.Log2(colorValues.IsoScaling * gains.Min() / ToneCurve.CameraWhite),
            main: main,
            additional: [.. variants.Where(variant => variant != main)]);
    }

    private static ProfileVariant Variant(IReadOnlyList<double> m, bool blueToneAdjustment, bool colorModeMatrix) => new(
        colorMatrix1: Matrix3.Inverse(m)
            ?? throw new ConversionException(CauseCode.ColorMatrixMissing, "The colour matrix cannot be inverted."),
        forwardMatrix1: Matrix3.Multiply(Matrix3.BradfordD65ToD50, m),
        blueToneAdjustment, colorModeMatrix);

    private static double[] Reciprocals(IReadOnlyList<double> values) => [1 / values[0], 1 / values[1], 1 / values[2]];
}
