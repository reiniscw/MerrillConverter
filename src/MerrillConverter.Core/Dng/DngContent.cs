using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Dng;

/// <summary>
/// Everything that the DNG writer stores in one DNG file (sections 3.4 to 3.6
/// of the SRS), as the steps before it have computed it.
/// </summary>
public sealed class DngContent
{
    /// <summary>The layer values after all processing steps, in the size of the stored image (SRS-DNG-002).</summary>
    public required RawImage Image { get; init; }

    /// <summary>The active area in the stored image (SRS-DNG-003).</summary>
    public required PixelRectangle ActiveArea { get; init; }

    /// <summary>Black level and white level of <see cref="Image"/> (SRS-DNG-004).</summary>
    public required BlackAndWhiteLevel Levels { get; init; }

    /// <summary>The computed values of the colour profiles (section 3.3 of the SRS).</summary>
    public required ColorProfile Profile { get; init; }

    /// <summary>The two preview images (section 3.5 of the SRS).</summary>
    public required PreviewImages Previews { get; init; }

    /// <summary>The rotation from the file header, in degrees, from which <c>Orientation</c> is derived (SRS-DNG-010).</summary>
    public required uint Rotation { get; init; }

    /// <summary>
    /// The property list of the X3F file: the shot data of table 1 of the SRS
    /// (SRS-MET-001) and <c>Make</c> and <c>Model</c> (SRS-DNG-009).
    /// </summary>
    public required PropertyList Properties { get; init; }

    /// <summary>The name of the X3F file, without directory, for <c>OriginalRawFileName</c> (SRS-MET-005).</summary>
    public required string OriginalFileName { get; init; }

    /// <summary>
    /// The border correction tables, stored as one <c>GainMap</c> per layer in
    /// <c>OpcodeList2</c> (SRS-DNG-007); null when they are not available
    /// (SRS-PRC-014): the DNG then holds no <c>OpcodeList2</c>.
    /// </summary>
    public BorderCorrectionTables? BorderCorrection { get; init; }
}
