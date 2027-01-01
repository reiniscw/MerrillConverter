// Feasibility prototype - not production code.
//
// Takes colour out of deep shadows, as the camera does in its own JPEG.
// This step is not part of the Kalpanika X3F Tools and no description of the
// camera's method was found. The curve below is an assumption fitted to
// measurements: the colourfulness of the camera JPEG relative to Adobe's
// rendering of the DNG, by brightness, in the 20 test files. Adobe's rendering
// depends on the tone curve; the values below belong to the tone curve of the
// camera JPEG that the DNG carries (see ToneCurve.cs). With Adobe's own curve
// the fit was 0.07, 0.2 and 0.3.

using System.Diagnostics;

namespace MerrillProto;

internal static class ShadowDesaturation
{
    /// <summary>Linear brightness (ISO applied, 1 = white) from which the colour is left as it is.</summary>
    public static double FullColourLevel { get; set; } = 0.115;

    /// <summary>Share of the colour that is taken out per halving of the brightness below that level.</summary>
    public static double LossPerStop { get; set; } = 0.16;

    /// <summary>Smallest share of the colour that is kept. Below about 0.006 nothing was measured.</summary>
    public static double Floor { get; set; } = 0.35;

    private const int Block = 4;

    /// <summary>
    /// Moves the three layer values of dark pixels towards the grey of the
    /// same brightness. Works on the values as they are after white balance
    /// and border correction, and stores the result without the border
    /// correction again.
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

        double GainAt(int layer, double row, double column) =>
            gain is null ? 1.0 : gain.Tables[layer].At((top + row) / image.Rows, (left + column) / image.Columns);

        // Brightness of each 4x4 block, so that the noise of single pixels
        // does not decide how much colour is kept.
        int blockColumns = (width + Block - 1) / Block, blockRows = (height + Block - 1) / Block;
        var level = new float[blockColumns * blockRows];
        Parallel.For(0, blockRows, by =>
        {
            for (int bx = 0; bx < blockColumns; bx++)
            {
                var sum = new double[3];
                int count = 0;
                for (int row = by * Block; row < Math.Min(height, (by + 1) * Block); row++)
                    for (int col = bx * Block; col < Math.Min(width, (bx + 1) * Block); col++, count++)
                    {
                        int i = ((top + row) * image.Columns + left + col) * 3;
                        sum[0] += data[i]; sum[1] += data[i + 1]; sum[2] += data[i + 2];
                    }
                double y = 0;
                for (int k = 0; k < 3; k++)
                    y += weight[k] * (sum[k] / count - color.BlackLevel[k]) * scale[k] *
                         GainAt(k, by * Block + Block / 2.0, bx * Block + Block / 2.0);
                level[by * blockColumns + bx] = (float)(y * color.IsoScaling);
            }
        });

        // Share of the colour to keep, from the brightness of the 3x3 blocks around.
        var keep = new float[level.Length];
        Parallel.For(0, blockRows, by =>
        {
            for (int bx = 0; bx < blockColumns; bx++)
            {
                double sum = 0;
                int count = 0;
                for (int y = Math.Max(0, by - 1); y <= Math.Min(blockRows - 1, by + 1); y++)
                    for (int x = Math.Max(0, bx - 1); x <= Math.Min(blockColumns - 1, bx + 1); x++, count++)
                        sum += level[y * blockColumns + x];
                double mean = sum / count;
                keep[by * blockColumns + bx] = mean <= 0
                    ? (float)Floor
                    : (float)Math.Clamp(1 + LossPerStop * Math.Log2(mean / FullColourLevel), Floor, 1);
            }
        });

        var changedPerRow = new int[height];
        Parallel.For(0, height, row =>
        {
            // Position between the block centres.
            double fy = Math.Clamp((row + 0.5) / Block - 0.5, 0, blockRows - 1);
            int y0 = (int)fy, y1 = Math.Min(y0 + 1, blockRows - 1);
            double ty = fy - y0;
            int changed = 0;
            Span<double> factor = stackalloc double[3];
            Span<double> value = stackalloc double[3];
            for (int col = 0; col < width; col++)
            {
                double fx = Math.Clamp((col + 0.5) / Block - 0.5, 0, blockColumns - 1);
                int x0 = (int)fx, x1 = Math.Min(x0 + 1, blockColumns - 1);
                double tx = fx - x0;
                double share =
                    (1 - ty) * ((1 - tx) * keep[y0 * blockColumns + x0] + tx * keep[y0 * blockColumns + x1]) +
                    ty * ((1 - tx) * keep[y1 * blockColumns + x0] + tx * keep[y1 * blockColumns + x1]);
                if (share >= 0.999) continue;

                int i = ((top + row) * image.Columns + left + col) * 3;
                double y = 0;
                for (int k = 0; k < 3; k++)
                {
                    factor[k] = scale[k] * GainAt(k, row + 0.5, col + 0.5);
                    value[k] = (data[i + k] - color.BlackLevel[k]) * factor[k];
                    y += weight[k] * value[k];
                }
                for (int k = 0; k < 3; k++)
                {
                    double result = (y + share * (value[k] - y)) / factor[k] + color.BlackLevel[k];
                    data[i + k] = (ushort)Math.Clamp(Math.Round(result), 0, 65535);
                }
                changed++;
            }
            changedPerRow[row] = changed;
        });

        double part = 100.0 * changedPerRow.Sum(c => (long)c) / ((long)width * height);
        return $"below brightness {FullColourLevel:0.###}, {LossPerStop:0.##} per stop, at least {Floor:0.##} kept; " +
               $"{part:0.#} % of the pixels changed, {watch.ElapsedMilliseconds} ms";
    }
}
