using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Colour;

/// <summary>
/// Computes the colour values of a shot from the camera data: white balance
/// gains, colour matrix and ISO scaling (SRS-COL-002 to SRS-COL-005,
/// SRS-COL-014, SRS-COL-018).
/// </summary>
public static class ColorValuesStep
{
    /// <summary>The white balance setting whose gains give <c>CameraCalibration1</c> (SRS-COL-009).</summary>
    private const string Overcast = "Overcast";

    /// <summary>
    /// The largest value of a matrix in a colour profile: a signed 32-bit
    /// numerator with the denominator 1,000,000, rounded down.
    /// </summary>
    private const double LargestProfileValue = 2147;

    /// <summary>The gain factors of SRS-COL-002, each three values, one per layer.</summary>
    private static readonly string[] GainFactors = ["SensorAdjustmentGainFact", "TempGainFact", "FNumberGainFact"];

    /// <summary>Computes the colour values.</summary>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="header">The file header; its white balance setting is used, and its colour mode when the shot data name none that the camera data know (SRS-COL-018).</param>
    /// <param name="properties">The property list with the shot data; its colour space (SRS-COL-014) and its colour mode (SRS-COL-018) are used.</param>
    /// <param name="colorModeMatrix">Whether the colour matrix of the colour mode is switched on (SRS-COL-004).</param>
    /// <param name="context">
    /// The context of the conversion. Receives the note
    /// <see cref="NoteCode.ColorModeMatrixNotAvailable"/> when the matrix of
    /// the colour mode is switched on and missing or not usable, and
    /// <see cref="NoteCode.IsoValuesNotAvailable"/> when <c>CaptureISO</c> or
    /// <c>SensorISO</c> is missing (SRS-X3F-010).
    /// </param>
    /// <exception cref="ConversionException">
    /// <see cref="CauseCode.WhiteBalanceGainsMissing"/>,
    /// <see cref="CauseCode.OvercastGainsMissing"/> or
    /// <see cref="CauseCode.ColorMatrixMissing"/>: these values are missing or
    /// cannot be used (SRS-X3F-009).
    /// </exception>
    public static ColorValues Compute(CameraData cameraData, X3fHeader header, PropertyList properties, bool colorModeMatrix, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(context);

        double[] gains = GetGains(cameraData, header.WhiteBalance)
            ?? throw new ConversionException(CauseCode.WhiteBalanceGainsMissing,
                $"The camera data hold no usable white balance gains for \"{header.WhiteBalance}\".");
        double[] overcastGains = GetGains(cameraData, Overcast)
            ?? throw new ConversionException(CauseCode.OvercastGainsMissing,
                "The camera data hold no usable white balance gains for \"Overcast\".");

        IReadOnlyList<double> colorMatrix = cameraData.GetFloatsForWhiteBalance("WhiteBalanceColorCorrections", header.WhiteBalance, 9)
            ?? throw new ConversionException(CauseCode.ColorMatrixMissing,
                $"The camera data hold no colour matrix for \"{header.WhiteBalance}\".");

        // The camera stores the matrices to the colour space that was set for the
        // shot; without an entry it counts as sRGB (SRS-COL-014).
        double[] colorSpaceToXyz = properties.IsAdobeRgb ? Matrix3.AdobeRgbToXyz : Matrix3.SrgbToXyz;
        double[] cameraToXyz = Matrix3.Multiply(colorSpaceToXyz, colorMatrix);
        if (Matrix3.Inverse(cameraToXyz) is null)
            throw new ConversionException(CauseCode.ColorMatrixMissing,
                $"The colour matrix for \"{header.WhiteBalance}\" cannot be inverted.");

        // The same with the matrix of the colour mode, for the switch and for the
        // colour profiles with that matrix (SRS-COL-004, SRS-COL-019).
        double[]? withColorMode = GetColorModeMatrix(cameraData, GetColorMode(cameraData, header, properties)) is { } modeMatrix
            ? Matrix3.Multiply(colorSpaceToXyz, Matrix3.Multiply(modeMatrix, colorMatrix))
            : null;
        if (withColorMode is not null && !FitsColorProfile(withColorMode)) withColorMode = null;
        if (colorModeMatrix && withColorMode is null) context.AddNote(NoteCode.ColorModeMatrixNotAvailable);

        double isoScaling = GetIsoScaling(cameraData, context);
        return colorModeMatrix && withColorMode is not null
            ? new ColorValues(gains, overcastGains, withColorMode, isoScaling, hasColorModeMatrix: true, otherCameraToXyz: cameraToXyz)
            : new ColorValues(gains, overcastGains, cameraToXyz, isoScaling, hasColorModeMatrix: false, otherCameraToXyz: withColorMode);
    }

    /// <summary>
    /// Whether <paramref name="m"/> can be stored as a colour profile: it can be
    /// inverted, and <c>ColorMatrix1</c> and <c>ForwardMatrix1</c> fit the number
    /// format of the DNG. The matrix of the colour mode is read for every shot;
    /// an odd one must not make the conversion fail (SRS-COL-019).
    /// </summary>
    private static bool FitsColorProfile(double[] m) =>
        Matrix3.Inverse(m) is { } inverse
        && inverse.Concat(Matrix3.Multiply(Matrix3.BradfordD65ToD50, m)).All(value => Math.Abs(value) <= LargestProfileValue);

    /// <summary>
    /// The colour mode of the shot (SRS-COL-018): the one that the shot data
    /// name, or that of the file header when the camera data hold no matrix for
    /// the first. In 5 of the private test files the two differ (section 14.4 of
    /// the concept).
    /// </summary>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="header">The file header.</param>
    /// <param name="properties">The property list with the shot data.</param>
    public static string GetColorMode(CameraData cameraData, X3fHeader header, PropertyList properties)
    {
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(properties);

        return properties["CM_DESC"] is { } mode && GetColorModeMatrix(cameraData, mode) is not null ? mode : header.ColorMode;
    }

    /// <summary>
    /// The matrix of a colour mode; null when the camera data hold none for it.
    /// The list maps the name of the colour mode to the name of its matrix, as
    /// the lists per white balance setting do.
    /// </summary>
    private static IReadOnlyList<double>? GetColorModeMatrix(CameraData cameraData, string colorMode) =>
        cameraData.GetFloatsForWhiteBalance("ColorModeCompensations", colorMode, 9);

    /// <summary>
    /// The gains for a white balance setting multiplied layer by layer by the
    /// gain factors; a factor that is missing counts as 1 (SRS-COL-002). Null
    /// when the gains are missing or a result is not a positive finite number.
    /// </summary>
    private static double[]? GetGains(CameraData cameraData, string whiteBalance)
    {
        if (cameraData.GetFloatsForWhiteBalance("WhiteBalanceGains", whiteBalance, 3) is not { } baseGains) return null;

        double[] gains = [.. baseGains];
        foreach (string factorName in GainFactors)
        {
            if (cameraData.GetFloats(factorName, 3) is not { } factor) continue;
            for (int layer = 0; layer < 3; layer++) gains[layer] *= factor[layer];
        }
        return gains.All(gain => double.IsFinite(gain) && gain > 0) ? gains : null;
    }

    /// <summary>
    /// <c>CaptureISO / SensorISO</c>; 1 with the note "ISO values not
    /// available" when one of them is missing or is not a positive number
    /// (SRS-COL-005).
    /// </summary>
    private static double GetIsoScaling(CameraData cameraData, StepContext context)
    {
        if (cameraData.GetFloat("CaptureISO") is { } captureIso && cameraData.GetFloat("SensorISO") is { } sensorIso &&
            double.IsFinite(captureIso) && double.IsFinite(sensorIso) && captureIso > 0 && sensorIso > 0)
            return captureIso / sensorIso;

        context.AddNote(NoteCode.IsoValuesNotAvailable);
        return 1;
    }
}
