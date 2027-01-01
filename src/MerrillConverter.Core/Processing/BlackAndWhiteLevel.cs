namespace MerrillConverter.Core.Processing;

/// <summary>
/// Black level and white level of the three layers (SRS-PRC-001,
/// SRS-PRC-003, SRS-DNG-004), in the steps of the layer values of the
/// <see cref="X3f.RawImage"/> they belong to. Index 0 is the first (bottom)
/// layer, 1 the second (middle), 2 the third (top) layer.
/// </summary>
/// <remarks>
/// When the colour noise reduction stores the layer values with steps four
/// times as fine, it replaces this object by one with both levels multiplied
/// by 4 (SRS-PRC-008).
/// </remarks>
public sealed class BlackAndWhiteLevel
{
    private readonly double[] _blackLevel;
    private readonly int[] _whiteLevel;

    /// <param name="blackLevel">Three values, one per layer.</param>
    /// <param name="whiteLevel">Three values, one per layer.</param>
    /// <exception cref="ArgumentException">Not exactly three values per level.</exception>
    public BlackAndWhiteLevel(IReadOnlyList<double> blackLevel, IReadOnlyList<int> whiteLevel)
    {
        _blackLevel = ValueCopy.Exactly(blackLevel, 3, nameof(blackLevel));
        _whiteLevel = ValueCopy.Exactly(whiteLevel, 3, nameof(whiteLevel));
    }

    /// <summary>The measured black level per layer, not rounded to a whole number (SRS-DNG-004).</summary>
    public IReadOnlyList<double> BlackLevel => _blackLevel;

    /// <summary>The white level per layer.</summary>
    public IReadOnlyList<int> WhiteLevel => _whiteLevel;
}
