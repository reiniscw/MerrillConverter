using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using static MerrillConverter.Core.Tests.Preview.PreviewTestData;

namespace MerrillConverter.Core.Tests.Preview;

/// <summary>
/// Test helper (section 8 of the test concept): a simple computation of a
/// preview image, step by step after sections 3.5 and appendix C of the SRS
/// and apart from the product. It also knows the way of the prototype, which
/// applied the tone curve to each of red, green and blue: with it, the helper
/// is checked against the preview images of the reference DNGs.
/// </summary>
internal static class PreviewCalculation
{
    /// <summary>The Bradford matrix from D65 to D50, and linear ProPhoto RGB to XYZ (D50) (appendix C).</summary>
    private static readonly double[] BradfordD65ToD50 = [1.0478112, 0.0228866, -0.0501270, 0.0295424, 0.9904844, -0.0170491, -0.0092345, 0.0150436, 0.7521316];
    private static readonly double[] ProPhotoToXyzD50 = [0.79767, 0.13519, 0.03135, 0.28804, 0.71187, 0.00009, 0, 0, 0.82521];

    /// <summary>
    /// Linear ProPhoto RGB (D50) to CIE XYZ (D65): with it as <c>M</c>, white
    /// balance gains of 1 and ISO scaling 1, the normalised layer values are
    /// the linear ProPhoto RGB values.
    /// </summary>
    public static readonly double[] ProPhotoToXyzD65 = Multiply(Inverse(BradfordD65ToD50), ProPhotoToXyzD50);

    /// <summary>The 8-bit values of the active area reduced by <paramref name="factor"/>.</summary>
    /// <param name="perChannel">True for the tone curve of the prototype, false for that of SRS-PRV-016.</param>
    public static byte[] Render(ushort[] data, int imageWidth, PixelRectangle area, IReadOnlyList<double> black, IReadOnlyList<double> white,
        IReadOnlyList<double> gains, IReadOnlyList<double> cameraToXyz, double isoScaling, BorderCorrectionTables? tables, int factor, bool perChannel)
    {
        int imageHeight = data.Length / 3 / imageWidth, width = area.Width / factor, height = area.Height / factor;
        double limit = gains.Min() * isoScaling;
        double[] toSrgb = Multiply(XyzToSrgb, cameraToXyz), toProPhoto = Multiply(Inverse(ProPhotoToXyzD65), cameraToXyz);
        double[] proPhotoToSrgb = Multiply(XyzToSrgb, ProPhotoToXyzD65);
        var pixels = new byte[width * height * 3];
        Parallel.For(0, height, y =>
        {
            for (int x = 0; x < width; x++)
            {
                var value = new double[3];
                for (int k = 0; k < 3; k++)
                {
                    double sum = 0;
                    for (int r = 0; r < factor; r++)
                        for (int c = 0; c < factor; c++)
                            sum += data[((area.Top + y * factor + r) * imageWidth + area.Left + x * factor + c) * 3 + k];
                    double normalised = (sum / (factor * factor) - black[k]) / (white[k] - black[k]);
                    double correction = tables?.Layers[k].Interpolate(
                        (area.Left + (x + 0.5) * factor) / imageWidth, (area.Top + (y + 0.5) * factor) / imageHeight) ?? 1;
                    value[k] = Math.Min(normalised * correction * gains[k] * isoScaling, limit);
                }

                double[] linear;
                if (perChannel) linear = [.. Apply(toSrgb, value).Select(channel => Curve(channel / 0.6))];
                else linear = Apply(proPhotoToSrgb, KeepHue([.. Apply(toProPhoto, value).Select(channel => channel / 0.6)]));
                for (int c = 0; c < 3; c++) pixels[(y * width + x) * 3 + c] = Encode(linear[c]);
            }
        });
        return pixels;
    }

    /// <summary>The tone curve with the hue kept, by way of the HSV model: hue, then the curve for value and for the smallest value.</summary>
    private static double[] KeepHue(double[] rgb)
    {
        rgb = [.. rgb.Select(value => Math.Min(Math.Max(value, 0), 1))];
        // From the largest to the smallest value.
        int[] order = [.. Enumerable.Range(0, 3).OrderByDescending(k => rgb[k])];
        double high = rgb[order[0]], middle = rgb[order[1]], low = rgb[order[2]];
        var result = new double[3];
        result[order[0]] = Curve(high);
        result[order[2]] = Curve(low);
        double place = high > low ? (middle - low) / (high - low) : 0;
        result[order[1]] = place * result[order[0]] + (1 - place) * result[order[2]];
        return result;
    }

    /// <summary>The tone curve of appendix A, linear between its points.</summary>
    private static double Curve(double input)
    {
        if (input <= 0) return 0;
        if (input >= 1) return 1;
        var points = Core.Colour.ToneCurve.Points;
        int next = 1;
        while (points[next].Input <= input) next++;
        var (a, b) = (points[next - 1], points[next]);
        return a.Output + ((double)b.Output - a.Output) * (input - a.Input) / ((double)b.Input - a.Input);
    }

    private static byte Encode(double linear)
    {
        linear = Math.Min(Math.Max(linear, 0), 1);
        return (byte)Math.Round(255 * (linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055));
    }

    private static double[] Apply(double[] m, double[] v) =>
        [.. Enumerable.Range(0, 3).Select(row => m[3 * row] * v[0] + m[3 * row + 1] * v[1] + m[3 * row + 2] * v[2])];
}
