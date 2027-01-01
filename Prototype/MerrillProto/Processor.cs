// Feasibility prototype - not production code.
//
// Black level measurement, bad pixel repair and the derivation of the colour
// data follow the Kalpanika X3F Tools (https://github.com/Kalpanika/x3f),
// Copyright (c) 2015 Roland Karlsson, Erik Karlsson, Mark Roden,
// BSD-style licence - see Prototype/THIRD-PARTY-NOTICES.txt.

namespace MerrillProto;

/// <summary>Everything the DNG writer needs besides the pixel data.</summary>
internal sealed class ColorData
{
    public required string WhiteBalance { get; init; }
    public required double[] BlackLevel { get; init; }
    public required double[] BlackDeviation { get; init; }
    public required uint[] WhiteLevel { get; init; }
    /// <summary>White balance gains of the shot, one per layer.</summary>
    public required double[] Gain { get; init; }
    /// <summary>White balance gains for D65 ("Overcast").</summary>
    public required double[] GainD65 { get; init; }
    /// <summary>Converts white-balanced layer values to CIE XYZ (D65).</summary>
    public required double[] BmtToXyz { get; init; }
    public required double IsoScaling { get; init; }
    /// <summary>Colour mode whose matrix is part of BmtToXyz, or null.</summary>
    public string? ColorMode { get; init; }
    /// <summary>Top, left, bottom, right (bottom and right exclusive), or null.</summary>
    public int[]? ActiveArea { get; init; }
    public int BadPixelsFixed { get; init; }
    public int BadPixelsLeft { get; init; }
}

internal static class Processor
{
    /// <summary>Inclusive rectangle in image coordinates.</summary>
    private readonly record struct Rect(int Left, int Top, int Right, int Bottom);

    /// <summary>Prints intermediate values to the console.</summary>
    public static bool Diagnostics { get; set; }

    /// <summary>
    /// Whether the right range of DarkShieldColRange contributes to the black
    /// level, as in the Kalpanika X3F Tools. In the test files these columns
    /// hold a ramp instead of dark values, so they are left out by default.
    /// </summary>
    public static bool UseRightDarkColumns { get; set; }

    /// <summary>
    /// Whether the matrix of the colour mode of the shot ("ColorModeCompensations")
    /// becomes part of the colour conversion. Not part of the Kalpanika X3F Tools.
    /// </summary>
    public static bool ApplyColorMode { get; set; }

    /// <summary>Prints percentiles of the layer values inside a rectangle.</summary>
    public static void PrintStatistics(RawImage image, string label, int top, int left, int bottom, int right)
    {
        var histogram = new long[3][];
        for (int k = 0; k < 3; k++) histogram[k] = new long[65536];
        for (int row = top; row < bottom; row++)
            for (int c = left; c < right; c++)
                for (int k = 0; k < 3; k++) histogram[k][image.Data[(row * image.Columns + c) * 3 + k]]++;

        long total = (long)(bottom - top) * (right - left);
        double[] fractions = [0.0, 0.001, 0.01, 0.5, 0.99, 0.999, 1.0];
        for (int k = 0; k < 3; k++)
        {
            var values = new List<int>();
            foreach (double f in fractions)
            {
                long target = (long)(f * (total - 1)), seen = 0;
                for (int v = 0; v < 65536; v++)
                {
                    seen += histogram[k][v];
                    if (seen > target) { values.Add(v); break; }
                }
            }
            Console.WriteLine($"    {label} layer {k}: min/0.1%/1%/50%/99%/99.9%/max = {string.Join(" / ", values)}");
        }
    }

    public static ColorData Process(X3fFile x3f, RawImage image)
    {
        var camf = x3f.Camf;
        string wb = x3f.WhiteBalance;

        if (Diagnostics)
        {
            PrintStatistics(image, "whole image", 0, 0, image.Rows, image.Columns);
            PrintStatistics(image, "left 64 columns", 0, 0, image.Rows, 64);
            PrintStatistics(image, "top 36 rows", 0, 0, 36, image.Columns);
            PrintStatistics(image, "cols 4824-4923", 0, 4824, image.Rows, 4924);

            Console.Write("    column means, layer 1, cols 4760..4927 in steps of 8:");
            for (int c0 = 4760; c0 < image.Columns; c0 += 8)
            {
                double s = 0;
                for (int row = 0; row < image.Rows; row++)
                    for (int c = c0; c < c0 + 8; c++) s += image.Data[(row * image.Columns + c) * 3 + 1];
                Console.Write($" {s / (8.0 * image.Rows):0}");
            }
            Console.WriteLine();

            Console.Write("    row means, layer 1, cols 4824-4923, rows in steps of 204:");
            for (int r0 = 0; r0 < image.Rows; r0 += 204)
            {
                double s = 0;
                for (int row = r0; row < r0 + 204; row++)
                    for (int c = 4824; c < 4924; c++) s += image.Data[(row * image.Columns + c) * 3 + 1];
                Console.Write($" {s / (204.0 * 100):0}");
            }
            Console.WriteLine();
        }

        var (black, deviation) = MeasureBlackLevel(camf, image);
        uint[] white = GetMaxRaw(camf);
        var (badFixed, badLeft) = RepairBadPixels(camf, image);

        double[] gain = GetGain(camf, wb)
            ?? throw new InvalidDataException(
                $"No white balance gains for '{wb}'. Available: {string.Join(", ", ListWhiteBalances(camf))}");
        double[] gainD65 = GetGain(camf, "Overcast")
            ?? throw new InvalidDataException("No white balance gains for 'Overcast' (D65).");
        double[] cc = camf.GetFloatsForWhiteBalance("WhiteBalanceColorCorrections", wb, 9)
            ?? camf.GetFloatsForWhiteBalance("DP1_WhiteBalanceColorCorrections", wb, 9)
            ?? throw new InvalidDataException($"No colour correction matrix for white balance '{wb}'.");

        // The rows of the colour mode matrices add up to 1, so grey stays grey.
        double[]? modeMatrix = ApplyColorMode
            ? camf.GetFloatsForWhiteBalance("ColorModeCompensations", x3f.ColorMode, 9)
            : null;
        if (modeMatrix is not null) cc = Mat3.Mul(modeMatrix, cc);

        double isoScaling = 1.0;
        if (camf.GetFloat("SensorISO") is { } sensorIso && camf.GetFloat("CaptureISO") is { } captureIso)
            isoScaling = captureIso / sensorIso;

        int[]? activeArea = null;
        if (GetRect(camf, "ActiveImageArea", image) is { } r)
            activeArea = [r.Top, r.Left, r.Bottom + 1, r.Right + 1];

        return new ColorData
        {
            WhiteBalance = wb,
            BlackLevel = black,
            BlackDeviation = deviation,
            WhiteLevel = white,
            Gain = gain,
            GainD65 = gainD65,
            BmtToXyz = Mat3.Mul(Mat3.SrgbToXyz, cc),
            IsoScaling = isoScaling,
            ColorMode = modeMatrix is null ? null : x3f.ColorMode,
            ActiveArea = activeArea,
            BadPixelsFixed = badFixed,
            BadPixelsLeft = badLeft,
        };
    }

    public static IEnumerable<string> ListWhiteBalances(Camf camf) =>
        camf.PropertyLists.TryGetValue("WhiteBalanceGains", out var list) ? list.Keys : [];

    /// <summary>White balance gains of one of the camera's settings, e.g. "Sunlight" or "Incandescent".</summary>
    public static double[]? GainFor(Camf camf, string wb) => GetGain(camf, wb);

    private static double[]? GetGain(Camf camf, string wb)
    {
        double[]? baseGain = camf.GetFloatsForWhiteBalance("WhiteBalanceGains", wb, 3)
            ?? camf.GetFloatsForWhiteBalance("DP1_WhiteBalanceGains", wb, 3);
        if (baseGain is null) return null;

        var gain = (double[])baseGain.Clone();
        foreach (string factor in new[] { "SensorAdjustmentGainFact", "TempGainFact", "FNumberGainFact" })
            if (camf.GetFloats(factor, 3) is { } f)
                for (int i = 0; i < 3; i++) gain[i] *= f[i];
        return gain;
    }

    private static uint[] GetMaxRaw(Camf camf)
    {
        if (camf.GetUnsigned("ImageDepth") is { } depth)
        {
            uint max = (1u << (int)depth) - 1;
            return [max, max, max];
        }
        return camf.GetIntegers("RawSaturationLevel", 3)
            ?? throw new InvalidDataException("Neither ImageDepth nor RawSaturationLevel found.");
    }

    // CAMF rectangles are given in sensor coordinates. KeepImageArea is the
    // part of the sensor that is stored in the file.
    private static Rect? ToImage(Camf camf, RawImage image, long left, long top, long right, long bottom)
    {
        if (camf.GetIntegers("KeepImageArea", 4) is not { } keep) return null;
        long keepCols = keep[2] - (long)keep[0] + 1, keepRows = keep[3] - (long)keep[1] + 1;

        if (left > keep[2] || top > keep[3] || right < keep[0] || bottom < keep[1]) return null;

        left = Math.Max(left, keep[0]) - keep[0];
        top = Math.Max(top, keep[1]) - keep[1];
        right = Math.Min(right, keep[2]) - keep[0];
        bottom = Math.Min(bottom, keep[3]) - keep[1];

        left = left * image.Columns / keepCols;
        top = top * image.Rows / keepRows;
        right = right * image.Columns / keepCols;
        bottom = bottom * image.Rows / keepRows;

        if (left > right || top > bottom || right >= image.Columns || bottom >= image.Rows) return null;
        return new Rect((int)left, (int)top, (int)right, (int)bottom);
    }

    private static Rect? GetRect(Camf camf, string name, RawImage image) =>
        camf.GetIntegers(name, 4) is { } r ? ToImage(camf, image, r[0], r[1], r[2], r[3]) : null;

    /// <summary>Measures the black level in the light-shielded border areas of the sensor.</summary>
    private static (double[] Level, double[] Deviation) MeasureBlackLevel(Camf camf, RawImage image)
    {
        var areas = new List<Rect>();
        if (GetRect(camf, "DarkShieldTop", image) is { } top) areas.Add(top);
        if (GetRect(camf, "DarkShieldBottom", image) is { } bottom) areas.Add(bottom);
        if (camf.GetIntegers("DarkShieldColRange", 4) is { } col)
        {
            if (ToImage(camf, image, col[0], 0, col[1], uint.MaxValue) is { } left) areas.Add(left);
            if (UseRightDarkColumns && ToImage(camf, image, col[2], 0, col[3], uint.MaxValue) is { } right)
                areas.Add(right);
        }
        if (areas.Count == 0) throw new InvalidDataException("No dark shield area found for the black level.");

        if (Diagnostics)
            foreach (var a in areas)
            {
                var s = new double[3];
                for (int row = a.Top; row <= a.Bottom; row++)
                    for (int c = a.Left; c <= a.Right; c++)
                        for (int k = 0; k < 3; k++) s[k] += image.Data[(row * image.Columns + c) * 3 + k];
                long n = (long)(a.Bottom - a.Top + 1) * (a.Right - a.Left + 1);
                Console.WriteLine($"    dark area cols {a.Left}-{a.Right} rows {a.Top}-{a.Bottom}: " +
                                  $"mean {s[0] / n:0.0} {s[1] / n:0.0} {s[2] / n:0.0}");
            }

        var sum = new double[3];
        long pixels = 0;
        foreach (var a in areas)
        {
            for (int row = a.Top; row <= a.Bottom; row++)
                for (int c = a.Left; c <= a.Right; c++)
                {
                    int i = (row * image.Columns + c) * 3;
                    sum[0] += image.Data[i]; sum[1] += image.Data[i + 1]; sum[2] += image.Data[i + 2];
                }
            pixels += (long)(a.Bottom - a.Top + 1) * (a.Right - a.Left + 1);
        }
        double[] level = [sum[0] / pixels, sum[1] / pixels, sum[2] / pixels];

        var squares = new double[3];
        foreach (var a in areas)
            for (int row = a.Top; row <= a.Bottom; row++)
                for (int c = a.Left; c <= a.Right; c++)
                {
                    int i = (row * image.Columns + c) * 3;
                    for (int k = 0; k < 3; k++)
                    {
                        double dev = image.Data[i + k] - level[k];
                        squares[k] += dev * dev;
                    }
                }
        double[] deviation = [Math.Sqrt(squares[0] / pixels), Math.Sqrt(squares[1] / pixels), Math.Sqrt(squares[2] / pixels)];
        return (level, deviation);
    }

    /// <summary>
    /// Replaces the pixels that the camera lists as defective by the mean of
    /// their good neighbours. Runs in passes until no pixel is left.
    /// </summary>
    private static (int Fixed, int Left) RepairBadPixels(Camf camf, RawImage image)
    {
        int cols = image.Columns, rows = image.Rows;
        var bad = new bool[cols * rows];
        var pending = new List<(int Col, int Row)>();

        void Mark(long col, long row)
        {
            if (col < 0 || col >= cols || row < 0 || row >= rows) return;
            int i = (int)(row * cols + col);
            if (bad[i]) return;
            bad[i] = true;
            pending.Add(((int)col, (int)row));
        }

        if (camf.GetIntegers("KeepImageArea", 4) is { } keep &&
            camf.Matrices.TryGetValue("BadPixels", out var bp) && !bp.IsFloat)
            foreach (uint v in bp.Integers)
                Mark(((v & 0x000fff00) >> 8) - (long)keep[0], ((v & 0xfff00000) >> 20) - (long)keep[1]);

        // In these lists the camera firmware swaps the row and column counts.
        foreach (string name in new[] { "BadPixelsF20", "Jpeg_BadClusters" })
            if (camf.Matrices.TryGetValue(name, out var m) && !m.IsFloat &&
                m.Dimensions.Length == 2 && m.Dimensions[0] == 3)
                for (int i = 0; i < m.Dimensions[1]; i++)
                    Mark(m.Integers[3 * i + 1], m.Integers[3 * i]);

        if (camf.GetIntegers("HighlightPixelsInfo", 4) is { } hp && hp[2] > 0 && hp[3] > 0)
            for (long row = hp[1]; row < rows; row += hp[3])
                for (long col = hp[0]; col < cols; col += hp[2])
                    Mark(col, row);

        if (camf.Matrices.TryGetValue("BadPixelsChromaF23", out var f23) && !f23.IsFloat)
        {
            long row = -1;
            for (int i = 0; i < f23.Integers.Length; i++)
            {
                if (row == -1) row = f23.Integers[i];
                else if (f23.Integers[i] == 0) row = -1;
                else { Mark(f23.Integers[i], row); i++; }
            }
        }

        int total = pending.Count;
        bool acceptCorner = false;
        var data = image.Data;
        Span<int> neighbours = stackalloc int[4];

        while (pending.Count > 0)
        {
            var fixedNow = new List<(int Col, int Row)>();
            var left = new List<(int Col, int Row)>();

            foreach (var (c, r) in pending)
            {
                bool l = c > 0 && !bad[r * cols + c - 1];
                bool rt = c < cols - 1 && !bad[r * cols + c + 1];
                bool up = r > 0 && !bad[(r - 1) * cols + c];
                bool dn = r < rows - 1 && !bad[(r + 1) * cols + c];
                int good = (l ? 1 : 0) + (rt ? 1 : 0) + (up ? 1 : 0) + (dn ? 1 : 0);

                if (l && rt && up && dn) { }
                else if (l && rt) { up = dn = false; }
                else if (up && dn) { l = rt = false; }
                else if (acceptCorner && good == 2) { }
                else { left.Add((c, r)); continue; }

                int n = 0;
                if (l) neighbours[n++] = (r * cols + c - 1) * 3;
                if (rt) neighbours[n++] = (r * cols + c + 1) * 3;
                if (up) neighbours[n++] = ((r - 1) * cols + c) * 3;
                if (dn) neighbours[n++] = ((r + 1) * cols + c) * 3;

                int target = (r * cols + c) * 3;
                for (int color = 0; color < 3; color++)
                {
                    int sum = 0;
                    for (int k = 0; k < n; k++) sum += data[neighbours[k] + color];
                    data[target + color] = (ushort)((sum + n / 2) / n);
                }
                fixedNow.Add((c, r));
            }

            if (fixedNow.Count == 0)
            {
                if (acceptCorner) return (total - left.Count, left.Count);
                acceptCorner = true;
            }
            foreach (var (c, r) in fixedNow) bad[r * cols + c] = false;
            pending = left;
        }
        return (total, 0);
    }
}

/// <summary>3x3 matrices as nine values in row order.</summary>
internal static class Mat3
{
    public static readonly double[] SrgbToXyz =
    [
        0.4124, 0.3576, 0.1805,
        0.2126, 0.7152, 0.0722,
        0.0193, 0.1192, 0.9505,
    ];

    public static readonly double[] XyzToSrgb =
    [
        +3.2406, -1.5372, -0.4986,
        -0.9689, +1.8758, +0.0415,
        +0.0557, -0.2040, +1.0570,
    ];

    public static readonly double[] BradfordD65ToD50 =
    [
        +1.0478112, +0.0228866, -0.0501270,
        +0.0295424, +0.9904844, -0.0170491,
        -0.0092345, +0.0150436, +0.7521316,
    ];

    public static double[] Mul(double[] a, double[] b)
    {
        var r = new double[9];
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 3; j++)
                r[3 * i + j] = a[3 * i] * b[j] + a[3 * i + 1] * b[3 + j] + a[3 * i + 2] * b[6 + j];
        return r;
    }

    public static double[] Diag(double[] v) => [v[0], 0, 0, 0, v[1], 0, 0, 0, v[2]];

    public static double[] Scale(double s, double[] a) => Array.ConvertAll(a, x => s * x);

    public static double[] Inverse(double[] m)
    {
        double a = m[0], b = m[1], c = m[2], d = m[3], e = m[4], f = m[5], g = m[6], h = m[7], i = m[8];
        double det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g);
        if (Math.Abs(det) < 1e-12) throw new InvalidDataException("Colour matrix is not invertible.");
        return
        [
            (e * i - f * h) / det, (c * h - b * i) / det, (b * f - c * e) / det,
            (f * g - d * i) / det, (a * i - c * g) / det, (c * d - a * f) / det,
            (d * h - e * g) / det, (b * g - a * h) / det, (a * e - b * d) / det,
        ];
    }
}
