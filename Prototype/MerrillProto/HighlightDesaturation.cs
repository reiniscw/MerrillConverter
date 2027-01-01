// Feasibility prototype - not production code.
//
// Moves very bright colours towards white, as the camera does in its own
// JPEG. This step is not part of the Kalpanika X3F Tools and no description
// of the camera's method was found. The rule below is an assumption fitted to
// measurements in ten test files: up to a brightness of about 0.56 of the
// white of the camera JPEG the colours follow from the raw data; above it the
// camera JPEG is the paler the brighter the pixel is, and white from about
// 0.96 on.
//
// The step changes raw data: where the camera JPEG is white, the colour that
// the sensor recorded is removed. The brightness above the white is kept.

using System.Diagnostics;

namespace MerrillProto;

internal static class HighlightDesaturation
{
    /// <summary>Brightness, as a share of the white of the camera JPEG, up to which the colour is left as it is.</summary>
    public static double Start { get; set; } = 0.56;

    /// <summary>Brightness, as a share of the white of the camera JPEG, from which no colour is left.</summary>
    public static double End { get; set; } = 0.96;

    /// <summary>
    /// Moves the three layer values of bright pixels towards the white of the
    /// camera JPEG or, above it, towards the grey of the same brightness.
    /// Works on the values as they are after white balance and border
    /// correction, and stores the result without the border correction again.
    /// </summary>
    public static string Apply(RawImage image, ColorData color, SpatialGain? gain)
    {
        var watch = Stopwatch.StartNew();
        int top = color.ActiveArea?[0] ?? 0, left = color.ActiveArea?[1] ?? 0;
        int width = (color.ActiveArea?[3] ?? image.Columns) - left;
        int height = (color.ActiveArea?[2] ?? image.Rows) - top;
        var data = image.Data;

        // Brightness (CIE Y) from white-balanced layer values; the weights add up to 1.
        double[] weight = [color.BmtToXyz[3], color.BmtToXyz[4], color.BmtToXyz[5]];
        var scale = new double[3];
        for (int k = 0; k < 3; k++) scale[k] = color.Gain[k] / (color.WhiteLevel[k] - color.BlackLevel[k]);

        // White of the camera JPEG in the scale of the white-balanced layer values.
        double white = ToneCurve.WhiteLevel / color.IsoScaling;

        var changedPerRow = new int[height];
        Parallel.For(0, height, row =>
        {
            int changed = 0;
            Span<double> factor = stackalloc double[3];
            Span<double> value = stackalloc double[3];
            for (int col = 0; col < width; col++)
            {
                int i = ((top + row) * image.Columns + left + col) * 3;
                double y = 0;
                for (int k = 0; k < 3; k++)
                {
                    factor[k] = scale[k] *
                        (gain is null ? 1.0 : gain.Tables[k].At((top + row + 0.5) / image.Rows, (left + col + 0.5) / image.Columns));
                    value[k] = (data[i + k] - color.BlackLevel[k]) * factor[k];
                    y += weight[k] * value[k];
                }
                double share = Math.Clamp((y / white - Start) / (End - Start), 0, 1);
                if (share <= 0) continue;

                double target = Math.Max(y, white);
                for (int k = 0; k < 3; k++)
                {
                    double result = (value[k] + share * (target - value[k])) / factor[k] + color.BlackLevel[k];
                    data[i + k] = (ushort)Math.Clamp(Math.Round(result), 0, color.WhiteLevel[k]);
                }
                changed++;
            }
            changedPerRow[row] = changed;
        });

        double part = 100.0 * changedPerRow.Sum(c => (long)c) / ((long)width * height);
        return $"from brightness {Start:0.##} to {End:0.##} of the camera's white; " +
               $"{part:0.##} % of the pixels changed, {watch.ElapsedMilliseconds} ms";
    }
}
