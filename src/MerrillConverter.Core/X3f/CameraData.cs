namespace MerrillConverter.Core.X3f;

/// <summary>
/// The camera data of an X3F file (called CAMF): texts, property lists and
/// matrices of numbers, each with a name.
/// </summary>
/// <remarks>
/// A test can build camera data with an object initialiser (section 8.9 of
/// the architecture documentation). Names are compared exactly.
/// </remarks>
public sealed class CameraData
{
    /// <summary>The white balance setting that the camera data may lack (SRS-COL-001).</summary>
    private const string Daylight = "Daylight";

    /// <summary>The white balance setting used in place of "Daylight" (SRS-COL-001).</summary>
    private const string Sunlight = "Sunlight";

    /// <summary>The texts by name.</summary>
    public IReadOnlyDictionary<string, string> Texts { get; init; } = new Dictionary<string, string>();

    /// <summary>The property lists by name.</summary>
    public IReadOnlyDictionary<string, PropertyList> PropertyLists { get; init; } = new Dictionary<string, PropertyList>();

    /// <summary>The matrices by name.</summary>
    public IReadOnlyDictionary<string, CameraDataMatrix> Matrices { get; init; } = new Dictionary<string, CameraDataMatrix>();

    /// <summary>
    /// The values of a matrix of floating-point numbers, or null when there is
    /// no such matrix or it does not hold exactly <paramref name="count"/> values.
    /// </summary>
    public IReadOnlyList<double>? GetFloats(string name, int count) =>
        Matrices.TryGetValue(name, out var matrix) && matrix.IsFloat && matrix.Count == count ? matrix.Floats : null;

    /// <summary>
    /// The values of a matrix of whole numbers, or null when there is no such
    /// matrix or it does not hold exactly <paramref name="count"/> values.
    /// </summary>
    public IReadOnlyList<long>? GetIntegers(string name, int count) =>
        Matrices.TryGetValue(name, out var matrix) && !matrix.IsFloat && matrix.Count == count ? matrix.Integers : null;

    /// <summary>A single floating-point number, or null when it is missing.</summary>
    public double? GetFloat(string name) => GetFloats(name, 1)?[0];

    /// <summary>A single whole number, or null when it is missing.</summary>
    public long? GetInteger(string name) => GetIntegers(name, 1)?[0];

    /// <summary>
    /// The matrix that a property list assigns to a white balance setting, for
    /// example the gains of "Sunlight" in the list <c>WhiteBalanceGains</c>.
    /// The list maps the name of the setting to the name of the matrix. When it
    /// has no entry for "Daylight", the entry for "Sunlight" is used
    /// (SRS-COL-001). Returns null when the list, the entry or the matrix is
    /// missing.
    /// </summary>
    public CameraDataMatrix? GetMatrixForWhiteBalance(string listName, string whiteBalance)
    {
        if (!PropertyLists.TryGetValue(listName, out var list)) return null;
        if (!list.TryGetValue(whiteBalance, out string? matrixName) &&
            !(whiteBalance == Daylight && list.TryGetValue(Sunlight, out matrixName)))
            return null;
        return Matrices.GetValueOrDefault(matrixName);
    }

    /// <summary>
    /// The floating-point values that a property list assigns to a white
    /// balance setting (see <see cref="GetMatrixForWhiteBalance"/>), or null
    /// when they are missing or are not exactly <paramref name="count"/> values.
    /// </summary>
    public IReadOnlyList<double>? GetFloatsForWhiteBalance(string listName, string whiteBalance, int count) =>
        GetMatrixForWhiteBalance(listName, whiteBalance) is { IsFloat: true } matrix && matrix.Count == count
            ? matrix.Floats
            : null;
}
