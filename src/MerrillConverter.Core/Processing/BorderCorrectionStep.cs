using System.Globalization;
using System.Text.RegularExpressions;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Computes the border correction tables of the three layers from the
/// calibration sets of the camera data, blended for the aperture and the
/// focus distance of the shot (SRS-PRC-011, SRS-PRC-012, SRS-PRC-014).
/// </summary>
/// <remarks>
/// <para>
/// The tables are not applied to the layer values (SRS-PRC-015): the step
/// does not take the raw image. The additional border correction
/// (SRS-PRC-016) is a step of its own,
/// <see cref="AdditionalBorderCorrectionStep"/>, applied to the result.
/// </para>
/// <para>
/// Details that the SRS leaves to the Kalpanika X3F Tools are computed as the
/// prototype does (<c>Prototype/MerrillProto/SpatialGain.cs</c>), whose gain
/// maps are in the reference DNGs of the file tests:
/// </para>
/// <list type="bullet">
/// <item>A calibration set is a property list named in <c>IncludeBlocks</c>
/// (in the order of its entries) that the camera data contain. When the camera
/// data hold the matrix <c>SpatialGain_Fstop</c> (floating-point numbers), a
/// set is named <c>SpatialGainsProps_&lt;n&gt;_INF</c> or
/// <c>SpatialGainsProps_&lt;n&gt;_MOD</c>: its aperture is value <c>n</c> of
/// that matrix and its lens position that of the focus distance infinity
/// (<c>INF</c>) or of the shortest focus distance (<c>MOD</c>). Otherwise a
/// set is named <c>SpatialGainsProps_&lt;aperture&gt;_&lt;lens position&gt;</c>.
/// Other names are not calibration sets.</item>
/// <item>The lens position of a focus distance <c>d</c> (in millimetres) is
/// <c>1 / (1 / f - 1 / d)</c> with the focal length <c>f</c>; without
/// <c>ObjectDistance</c> the focus distance is infinity.</item>
/// <item>A set and the shot are points <c>(1 / aperture, lens position)</c>.
/// In each of the four quadrants around the shot the nearest set is selected;
/// the weights are those of a bilinear interpolation between the selected
/// sets.</item>
/// <item>A table is a matrix of whole numbers with two dimensions (rows,
/// columns); <c>GainsTableR</c>, <c>GainsTableG</c> and <c>GainsTableB</c> of
/// the set name it, <c>MinGainsR</c> ... and <c>DeltaR</c> ... hold the
/// numbers of SRS-PRC-011. A table with fewer than 2 rows or columns counts
/// as incomplete.</item>
/// </list>
/// </remarks>
public static partial class BorderCorrectionStep
{
    /// <summary>Focal length in millimetres when the property list has none (SRS-PRC-012).</summary>
    private const double DefaultFocalLength = 30.0;

    /// <summary>How far the weights of the selected sets may be from 1 altogether.</summary>
    private const double WeightTolerance = 1e-6;

    /// <summary>The names of the layers in the entries of a calibration set: first, second, third layer.</summary>
    private static readonly string[] LayerNames = ["R", "G", "B"];

    /// <summary>A calibration set: its name and its point (1 / aperture, lens position).</summary>
    private readonly record struct CalibrationSet(string Name, double X, double Y);

    /// <summary>Computes the border correction tables of the shot.</summary>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="properties">The property list of the file; its focal length (<c>FLENGTH</c>) is used.</param>
    /// <param name="context">
    /// The context of the conversion. Receives the note
    /// <see cref="NoteCode.BorderCorrectionNotAvailable"/> when
    /// <c>CaptureAperture</c>, the calibration sets around the shot or
    /// complete tables are missing (SRS-PRC-014).
    /// </param>
    /// <returns>The tables, or null when they are not available.</returns>
    public static BorderCorrectionTables? Compute(CameraData cameraData, PropertyList properties, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(context);
        context.CancellationToken.ThrowIfCancellationRequested();

        BorderCorrectionTables? tables = ComputeTables(cameraData, properties);
        if (tables is null) context.AddNote(NoteCode.BorderCorrectionNotAvailable);
        return tables;
    }

    private static BorderCorrectionTables? ComputeTables(CameraData cameraData, PropertyList properties)
    {
        if (cameraData.GetFloat("CaptureAperture") is not { } aperture) return null;
        if (!cameraData.PropertyLists.TryGetValue("IncludeBlocks", out PropertyList? includeBlocks)) return null;

        double focalLength = properties.TryGetValue("FLENGTH", out string? text) &&
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                ? value
                : DefaultFocalLength;
        double focusDistance = cameraData.GetFloat("ObjectDistance") is { } centimetres
            ? centimetres * 10.0
            : double.PositiveInfinity;

        List<CalibrationSet> sets = FindCalibrationSets(cameraData, includeBlocks, focalLength);
        if (sets.Count == 0) return null;

        var (selected, weights) = SelectAndWeigh(sets, 1.0 / aperture, LensPosition(focalLength, focusDistance));

        // The weights of a complete grid of sets add up to 1. When sets around
        // the shot are missing they do not, and the tables would make the
        // image brighter or darker as a whole.
        double sum = 0;
        for (int q = 0; q < selected.Length; q++)
            if (selected[q] is not null) sum += weights[q];
        if (!(Math.Abs(sum - 1) <= WeightTolerance)) return null;
        return Blend(cameraData, selected, weights);
    }

    /// <summary>The lens position of a focus distance, both in millimetres.</summary>
    private static double LensPosition(double focalLength, double focusDistance) =>
        1.0 / (1.0 / focalLength - 1.0 / focusDistance);

    /// <summary>The shortest focus distance of the lens in millimetres (SRS-PRC-012).</summary>
    private static double ShortestFocusDistance(CameraData cameraData) => cameraData.GetInteger("LensInformation") switch
    {
        1003 => 200.0,
        1005 => 226.0,
        _ => 280.0,
    };

    private static List<CalibrationSet> FindCalibrationSets(CameraData cameraData, PropertyList includeBlocks, double focalLength)
    {
        var sets = new List<CalibrationSet>();
        if (cameraData.Matrices.TryGetValue("SpatialGain_Fstop", out CameraDataMatrix? apertures) && apertures.IsFloat)
        {
            double infinity = LensPosition(focalLength, double.PositiveInfinity);
            double shortest = LensPosition(focalLength, ShortestFocusDistance(cameraData));
            foreach (string name in includeBlocks.Names)
            {
                Match match = IndexedSetName().Match(name);
                if (!match.Success || !cameraData.PropertyLists.ContainsKey(name)) continue;
                if (!int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                    index >= apertures.Floats.Count)
                    continue;
                sets.Add(new CalibrationSet(name, 1.0 / apertures.Floats[index], match.Groups[2].Value == "INF" ? infinity : shortest));
            }
        }
        else
        {
            foreach (string name in includeBlocks.Names)
            {
                Match match = ValuedSetName().Match(name);
                if (!match.Success || !cameraData.PropertyLists.ContainsKey(name)) continue;
                if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double aperture) ||
                    !double.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double lensPosition))
                    continue;
                sets.Add(new CalibrationSet(name, 1.0 / aperture, lensPosition));
            }
        }
        return sets;
    }

    /// <summary>
    /// The nearest set in each quadrant around the shot and its weight.
    /// Quadrant 0 lies at larger x and y than the shot, 1 at larger y, 2 at
    /// neither, 3 at larger x. A quadrant without a set has no selection.
    /// </summary>
    private static (CalibrationSet?[] Selected, double[] Weights) SelectAndWeigh(List<CalibrationSet> sets, double x, double y)
    {
        var selected = new CalibrationSet?[4];
        double[] dxs = [double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity];
        double[] dys = [double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity];
        double[] distances = [double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity];

        // From the last set to the first, as in the prototype: of two sets at the same distance the later one is kept.
        for (int i = sets.Count - 1; i >= 0; i--)
        {
            CalibrationSet set = sets[i];
            double dx = set.X - x, dy = set.Y - y, distance = dx * dx + dy * dy;
            int quadrant = dx > 0 && dy > 0 ? 0 : dx > 0 ? 3 : dy > 0 ? 1 : 2;
            if (distance < distances[quadrant])
            {
                selected[quadrant] = set;
                dxs[quadrant] = dx;
                dys[quadrant] = dy;
                distances[quadrant] = distance;
            }
        }

        // Linear weights between the quadrants side by side (x) and one above the other (y).
        // A weight that cannot be computed (an empty quadrant on both sides) counts as 1.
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
        var weights = new double[4];
        for (int q = 0; q < 4; q++)
            weights[q] = (double.IsNaN(wx[q]) ? 1.0 : wx[q]) * (double.IsNaN(wy[q]) ? 1.0 : wy[q]);
        return (selected, weights);
    }

    /// <summary>
    /// The weighted sum of the tables of the selected sets, per layer; null
    /// when a set lacks a table or its numbers, when a table has fewer than 2
    /// points in a direction (it cannot span the image; decision of the
    /// project owner: an incomplete table), or when the tables of a layer
    /// differ in size.
    /// </summary>
    private static BorderCorrectionTables? Blend(CameraData cameraData, CalibrationSet?[] selected, double[] weights)
    {
        var sums = new double[]?[LayerNames.Length];
        var rows = new int[LayerNames.Length];
        var columns = new int[LayerNames.Length];

        for (int q = 0; q < selected.Length; q++)
        {
            if (selected[q] is not { } set) continue;
            PropertyList entries = cameraData.PropertyLists[set.Name];

            for (int layer = 0; layer < LayerNames.Length; layer++)
            {
                string name = LayerNames[layer];
                if (!entries.TryGetValue("GainsTable" + name, out string? tableName) ||
                    !cameraData.Matrices.TryGetValue(tableName, out CameraDataMatrix? table) ||
                    table.IsFloat || table.Dimensions.Count != 2 ||
                    table.Dimensions[0] < 2 || table.Dimensions[1] < 2 ||
                    !TryGetNumber(entries, "MinGains" + name, out double minGains) ||
                    !TryGetNumber(entries, "Delta" + name, out double delta))
                    return null;

                if (sums[layer] is null)
                {
                    rows[layer] = table.Dimensions[0];
                    columns[layer] = table.Dimensions[1];
                    sums[layer] = new double[table.Count];
                }
                else if (rows[layer] != table.Dimensions[0] || columns[layer] != table.Dimensions[1])
                {
                    return null;
                }

                double[] sum = sums[layer]!;
                IReadOnlyList<long> stored = table.Integers;
                for (int j = 0; j < sum.Length; j++)
                    sum[j] += weights[q] * (minGains + delta * stored[j]);
            }
        }

        // No set selected: the shot cannot be placed among the sets (for example with an aperture of 0).
        if (sums.Any(sum => sum is null)) return null;
        return new BorderCorrectionTables(
            [.. Enumerable.Range(0, LayerNames.Length).Select(layer => new BorderCorrectionTable(rows[layer], columns[layer], sums[layer]!))]);
    }

    private static bool TryGetNumber(PropertyList entries, string name, out double value)
    {
        value = 0;
        return entries.TryGetValue(name, out string? text) &&
            double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out value);
    }

    [GeneratedRegex("^SpatialGainsProps_([0-9]+)_(INF|MOD)$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexedSetName();

    [GeneratedRegex("^SpatialGainsProps_([0-9.]+)_([0-9.]+)$", RegexOptions.CultureInvariant)]
    private static partial Regex ValuedSetName();
}
