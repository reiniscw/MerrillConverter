using System.Globalization;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>
/// Constructed calibration sets of the border correction (SRS-PRC-011): per
/// layer a table of 2 x 3 stored values with its own <c>MinGains</c> and
/// <c>Delta</c>, all different from set to set.
/// </summary>
internal sealed record CalibrationSet(string Name, double[] MinGains, double[] Deltas, long[][] Stored)
{
    public const int Rows = 2, Columns = 3;

    private static readonly string[] LayerNames = ["R", "G", "B"];

    /// <summary>A set whose numbers derive from <paramref name="seed"/>.</summary>
    public static CalibrationSet Create(string name, int seed) => new(
        name,
        [0.9 + 0.01 * seed, 0.8 + 0.02 * seed, 0.7 + 0.03 * seed],
        [0.001 * (seed + 1), 0.0005 * (seed + 2), 0.002 * (seed + 3)],
        [.. Enumerable.Range(0, 3).Select(layer =>
            Enumerable.Range(0, Rows * Columns).Select(j => (long)(37 * seed + 101 * layer + 13 * j * j + 5)).ToArray())]);

    /// <summary>The table of a layer as SRS-PRC-011 defines it: <c>MinGains + Delta * stored value</c>.</summary>
    public double[] Table(int layer) => [.. Stored[layer].Select(value => MinGains[layer] + Deltas[layer] * value)];

    /// <summary>The property list of the set in the camera data.</summary>
    public PropertyList Entries() => new(Enumerable.Range(0, 3).SelectMany(layer => new KeyValuePair<string, string>[]
    {
        new("GainsTable" + LayerNames[layer], MatrixName(layer)),
        new("MinGains" + LayerNames[layer], MinGains[layer].ToString("R", CultureInfo.InvariantCulture)),
        new("Delta" + LayerNames[layer], Deltas[layer].ToString("R", CultureInfo.InvariantCulture)),
    }));

    public string MatrixName(int layer) => Name + "_Table" + LayerNames[layer];
}

/// <summary>Builds camera data with calibration sets for the tests of the border correction.</summary>
internal static class BorderCorrectionTestData
{
    /// <summary>
    /// Camera data with the given calibration sets, all named in
    /// <c>IncludeBlocks</c> in their order, and the given values of the shot.
    /// </summary>
    public static CameraData Camera(
        IEnumerable<CalibrationSet> sets, double? captureAperture = 4.0, double? objectDistanceCentimetres = null,
        long? lensInformation = null, double[]? apertures = null,
        Action<Dictionary<string, PropertyList>, Dictionary<string, CameraDataMatrix>>? change = null)
    {
        var lists = new Dictionary<string, PropertyList>(StringComparer.Ordinal);
        var matrices = new Dictionary<string, CameraDataMatrix>(StringComparer.Ordinal);
        var names = new List<KeyValuePair<string, string>>();
        foreach (CalibrationSet set in sets)
        {
            names.Add(new(set.Name, "1"));
            lists[set.Name] = set.Entries();
            for (int layer = 0; layer < 3; layer++)
                matrices[set.MatrixName(layer)] = CameraDataMatrix.FromIntegers([CalibrationSet.Rows, CalibrationSet.Columns], set.Stored[layer]);
        }
        lists["IncludeBlocks"] = new PropertyList(names);

        if (captureAperture is { } aperture) matrices["CaptureAperture"] = CameraDataMatrix.FromFloats([1], [aperture]);
        if (objectDistanceCentimetres is { } distance) matrices["ObjectDistance"] = CameraDataMatrix.FromFloats([1], [distance]);
        if (lensInformation is { } lens) matrices["LensInformation"] = CameraDataMatrix.FromIntegers([1], [lens]);
        if (apertures is not null) matrices["SpatialGain_Fstop"] = CameraDataMatrix.FromFloats([apertures.Length], apertures);
        change?.Invoke(lists, matrices);
        return new CameraData { PropertyLists = lists, Matrices = matrices };
    }

    /// <summary>A property list with the focal length <c>FLENGTH</c>, or without it when null.</summary>
    public static PropertyList Properties(double? focalLength) => focalLength is { } value
        ? new PropertyList([new("FLENGTH", value.ToString("R", CultureInfo.InvariantCulture))])
        : PropertyList.Empty;

    /// <summary>The focus distance in centimetres at which a lens of <paramref name="focalLength"/> has <paramref name="lensPosition"/> (mm).</summary>
    public static double FocusDistanceCentimetres(double focalLength, double lensPosition) =>
        1.0 / (1.0 / focalLength - 1.0 / lensPosition) / 10.0;

    /// <summary>The lens position (mm) of a focus distance (mm): <c>1 / (1/f - 1/d)</c>.</summary>
    public static double LensPosition(double focalLength, double focusDistance) =>
        1.0 / (1.0 / focalLength - 1.0 / focusDistance);
}
