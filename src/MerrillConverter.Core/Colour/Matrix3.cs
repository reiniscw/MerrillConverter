namespace MerrillConverter.Core.Colour;

/// <summary>
/// 3 x 3 matrices as nine values row by row (index <c>3 * row + column</c>),
/// and the constant matrices of the colour calculation. The constants are
/// those of the prototype, so that the results agree with the reference DNGs
/// (decision of the project owner); the prototype does not know
/// <see cref="AdobeRgbToXyz"/> and <see cref="ProPhotoToXyz"/>.
/// </summary>
internal static class Matrix3
{
    /// <summary>Below this absolute determinant a matrix counts as not invertible (as in the prototype).</summary>
    private const double SmallestDeterminant = 1e-12;

    /// <summary>From linear sRGB to CIE XYZ, white point D65.</summary>
    public static readonly double[] SrgbToXyz =
    [
        0.4124, 0.3576, 0.1805,
        0.2126, 0.7152, 0.0722,
        0.0193, 0.1192, 0.9505,
    ];

    /// <summary>From CIE XYZ, white point D65, to linear sRGB, for the preview images and the histogram.</summary>
    public static readonly double[] XyzToSrgb =
    [
        +3.2406, -1.5372, -0.4986,
        -0.9689, +1.8758, +0.0415,
        +0.0557, -0.2040, +1.0570,
    ];

    /// <summary>From linear Adobe RGB (1998) to CIE XYZ, white point D65 (SRS-COL-014).</summary>
    public static readonly double[] AdobeRgbToXyz =
    [
        0.57667, 0.18556, 0.18823,
        0.29734, 0.62736, 0.07529,
        0.02703, 0.07069, 0.99134,
    ];

    /// <summary>Bradford adaptation of CIE XYZ from D65 to D50.</summary>
    public static readonly double[] BradfordD65ToD50 =
    [
        +1.0478112, +0.0228866, -0.0501270,
        +0.0295424, +0.9904844, -0.0170491,
        -0.0092345, +0.0150436, +0.7521316,
    ];

    /// <summary>From linear ProPhoto RGB to CIE XYZ, white point D50 (appendix C of the SRS).</summary>
    public static readonly double[] ProPhotoToXyz =
    [
        0.79767, 0.13519, 0.03135,
        0.28804, 0.71187, 0.00009,
        0.00000, 0.00000, 0.82521,
    ];

    /// <summary>The product <paramref name="a"/> times <paramref name="b"/>.</summary>
    public static double[] Multiply(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        var product = new double[9];
        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
                product[3 * row + column] =
                    a[3 * row] * b[column] + a[3 * row + 1] * b[3 + column] + a[3 * row + 2] * b[6 + column];
        return product;
    }

    /// <summary>A diagonal matrix with the three values on its diagonal.</summary>
    public static double[] Diagonal(IReadOnlyList<double> values) =>
        [values[0], 0, 0, 0, values[1], 0, 0, 0, values[2]];

    /// <summary>The inverse matrix, or null when the matrix is not invertible or holds a value that is not finite.</summary>
    public static double[]? Inverse(IReadOnlyList<double> m)
    {
        double a = m[0], b = m[1], c = m[2], d = m[3], e = m[4], f = m[5], g = m[6], h = m[7], i = m[8];
        double determinant = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
        if (!double.IsFinite(determinant) || Math.Abs(determinant) < SmallestDeterminant) return null;
        return
        [
            (e * i - f * h) / determinant, (c * h - b * i) / determinant, (b * f - c * e) / determinant,
            (f * g - d * i) / determinant, (a * i - c * g) / determinant, (c * d - a * f) / determinant,
            (d * h - e * g) / determinant, (b * g - a * h) / determinant, (a * e - b * d) / determinant,
        ];
    }
}
