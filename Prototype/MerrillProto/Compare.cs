// Feasibility prototype - not production code.
//
// Diagnostic: compares the raw data with a reduced copy of the JPEG that the
// camera embedded, to find out where the colours of the conversion deviate.

using System.Buffers.Binary;

namespace MerrillProto;

internal static class Compare
{
    private const int Cell = 12; // cell size in pixels of the reduced JPEG copy

    /// <summary>If set, the bright grey cells are appended to this file.</summary>
    public static string? CsvPath { get; set; }
    public static string CsvLabel { get; set; } = "";

    private sealed record CellData(double X, double Y, double[] Raw, double[] Jpeg, double[] JpegEncoded);

    /// <summary>Reads an uncompressed 24-bit BMP as RGB bytes, top row first.</summary>
    private static (int Width, int Height, byte[] Rgb) ReadBmp(string path)
    {
        byte[] d = File.ReadAllBytes(path);
        int offset = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(10));
        int width = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(18));
        int height = BinaryPrimitives.ReadInt32LittleEndian(d.AsSpan(22));
        if (BinaryPrimitives.ReadInt16LittleEndian(d.AsSpan(28)) != 24) throw new InvalidDataException("Not a 24-bit BMP.");
        bool bottomUp = height > 0;
        height = Math.Abs(height);
        int stride = (width * 3 + 3) & ~3;
        var rgb = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
        {
            int source = offset + (bottomUp ? height - 1 - y : y) * stride;
            for (int x = 0; x < width; x++)
            {
                rgb[(y * width + x) * 3] = d[source + x * 3 + 2];
                rgb[(y * width + x) * 3 + 1] = d[source + x * 3 + 1];
                rgb[(y * width + x) * 3 + 2] = d[source + x * 3];
            }
        }
        return (width, height, rgb);
    }

    private static double SrgbToLinear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

    private static double Median(IEnumerable<double> values)
    {
        var s = values.Order().ToArray();
        return s.Length == 0 ? double.NaN : s[s.Length / 2];
    }

    public static void Run(RawImage image, ColorData color, SpatialGain? gain, string bmpPath)
    {
        var (width, height, rgb) = ReadBmp(bmpPath);
        int top = color.ActiveArea?[0] ?? 0, left = color.ActiveArea?[1] ?? 0;
        int activeRows = (color.ActiveArea?[2] ?? image.Rows) - top, activeColumns = (color.ActiveArea?[3] ?? image.Columns) - left;
        double scale = (double)activeColumns / width; // raw pixels per pixel of the copy

        var cells = new List<CellData>();
        for (int cy = 0; cy + Cell <= height; cy += Cell)
            for (int cx = 0; cx + Cell <= width; cx += Cell)
            {
                // JPEG: mean and spread of the encoded values.
                var sum = new double[3];
                var sumSq = new double[3];
                var linear = new double[3];
                bool clipped = false;
                for (int y = cy; y < cy + Cell; y++)
                    for (int x = cx; x < cx + Cell; x++)
                        for (int k = 0; k < 3; k++)
                        {
                            double v = rgb[(y * width + x) * 3 + k];
                            if (v > 245 || v < 12) clipped = true;
                            sum[k] += v; sumSq[k] += v * v;
                            linear[k] += SrgbToLinear(v / 255.0);
                        }
                int n = Cell * Cell;
                bool flat = true;
                var encoded = new double[3];
                for (int k = 0; k < 3; k++)
                {
                    encoded[k] = sum[k] / n;
                    double deviation = Math.Sqrt(Math.Max(0, sumSq[k] / n - encoded[k] * encoded[k]));
                    if (deviation > 6) flat = false;
                    linear[k] /= n;
                }
                if (clipped || !flat) continue;

                // Raw: mean of the same area, black subtracted, normalised,
                // border correction applied.
                int r0 = top + (int)(cy * scale), r1 = top + (int)((cy + Cell) * scale);
                int c0 = left + (int)(cx * scale), c1 = left + (int)((cx + Cell) * scale);
                var raw = new double[3];
                bool rawClipped = false;
                for (int r = r0; r < r1; r++)
                    for (int c = c0; c < c1; c++)
                        for (int k = 0; k < 3; k++)
                        {
                            ushort v = image.Data[(r * image.Columns + c) * 3 + k];
                            if (v >= color.WhiteLevel[k] - 50) rawClipped = true;
                            raw[k] += v;
                        }
                if (rawClipped) continue;
                double rowRelative = (r0 + r1) / 2.0 / image.Rows, columnRelative = (c0 + c1) / 2.0 / image.Columns;
                for (int k = 0; k < 3; k++)
                {
                    raw[k] = (raw[k] / ((r1 - r0) * (c1 - c0)) - color.BlackLevel[k]) / (color.WhiteLevel[k] - color.BlackLevel[k]);
                    if (gain is not null) raw[k] *= gain.Tables[k].At(rowRelative, columnRelative);
                }

                cells.Add(new CellData((cx + Cell / 2.0) / width, (cy + Cell / 2.0) / height, raw, linear, encoded));
            }

        Console.WriteLine($"    compare: {cells.Count} usable cells of {(width / Cell) * (height / Cell)}");

        // All usable cells, for evaluations outside this program.
        if (CsvPath is not null)
        {
            using var all = new StreamWriter(Path.ChangeExtension(CsvPath, ".all.csv"), append: true);
            double[] toSrgb = Mat3.Mul(Mat3.XyzToSrgb, color.BmtToXyz);
            foreach (var c in cells)
            {
                double radius = Math.Sqrt(((c.X - 0.5) * (c.X - 0.5) + (c.Y - 0.5) * (c.Y - 0.5)) / 0.5);
                double[] b = [c.Raw[0] * color.Gain[0], c.Raw[1] * color.Gain[1], c.Raw[2] * color.Gain[2]];
                var s = new double[3];
                for (int k = 0; k < 3; k++) s[k] = toSrgb[3 * k] * b[0] + toSrgb[3 * k + 1] * b[1] + toSrgb[3 * k + 2] * b[2];
                all.WriteLine(FormattableString.Invariant(
                    $"{CsvLabel};{c.X:0.000};{c.Y:0.000};{radius:0.000};{b[0]:0.000000};{b[1]:0.000000};{b[2]:0.000000};{c.JpegEncoded[0]:0.00};{c.JpegEncoded[1]:0.00};{c.JpegEncoded[2]:0.00};{s[0]:0.000000};{s[1]:0.000000};{s[2]:0.000000}"));
            }
        }

        // 1. Cells that the camera rendered grey: after white balance the raw
        //    values of the three layers should be equal there.
        var grey = cells.Where(c => Math.Abs(c.JpegEncoded[0] - c.JpegEncoded[1]) <= 4 &&
                                    Math.Abs(c.JpegEncoded[2] - c.JpegEncoded[1]) <= 4).ToList();
        Console.WriteLine($"    grey cells in the camera JPEG: {grey.Count}");
        if (grey.Count >= 5)
        {
            double Rg(CellData c) => c.Raw[0] * color.Gain[0] / (c.Raw[1] * color.Gain[1]);
            double Bg(CellData c) => c.Raw[2] * color.Gain[2] / (c.Raw[1] * color.Gain[1]);
            Console.WriteLine($"      balanced raw R/G median {Median(grey.Select(Rg)):0.000}, B/G median {Median(grey.Select(Bg)):0.000} (expected 1.000)");

            var byBrightness = grey.OrderBy(c => c.JpegEncoded[1]).ToList();
            for (int t = 0; t < 3; t++)
            {
                var part = byBrightness.Skip(t * grey.Count / 3).Take(grey.Count / 3).ToList();
                if (part.Count == 0) continue;
                Console.WriteLine($"      brightness {part[0].JpegEncoded[1]:0}-{part[^1].JpegEncoded[1]:0} (raw G {Median(part.Select(c => c.Raw[1])):0.0000}): " +
                                  $"R/G {Median(part.Select(Rg)):0.000}, B/G {Median(part.Select(Bg)):0.000}, cells {part.Count}");
            }
            foreach (var (from, to) in new[] { (0.0, 0.25), (0.25, 0.4), (0.4, 0.5), (0.5, 0.8) })
            {
                var part = grey.Where(c => { double d = Math.Sqrt((c.X - 0.5) * (c.X - 0.5) + (c.Y - 0.5) * (c.Y - 0.5)); return d >= from && d < to; }).ToList();
                if (part.Count == 0) continue;
                Console.WriteLine($"      distance from centre {from:0.00}-{to:0.00}: R/G {Median(part.Select(Rg)):0.000}, B/G {Median(part.Select(Bg)):0.000}, cells {part.Count}");
            }
        }

        // 1b. Bright grey cells only (the black level does not matter there),
        //     ordered by the strength of the border correction of the green layer.
        if (gain is not null)
        {
            double Rg(CellData c) => c.Raw[0] * color.Gain[0] / (c.Raw[1] * color.Gain[1]);
            double Bg(CellData c) => c.Raw[2] * color.Gain[2] / (c.Raw[1] * color.Gain[1]);
            double[] centre = [gain.Tables[0].At(0.5, 0.5), gain.Tables[1].At(0.5, 0.5), gain.Tables[2].At(0.5, 0.5)];
            double[] Relative(CellData c)
            {
                // Position in the whole stored image.
                double rowRelative = (top + c.Y * activeRows) / image.Rows, columnRelative = (left + c.X * activeColumns) / image.Columns;
                return [.. Enumerable.Range(0, 3).Select(k => gain.Tables[k].At(rowRelative, columnRelative) / centre[k])];
            }
            var bright = grey.Where(c => c.JpegEncoded[1] >= 60).ToList();
            if (CsvPath is not null)
            {
                using var csv = new StreamWriter(CsvPath, append: true);
                foreach (var c in grey)
                {
                    double[] rel = Relative(c);
                    double radius = Math.Sqrt(((c.X - 0.5) * (c.X - 0.5) + (c.Y - 0.5) * (c.Y - 0.5)) / 0.5);
                    csv.WriteLine(FormattableString.Invariant(
                        $"{CsvLabel};{c.X:0.000};{c.Y:0.000};{radius:0.000};{rel[0]:0.0000};{rel[1]:0.0000};{rel[2]:0.0000};{Rg(c):0.0000};{Bg(c):0.0000};{c.JpegEncoded[1]:0};{c.Raw[0]:0.00000};{c.Raw[1]:0.00000};{c.Raw[2]:0.00000};{c.JpegEncoded[0]:0.0};{c.JpegEncoded[2]:0.0}"));
                }
            }
            Console.WriteLine($"    bright grey cells: {bright.Count}; columns: green correction relative to centre | red/green correction | " +
                              "blue/green correction | balanced R/G | B/G | cells");
            foreach (var (from, to) in new[] { (1.0, 1.03), (1.03, 1.06), (1.06, 1.10), (1.10, 1.15), (1.15, 1.25), (1.25, 2.0) })
            {
                var part = bright.Where(c => { double v = Relative(c)[1]; return v >= from && v < to; }).ToList();
                if (part.Count < 3) continue;
                Console.WriteLine($"      GRID {Median(part.Select(c => Relative(c)[1])):0.000} | {Median(part.Select(c => Relative(c)[0] / Relative(c)[1])):0.000} | " +
                                  $"{Median(part.Select(c => Relative(c)[2] / Relative(c)[1])):0.000} | {Median(part.Select(Rg)):0.000} | {Median(part.Select(Bg)):0.000} | {part.Count}");
            }
        }

        // 1c. Colourfulness of the camera JPEG relative to the own rendering,
        //     ordered by the signal of the weakest layer. A drop towards small
        //     signals shows that the camera takes colour out of deep shadows.
        {
            double[] m = Mat3.Mul(Mat3.Mul(Mat3.XyzToSrgb, color.BmtToXyz), Mat3.Diag(color.Gain));
            double Saturation(double[] v) => Math.Max(v.Max(), 1e-9) is var max ? (max - Math.Max(v.Min(), 0)) / max : 0;
            double[] Own(CellData c) => [.. Enumerable.Range(0, 3).Select(k => m[3 * k] * c.Raw[0] + m[3 * k + 1] * c.Raw[1] + m[3 * k + 2] * c.Raw[2])];
            double Counts(CellData c) => Enumerable.Range(0, 3).Min(k => c.Raw[k] * (color.WhiteLevel[k] - color.BlackLevel[k]));

            Console.WriteLine("    saturation: counts of weakest layer | own | camera JPEG | camera/own | cells");
            foreach (var (from, to) in new[] { (0.0, 3.0), (3.0, 6.0), (6.0, 12.0), (12.0, 24.0), (24.0, 48.0), (48.0, 100.0), (100.0, 5000.0) })
            {
                var part = cells.Where(c => Counts(c) >= from && Counts(c) < to && Saturation(Own(c)) > 0.15).ToList();
                if (part.Count < 5) continue;
                Console.WriteLine($"      SAT {from,4:0}-{to,-4:0} | {Median(part.Select(c => Saturation(Own(c)))):0.00} | {Median(part.Select(c => Saturation(c.Jpeg))):0.00} | " +
                                  $"{Median(part.Select(c => Saturation(c.Jpeg) / Saturation(Own(c)))):0.00} | {part.Count}");
            }
        }

        // 2. Best matrix from raw to the linearised camera JPEG, for midtones.
        var mid = cells.Where(c => c.JpegEncoded.All(v => v is > 40 and < 215)).ToList();
        if (mid.Count < 30) return;

        var ata = new double[9];
        var atb = new double[3][];
        for (int k = 0; k < 3; k++) atb[k] = new double[3];
        foreach (var c in mid)
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) ata[3 * i + j] += c.Raw[i] * c.Raw[j];
                for (int k = 0; k < 3; k++) atb[k][i] += c.Raw[i] * c.Jpeg[k];
            }
        double[] inverse = Mat3.Inverse(ata);
        var fit = new double[9];
        for (int k = 0; k < 3; k++)
            for (int i = 0; i < 3; i++)
                fit[3 * k + i] = inverse[3 * i] * atb[k][0] + inverse[3 * i + 1] * atb[k][1] + inverse[3 * i + 2] * atb[k][2];

        double[] own = Mat3.Mul(Mat3.Mul(Mat3.XyzToSrgb, color.BmtToXyz), Mat3.Diag(color.Gain));

        // The raw values that each matrix maps to grey, relative to the green layer.
        double[] Neutral(double[] m)
        {
            double[] inv = Mat3.Inverse(m);
            var v = new double[3];
            for (int i = 0; i < 3; i++) v[i] = inv[3 * i] + inv[3 * i + 1] + inv[3 * i + 2];
            return [v[0] / v[1], 1, v[2] / v[1]];
        }
        string Row(double[] m, double norm) => string.Join(" / ", Enumerable.Range(0, 3).Select(r =>
            string.Join(" ", Enumerable.Range(0, 3).Select(c => (m[3 * r + c] / norm).ToString("0.00")))));

        Console.WriteLine($"    midtone cells: {mid.Count}");
        Console.WriteLine($"      own matrix (scaled):    {Row(own, own[4])}");
        Console.WriteLine($"      fitted matrix (scaled): {Row(fit, fit[4])}");
        double[] ownNeutral = Neutral(own), fitNeutral = Neutral(fit);
        Console.WriteLine($"      raw grey point own    R:G:B = {ownNeutral[0]:0.000} : 1 : {ownNeutral[2]:0.000}");
        Console.WriteLine($"      raw grey point fitted R:G:B = {fitNeutral[0]:0.000} : 1 : {fitNeutral[2]:0.000}");
    }
}
