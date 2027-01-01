// Feasibility prototype - not production code.
//
// The selection and interpolation of the spatial gain tables follow the
// Kalpanika X3F Tools (https://github.com/Kalpanika/x3f), Copyright (c) 2015
// Roland Karlsson, Erik Karlsson, Mark Roden, BSD-style licence - see
// Prototype/THIRD-PARTY-NOTICES.txt.

using System.Globalization;
using System.Text.RegularExpressions;

namespace MerrillProto;

/// <summary>A grid of gain factors for one layer, covering the whole stored image.</summary>
internal sealed class GainTable(int rows, int columns)
{
    public int Rows { get; } = rows;
    public int Columns { get; } = columns;
    public double[] Gain { get; } = new double[rows * columns];

    /// <summary>Bilinear interpolation at a relative position (0..1) of the image.</summary>
    public double At(double rowRelative, double columnRelative)
    {
        double rc = rowRelative * (Rows - 1);
        int ri = Math.Clamp((int)Math.Floor(rc), 0, Rows - 1);
        int ri2 = Math.Min(ri + 1, Rows - 1);
        double rf = Math.Clamp(rc - ri, 0, 1);

        double cc = columnRelative * (Columns - 1);
        int ci = Math.Clamp((int)Math.Floor(cc), 0, Columns - 1);
        int ci2 = Math.Min(ci + 1, Columns - 1);
        double cf = Math.Clamp(cc - ci, 0, 1);

        double g1 = Gain[ri * Columns + ci] + cf * (Gain[ri * Columns + ci2] - Gain[ri * Columns + ci]);
        double g2 = Gain[ri2 * Columns + ci] + cf * (Gain[ri2 * Columns + ci2] - Gain[ri2 * Columns + ci]);
        return g1 + rf * (g2 - g1);
    }
}

/// <summary>
/// The correction of vignetting and of the colour cast towards the image
/// border that the camera stores for several apertures and focus distances.
/// </summary>
internal sealed class SpatialGain
{
    /// <summary>One table per layer.</summary>
    public required GainTable[] Tables { get; init; }
    /// <summary>The calibration sets that were blended, with their weights.</summary>
    public required string Description { get; init; }

    /// <summary>
    /// Whether the correction from "ColorShadingFactor" is added. On by default
    /// (decided on 2026-12-20 after the comparison with the camera JPEGs).
    /// </summary>
    public static bool ApplyColorShadingFactor { get; set; } = true;

    private sealed record Candidate(string Name, double X, double Y);

    private static double LensPosition(double focalLength, double objectDistance) =>
        1.0 / (1.0 / focalLength - 1.0 / objectDistance);

    /// <summary>Returns the correction for the aperture and focus distance of the shot, or null.</summary>
    public static SpatialGain? Create(X3fFile x3f)
    {
        var camf = x3f.Camf;
        if (camf.GetFloat("CaptureAperture") is not { } aperture) return null;
        if (!camf.PropertyLists.TryGetValue("IncludeBlocks", out var blocks)) return null;

        double focalLength = x3f.Properties.TryGetValue("FLENGTH", out var f) &&
            double.TryParse(f, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : 30.0;
        double objectDistance = camf.GetFloat("ObjectDistance") is { } cm ? cm * 10.0 : double.PositiveInfinity;

        // Minimum object distance in millimetres, by lens.
        double minimumDistance = (camf.GetUnsigned("LensInformation") ?? 0) switch
        {
            1003 => 200.0, // DP1 Merrill
            1004 => 280.0, // DP2 Merrill
            1005 => 226.0, // DP3 Merrill
            _ => 280.0,
        };

        var candidates = new List<Candidate>();
        if (camf.Matrices.TryGetValue("SpatialGain_Fstop", out var stops) && stops.IsFloat)
        {
            foreach (string name in blocks.Keys)
            {
                var m = Regex.Match(name, @"^SpatialGainsProps_(\d+)_(INF|MOD)$");
                if (!m.Success || !camf.PropertyLists.ContainsKey(name)) continue;
                int index = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (index >= stops.Floats.Length) continue;

                double position = m.Groups[2].Value == "INF"
                    ? LensPosition(focalLength, double.PositiveInfinity)
                    : LensPosition(focalLength, minimumDistance);
                candidates.Add(new Candidate(name, 1.0 / stops.Floats[index], position));
            }
        }
        else
        {
            foreach (string name in blocks.Keys)
            {
                var m = Regex.Match(name, @"^SpatialGainsProps_([0-9.]+)_([0-9.]+)$");
                if (!m.Success || !camf.PropertyLists.ContainsKey(name)) continue;
                candidates.Add(new Candidate(name,
                    1.0 / double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)));
            }
        }
        if (candidates.Count == 0) return null;

        double x = 1.0 / aperture;
        double y = LensPosition(focalLength, objectDistance);

        // The nearest calibration set in each quadrant around the shot, then
        // bilinear weights from the distances.
        var closest = new Candidate?[4];
        double inf = double.PositiveInfinity;
        double[] dxs = [inf, -inf, -inf, inf];
        double[] dys = [inf, inf, -inf, -inf];
        double[] d2s = [inf, inf, inf, inf];

        foreach (var c in Enumerable.Reverse(candidates))
        {
            double dx = c.X - x, dy = c.Y - y, d2 = dx * dx + dy * dy;
            int q = dx > 0 && dy > 0 ? 0 : dx > 0 ? 3 : dy > 0 ? 1 : 2;
            if (d2 < d2s[q]) { closest[q] = c; dxs[q] = dx; dys[q] = dy; d2s[q] = d2; }
        }

        double[] wx =
        [
            dxs[1] / (dxs[1] - dxs[0]), dxs[0] / (dxs[0] - dxs[1]),
            dxs[3] / (dxs[3] - dxs[2]), dxs[2] / (dxs[2] - dxs[3]),
        ];
        double[] wy =
        [
            dys[3] / (dys[3] - dys[0]), dys[2] / (dys[2] - dys[1]),
            dys[1] / (dys[1] - dys[2]), dys[0] / (dys[0] - dys[3]),
        ];
        var weight = new double[4];
        for (int i = 0; i < 4; i++)
            weight[i] = (double.IsNaN(wx[i]) ? 1.0 : wx[i]) * (double.IsNaN(wy[i]) ? 1.0 : wy[i]);

        string[] layers = ["R", "G", "B"];
        var tables = new GainTable?[3];
        for (int i = 0; i < 4; i++)
        {
            if (closest[i] is not { } c) continue;
            var properties = camf.PropertyLists[c.Name];

            for (int k = 0; k < 3; k++)
            {
                if (!properties.TryGetValue("GainsTable" + layers[k], out var tableName) ||
                    !camf.Matrices.TryGetValue(tableName, out var matrix) || matrix.IsFloat ||
                    matrix.Dimensions.Length != 2 ||
                    !properties.TryGetValue("MinGains" + layers[k], out var minText) ||
                    !properties.TryGetValue("Delta" + layers[k], out var deltaText))
                    return null;

                double min = double.Parse(minText, CultureInfo.InvariantCulture);
                double delta = double.Parse(deltaText, CultureInfo.InvariantCulture);

                tables[k] ??= new GainTable(matrix.Dimensions[0], matrix.Dimensions[1]);
                var table = tables[k]!;
                if (table.Rows != matrix.Dimensions[0] || table.Columns != matrix.Dimensions[1]) return null;

                for (int j = 0; j < table.Gain.Length; j++)
                    table.Gain[j] += weight[i] * (min + delta * matrix.Integers[j]);
            }
        }
        if (tables.Any(t => t is null)) return null;

        // Not taken from the Kalpanika X3F Tools and not documented anywhere:
        // the camera stores a 2x2 "ColorShadingFactor" per white balance.
        // Measurements on grey areas of the test files show that red is still
        // up to 10 % too weak towards the border after the gain tables.
        // Formula derived from those measurements, an assumption that fits
        // the data: row 0 corrects red, row 1 blue, by 1 + f1*r^2 + f0*r^4,
        // r = distance from the image centre, 1 in the corners. Remaining
        // deviation of red on the test files: DP1 Merrill up to 1.6 %,
        // DP2 Merrill 2 to 4 %.
        bool shadingApplied = false;
        if (ApplyColorShadingFactor &&
            camf.GetFloatsForWhiteBalance("WhiteBalanceColorShadingFactor", x3f.WhiteBalance, 4) is { } shading)
        {
            shadingApplied = true;
            foreach (var (layer, f0, f1) in new[] { (0, shading[0], shading[1]), (2, shading[2], shading[3]) })
            {
                var table = tables[layer]!;
                for (int row = 0; row < table.Rows; row++)
                    for (int col = 0; col < table.Columns; col++)
                    {
                        double dy = 2.0 * row / (table.Rows - 1) - 1, dx = 2.0 * col / (table.Columns - 1) - 1;
                        // Half the diagonal of a 3:2 image is 1.
                        double r2 = (dx * dx * 9 + dy * dy * 4) / 13;
                        table.Gain[row * table.Columns + col] *= 1 + f1 * r2 + f0 * r2 * r2;
                    }
            }
        }

        string description = string.Join(", ", Enumerable.Range(0, 4)
            .Where(i => closest[i] is not null && weight[i] != 0)
            .Select(i => $"{closest[i]!.Name.Replace("SpatialGainsProps_", "")} x{weight[i]:0.##}"));

        description += shadingApplied ? "; with colour shading factor" : "; without colour shading factor";

        return new SpatialGain { Tables = tables!, Description = description };
    }

    /// <summary>
    /// Multiplies the black-subtracted layer values by the gain. Used for the
    /// variant that stores corrected data instead of a DNG gain map.
    /// </summary>
    public void ApplyTo(RawImage image, double[] blackLevel)
    {
        Parallel.For(0, image.Rows, row =>
        {
            double rowRelative = (double)row / image.Rows;
            for (int col = 0; col < image.Columns; col++)
            {
                double columnRelative = (double)col / image.Columns;
                int i = (row * image.Columns + col) * 3;
                for (int k = 0; k < 3; k++)
                {
                    double v = (image.Data[i + k] - blackLevel[k]) * Tables[k].At(rowRelative, columnRelative) + blackLevel[k];
                    image.Data[i + k] = (ushort)Math.Clamp(Math.Round(v), 0, 65535);
                }
            }
        });
    }
}
