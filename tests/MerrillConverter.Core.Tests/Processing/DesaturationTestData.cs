using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>
/// Data of the tests of both desaturations, and the calculation of
/// SRS-PRC-019 to SRS-PRC-024 by hand, written straight from the SRS.
/// </summary>
internal static class DesaturationTestData
{
    /// <summary>The weights of the brightness (second row of <c>M</c>); they add up to 1.</summary>
    public static readonly double[] Weights = [0.25, 0.5, 0.25];

    /// <summary>Black level 0 and white level 4095: a normalised value is the stored value divided by 4095.</summary>
    public static readonly BlackAndWhiteLevel PlainLevels = new([0, 0, 0], [4095, 4095, 4095]);

    /// <summary>Colour values with the given gains and ISO scaling; <c>M</c> has <see cref="Weights"/> as its second row.</summary>
    public static ColorValues ShotColour(double isoScaling = 1, double[]? gains = null) =>
        new(gains ?? [1, 1, 1], [1, 1, 1], [0.4, 0.35, 0.25, Weights[0], Weights[1], Weights[2], 0.05, 0.15, 0.8], isoScaling);

    /// <summary>An image in which every pixel holds the same three layer values.</summary>
    public static RawImage Uniform(int width, int height, int first, int second, int third)
    {
        var image = new RawImage(width, height);
        for (int i = 0; i < image.Data.Length; i += 3)
        {
            image.Data[i] = (ushort)first;
            image.Data[i + 1] = (ushort)second;
            image.Data[i + 2] = (ushort)third;
        }
        return image;
    }

    /// <summary>Border correction tables of 2 x 2 points; each layer gets the factors of its four corners (top left, top right, bottom left, bottom right).</summary>
    public static BorderCorrectionTables Tables(double[] first, double[] second, double[] third) =>
        new([new BorderCorrectionTable(2, 2, first), new BorderCorrectionTable(2, 2, second), new BorderCorrectionTable(2, 2, third)]);

    /// <summary>The whole stored image as its rectangle.</summary>
    public static PixelRectangle Whole(RawImage image) => new(0, 0, image.Width, image.Height);

    private static double Correction(BorderCorrectionTables? tables, int layer, double x, double y, RawImage image) =>
        tables?.Layers[layer].Interpolate(x / image.Width, y / image.Height) ?? 1.0;

    /// <summary>The factor that turns a stored value minus black into the white-balanced, border-corrected value.</summary>
    private static double Factor(BlackAndWhiteLevel levels, ColorValues colour, BorderCorrectionTables? tables, int layer,
        double x, double y, RawImage image) =>
        colour.WhiteBalanceGains[layer] / (levels.WhiteLevel[layer] - levels.BlackLevel[layer]) * Correction(tables, layer, x, y, image);

    /// <summary>
    /// The white-balanced, border-corrected values that the desaturation of
    /// dark tones gives each pixel of the area, by hand from SRS-PRC-019 to
    /// SRS-PRC-021; NaN for a pixel that stays unchanged. Positions: the
    /// border correction of a block is taken 2 pixels right of and below its
    /// top left corner, that of a pixel at its centre; the centre of block
    /// <c>b</c> is pixel position <c>4 b + 1.5</c>.
    /// </summary>
    public static double[] DarkTones(RawImage image, BlackAndWhiteLevel levels, ColorValues colour, PixelRectangle area,
        BorderCorrectionTables? tables) => DarkTones(image, levels, colour, area, tables, out _);

    /// <summary>As the overload without <paramref name="pixelShares"/>; also gives the share of each pixel of the area, row by row.</summary>
    public static double[] DarkTones(RawImage image, BlackAndWhiteLevel levels, ColorValues colour, PixelRectangle area,
        BorderCorrectionTables? tables, out double[] pixelShares)
    {
        int columns = (area.Width + 3) / 4, rows = (area.Height + 3) / 4;
        var level = new double[columns * rows];
        for (int by = 0; by < rows; by++)
            for (int bx = 0; bx < columns; bx++)
            {
                double y = 0;
                for (int k = 0; k < 3; k++)
                {
                    double sum = 0;
                    int count = 0;
                    for (int row = 4 * by; row < Math.Min(area.Height, 4 * by + 4); row++)
                        for (int column = 4 * bx; column < Math.Min(area.Width, 4 * bx + 4); column++, count++)
                            sum += image.Data[((area.Top + row) * image.Width + area.Left + column) * 3 + k];
                    y += Weights[k] * (sum / count - levels.BlackLevel[k]) *
                         Factor(levels, colour, tables, k, area.Left + 4 * bx + 2, area.Top + 4 * by + 2, image);
                }
                level[by * columns + bx] = y * colour.IsoScaling;
            }

        var share = new double[level.Length];
        for (int by = 0; by < rows; by++)
            for (int bx = 0; bx < columns; bx++)
            {
                var around = new List<double>();
                for (int y = Math.Max(0, by - 1); y <= Math.Min(rows - 1, by + 1); y++)
                    for (int x = Math.Max(0, bx - 1); x <= Math.Min(columns - 1, bx + 1); x++)
                        around.Add(level[y * columns + x]);
                double l = around.Average();
                share[by * columns + bx] = l <= 0 ? 0.35 : Math.Clamp(1 + 0.16 * Math.Log2(l / 0.115), 0.35, 1);
            }

        var result = new double[area.Width * area.Height * 3];
        pixelShares = new double[area.Width * area.Height];
        for (int row = 0; row < area.Height; row++)
        {
            double fy = Math.Clamp((row - 1.5) / 4, 0, rows - 1);
            int y0 = (int)fy, y1 = Math.Min(y0 + 1, rows - 1);
            for (int column = 0; column < area.Width; column++)
            {
                double fx = Math.Clamp((column - 1.5) / 4, 0, columns - 1);
                int x0 = (int)fx, x1 = Math.Min(x0 + 1, columns - 1);
                double s = (1 - (fy - y0)) * ((1 - (fx - x0)) * share[y0 * columns + x0] + (fx - x0) * share[y0 * columns + x1]) +
                           (fy - y0) * ((1 - (fx - x0)) * share[y1 * columns + x0] + (fx - x0) * share[y1 * columns + x1]);
                pixelShares[row * area.Width + column] = s;
                var v = Values(image, levels, colour, tables, area.Left + column, area.Top + row);
                double brightness = Brightness(v);
                for (int k = 0; k < 3; k++)
                    result[(row * area.Width + column) * 3 + k] = s >= 0.999 ? double.NaN : brightness + s * (v[k] - brightness);
            }
        }
        return result;
    }

    /// <summary>
    /// The white-balanced, border-corrected values that the highlight
    /// desaturation gives each pixel of the area, by hand from SRS-PRC-022
    /// and SRS-PRC-023 before the limit to the white level; NaN for a pixel
    /// that stays unchanged.
    /// </summary>
    public static double[] Highlights(RawImage image, BlackAndWhiteLevel levels, ColorValues colour, PixelRectangle area,
        BorderCorrectionTables? tables)
    {
        var result = new double[area.Width * area.Height * 3];
        for (int row = 0; row < area.Height; row++)
            for (int column = 0; column < area.Width; column++)
            {
                var v = Values(image, levels, colour, tables, area.Left + column, area.Top + row);
                double y = Brightness(v);
                double share = Math.Clamp((y * colour.IsoScaling / 0.6 - 0.56) / (0.96 - 0.56), 0, 1);
                double target = Math.Max(y, 0.6 / colour.IsoScaling);
                for (int k = 0; k < 3; k++)
                    result[(row * area.Width + column) * 3 + k] = share > 0 ? v[k] + share * (target - v[k]) : double.NaN;
            }
        return result;
    }

    /// <summary>The stored value of a white-balanced, border-corrected value, before rounding.</summary>
    public static double Stored(double value, BlackAndWhiteLevel levels, ColorValues colour, BorderCorrectionTables? tables,
        int layer, int x, int y, RawImage image) =>
        value / Factor(levels, colour, tables, layer, x + 0.5, y + 0.5, image) + levels.BlackLevel[layer];

    /// <summary>A stored value as a white-balanced, border-corrected value (the way back of SRS-PRC-024).</summary>
    public static double Corrected(int stored, BlackAndWhiteLevel levels, ColorValues colour, BorderCorrectionTables? tables,
        int layer, int x, int y, RawImage image) =>
        (stored - levels.BlackLevel[layer]) * Factor(levels, colour, tables, layer, x + 0.5, y + 0.5, image);

    /// <summary>The size of one step of the stored value of a layer as a white-balanced, border-corrected value.</summary>
    public static double Step(BlackAndWhiteLevel levels, ColorValues colour, BorderCorrectionTables? tables,
        int layer, int x, int y, RawImage image) =>
        Factor(levels, colour, tables, layer, x + 0.5, y + 0.5, image);

    private static double[] Values(RawImage image, BlackAndWhiteLevel levels, ColorValues colour, BorderCorrectionTables? tables, int x, int y)
    {
        var v = new double[3];
        for (int k = 0; k < 3; k++)
            v[k] = Corrected(image.Data[(y * image.Width + x) * 3 + k], levels, colour, tables, k, x, y, image);
        return v;
    }

    private static double Brightness(double[] v) => Weights[0] * v[0] + Weights[1] * v[1] + Weights[2] * v[2];
}
