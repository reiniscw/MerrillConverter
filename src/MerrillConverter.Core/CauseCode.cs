namespace MerrillConverter.Core;

/// <summary>
/// The cause of the result "failed" (section 8.3 of the architecture
/// documentation). The library returns the code; the application turns it
/// into a text in the language of the user interface (SRS-JOB-020).
/// </summary>
/// <remarks>
/// The causes "... missing" stand for data that are missing or cannot be
/// interpreted (SRS-X3F-009).
/// </remarks>
public enum CauseCode
{
    /// <summary>The file does not start with the identifier <c>FOVb</c> (SRS-X3F-001).</summary>
    NotAnX3fFile,

    /// <summary>
    /// The file comes from a camera that is not supported: format version 4.0
    /// or higher (SRS-X3F-003), or camera data or raw image in a data format
    /// other than those of the Merrill cameras (SRS-X3F-005).
    /// </summary>
    CameraNotSupported,

    /// <summary>
    /// The file header is missing or cannot be interpreted (SRS-X3F-009); also
    /// when the directory of the sections cannot be read, for example in a
    /// cut-off file (decision of the project owner).
    /// </summary>
    FileHeaderMissing,

    /// <summary>The camera data are missing or cannot be interpreted (SRS-X3F-009).</summary>
    CameraDataMissing,

    /// <summary>The raw image is missing or cannot be decoded (SRS-X3F-009).</summary>
    RawImageMissing,

    /// <summary>
    /// The areas for the black level are missing or cannot be interpreted
    /// (SRS-X3F-009, SRS-PRC-001).
    /// </summary>
    BlackLevelAreasMissing,

    /// <summary>
    /// The white level is missing: neither <c>ImageDepth</c> nor
    /// <c>RawSaturationLevel</c> can be used (SRS-X3F-009, SRS-PRC-003).
    /// </summary>
    WhiteLevelMissing,

    /// <summary>
    /// The active area is missing or cannot be interpreted:
    /// <c>ActiveImageArea</c> or <c>KeepImageArea</c> (SRS-X3F-009).
    /// </summary>
    ActiveAreaMissing,

    /// <summary>
    /// The white balance gains for the white balance setting of the shot are
    /// missing (SRS-X3F-009, SRS-COL-002).
    /// </summary>
    WhiteBalanceGainsMissing,

    /// <summary>
    /// The white balance gains for the white balance setting "Overcast" are
    /// missing (SRS-X3F-009, SRS-COL-009).
    /// </summary>
    OvercastGainsMissing,

    /// <summary>
    /// The colour matrix for the white balance setting of the shot
    /// (<c>WhiteBalanceColorCorrections</c>) is missing (SRS-X3F-009,
    /// SRS-COL-003).
    /// </summary>
    ColorMatrixMissing,

    /// <summary>
    /// The source file cannot be opened or read, for example because it does
    /// not exist, because access to it is denied or because of a read error
    /// (SRS-X3F-014, OP-126). The result may carry the message of Windows
    /// (SRS-JOB-020).
    /// </summary>
    SourceFileNotReadable,

    /// <summary>
    /// The DNG file cannot be written (SRS-JOB-016). The result may carry the
    /// message of Windows (SRS-JOB-020).
    /// </summary>
    WriteFailed,

    /// <summary>
    /// An unexpected error; the result carries the message of the exception
    /// (section 8.3 of the architecture documentation).
    /// </summary>
    UnexpectedError,
}
