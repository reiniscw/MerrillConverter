using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Tests.Preview;

/// <summary>Builds the data of the tests of the preview images.</summary>
internal static class PreviewTestData
{
    /// <summary>The matrix from XYZ to linear sRGB of the prototype, which the renderer uses.</summary>
    public static readonly double[] XyzToSrgb =
    [
        +3.2406, -1.5372, -0.4986,
        -0.9689, +1.8758, +0.0415,
        +0.0557, -0.2040, +1.0570,
    ];

    /// <summary>A raw image whose pixel (x, y) holds the three values of <paramref name="pixel"/>.</summary>
    public static RawImage CreateImage(int width, int height, Func<int, int, (int, int, int)> pixel)
    {
        var image = new RawImage(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var (first, second, third) = pixel(x, y);
                int i = (y * width + x) * 3;
                image.Data[i] = checked((ushort)first);
                image.Data[i + 1] = checked((ushort)second);
                image.Data[i + 2] = checked((ushort)third);
            }
        return image;
    }

    /// <summary>
    /// Colour values whose matrix <c>M</c> is chosen so that the matrix from
    /// the white-balanced layer values to linear sRGB, the matrix from XYZ to
    /// sRGB multiplied by <c>M</c>, is <paramref name="toSrgb"/>.
    /// </summary>
    public static ColorValues CreateColors(double[] gains, double isoScaling, double[] toSrgb) =>
        new(gains, [1, 1, 1], Multiply(Inverse(XyzToSrgb), toSrgb), isoScaling);

    /// <summary>Border correction tables with the same factor at every point.</summary>
    public static BorderCorrectionTables ConstantTables(double factor)
    {
        var table = new BorderCorrectionTable(2, 2, [factor, factor, factor, factor]);
        return new BorderCorrectionTables([table, table, table]);
    }

    public static double[] Multiply(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        var product = new double[9];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                product[3 * i + j] = a[3 * i] * b[j] + a[3 * i + 1] * b[3 + j] + a[3 * i + 2] * b[6 + j];
        return product;
    }

    public static double[] Inverse(IReadOnlyList<double> m)
    {
        double a = m[0], b = m[1], c = m[2], d = m[3], e = m[4], f = m[5], g = m[6], h = m[7], i = m[8];
        double determinant = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
        return
        [
            (e * i - f * h) / determinant, (c * h - b * i) / determinant, (b * f - c * e) / determinant,
            (f * g - d * i) / determinant, (a * i - c * g) / determinant, (c * d - a * f) / determinant,
            (d * h - e * g) / determinant, (b * g - a * h) / determinant, (a * e - b * d) / determinant,
        ];
    }
}
