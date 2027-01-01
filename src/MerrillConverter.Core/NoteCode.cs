namespace MerrillConverter.Core;

/// <summary>
/// A note that a result carries in addition: a processing step that was
/// omitted because the camera data that only this step needs are missing
/// (SRS-X3F-010, SRS-JOB-019). The library returns the code; the application
/// turns it into a text in the language of the user interface (SRS-JOB-020).
/// </summary>
public enum NoteCode
{
    /// <summary>"border correction not available" (SRS-PRC-014).</summary>
    BorderCorrectionNotAvailable,

    /// <summary>"additional border correction not available" (SRS-PRC-018).</summary>
    AdditionalBorderCorrectionNotAvailable,

    /// <summary>"colour matrix of the colour mode not available" (SRS-COL-004).</summary>
    ColorModeMatrixNotAvailable,

    /// <summary>"ISO values not available" (SRS-COL-005).</summary>
    IsoValuesNotAvailable,
}
