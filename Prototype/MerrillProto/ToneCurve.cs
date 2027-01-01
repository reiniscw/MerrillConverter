// Feasibility prototype - not production code.
//
// Tone curve of the camera's own JPEG, measured on neutral image areas of ten
// test files (DP1 Merrill and DP2 Merrill, ISO 100 to 400): the JPEG value by
// the white-balanced raw level. Stored in the DNG as the default tone curve of
// the embedded profile, so that the DNG opens as bright as the camera image.
// The curve is an own measurement; it is not part of the Kalpanika X3F Tools.

namespace MerrillProto;

internal static class ToneCurve
{
    /// <summary>
    /// White-balanced raw level (ISO applied, as in the colour conversion of
    /// the Kalpanika X3F Tools) at which the camera JPEG reaches white.
    /// </summary>
    public const double WhiteLevel = 0.6;

    /// <summary>
    /// Pairs of input and output, both linear: the input is the raw level
    /// divided by <see cref="WhiteLevel"/>, the output the JPEG value decoded
    /// with the sRGB curve.
    /// </summary>
    public static readonly float[] Points =
    [
        0.00000f, 0.00000f, 0.00388f, 0.00138f, 0.00434f, 0.00163f, 0.00487f, 0.00187f, 0.00545f, 0.00213f,
        0.00610f, 0.00241f, 0.00684f, 0.00270f, 0.00766f, 0.00305f, 0.00857f, 0.00346f, 0.00960f, 0.00395f,
        0.01076f, 0.00454f, 0.01205f, 0.00519f, 0.01349f, 0.00593f, 0.01511f, 0.00686f, 0.01692f, 0.00801f,
        0.01896f, 0.00947f, 0.02123f, 0.01130f, 0.02378f, 0.01346f, 0.02663f, 0.01603f, 0.02983f, 0.01912f,
        0.03341f, 0.02311f, 0.03741f, 0.02819f, 0.04190f, 0.03416f, 0.04693f, 0.04134f, 0.05257f, 0.04990f,
        0.05887f, 0.06013f, 0.06594f, 0.07250f, 0.07385f, 0.08706f, 0.08271f, 0.10421f, 0.09264f, 0.12434f,
        0.10375f, 0.14748f, 0.11621f, 0.17418f, 0.13015f, 0.20547f, 0.14577f, 0.23983f, 0.16326f, 0.27553f,
        0.18285f, 0.31524f, 0.20479f, 0.36228f, 0.22937f, 0.41337f, 0.25689f, 0.46335f, 0.28772f, 0.52297f,
        0.36092f, 0.59500f, 0.40423f, 0.65899f, 0.45273f, 0.72352f, 0.50706f, 0.79694f, 0.56791f, 0.85771f,
        0.63606f, 0.90024f, 0.71238f, 0.93408f, 0.79787f, 0.96746f, 0.89361f, 0.99138f, 1.00000f, 1.00000f,
    ];
}
