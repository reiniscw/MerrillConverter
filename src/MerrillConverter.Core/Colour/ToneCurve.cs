namespace MerrillConverter.Core.Colour;

/// <summary>One point of the tone curve: input and output, both linear, from 0 to 1.</summary>
/// <param name="Input">The white-balanced layer value multiplied by the ISO scaling and divided by the camera white.</param>
/// <param name="Output">The value of the camera image, decoded with the sRGB curve.</param>
public readonly record struct ToneCurvePoint(float Input, float Output);

/// <summary>
/// The tone curve of the camera image (appendix A of the SRS): the data of
/// <c>ProfileToneCurve</c> (SRS-COL-010) and of the rendering of the preview
/// images (SRS-PRV-007). The values are 32-bit floating-point numbers, the
/// number format of <c>ProfileToneCurve</c>.
/// </summary>
public static class ToneCurve
{
    /// <summary>
    /// The camera white: the white-balanced layer value, multiplied by the ISO
    /// scaling, at which the camera image reaches white (section 1.2 of the SRS).
    /// </summary>
    public const double CameraWhite = 0.6;

    private static readonly ToneCurvePoint[] PointArray =
    [
        new(0.00000f, 0.00000f), new(0.00388f, 0.00138f), new(0.00434f, 0.00163f), new(0.00487f, 0.00187f), new(0.00545f, 0.00213f),
        new(0.00610f, 0.00241f), new(0.00684f, 0.00270f), new(0.00766f, 0.00305f), new(0.00857f, 0.00346f), new(0.00960f, 0.00395f),
        new(0.01076f, 0.00454f), new(0.01205f, 0.00519f), new(0.01349f, 0.00593f), new(0.01511f, 0.00686f), new(0.01692f, 0.00801f),
        new(0.01896f, 0.00947f), new(0.02123f, 0.01130f), new(0.02378f, 0.01346f), new(0.02663f, 0.01603f), new(0.02983f, 0.01912f),
        new(0.03341f, 0.02311f), new(0.03741f, 0.02819f), new(0.04190f, 0.03416f), new(0.04693f, 0.04134f), new(0.05257f, 0.04990f),
        new(0.05887f, 0.06013f), new(0.06594f, 0.07250f), new(0.07385f, 0.08706f), new(0.08271f, 0.10421f), new(0.09264f, 0.12434f),
        new(0.10375f, 0.14748f), new(0.11621f, 0.17418f), new(0.13015f, 0.20547f), new(0.14577f, 0.23983f), new(0.16326f, 0.27553f),
        new(0.18285f, 0.31524f), new(0.20479f, 0.36228f), new(0.22937f, 0.41337f), new(0.25689f, 0.46335f), new(0.28772f, 0.52297f),
        new(0.36092f, 0.59500f), new(0.40423f, 0.65899f), new(0.45273f, 0.72352f), new(0.50706f, 0.79694f), new(0.56791f, 0.85771f),
        new(0.63606f, 0.90024f), new(0.71238f, 0.93408f), new(0.79787f, 0.96746f), new(0.89361f, 0.99138f), new(1.00000f, 1.00000f),
    ];

    /// <summary>The 50 points in the order of appendix A, with increasing input.</summary>
    public static IReadOnlyList<ToneCurvePoint> Points { get; } = Array.AsReadOnly(PointArray);
}
