namespace MerrillConverter.Core.Processing;

/// <summary>
/// The border correction tables of the three layers (SRS-PRC-011 to
/// SRS-PRC-017): computed by the step "border correction tables", used by
/// the desaturations and the preview images, stored as one <c>GainMap</c> per
/// layer (SRS-DNG-007). They are never applied to the stored layer values
/// (SRS-PRC-015). When they are not available (SRS-PRC-014) there is no
/// object of this type; the steps that use them get null.
/// </summary>
public sealed class BorderCorrectionTables
{
    private readonly BorderCorrectionTable[] _layers;

    /// <param name="layers">
    /// The table of the first (bottom), second (middle) and third (top)
    /// layer. The tables may differ in their number of points.
    /// </param>
    /// <exception cref="ArgumentException">Not exactly three tables, or a table is null.</exception>
    public BorderCorrectionTables(IReadOnlyList<BorderCorrectionTable> layers)
    {
        _layers = ValueCopy.Exactly(layers, 3, nameof(layers));
        if (_layers.Any(table => table is null))
            throw new ArgumentException("Every layer needs a table.", nameof(layers));
    }

    /// <summary>The tables by layer: index 0 is the first (bottom), 1 the second, 2 the third layer.</summary>
    public IReadOnlyList<BorderCorrectionTable> Layers => _layers;
}
