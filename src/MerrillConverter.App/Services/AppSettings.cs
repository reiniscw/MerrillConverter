using MerrillConverter.App.Resources;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;

namespace MerrillConverter.App.Services;

/// <summary>
/// The settings that the application stores (SRS-SET-001): all conversion
/// options of SRS-UI-006 including the target directory, the language, and size
/// and place of the main window. The file list is not part of them (SRS-SET-002). A new object holds the
/// values of a fresh installation (SRS-UI-007).
/// </summary>
public sealed record AppSettings
{
    /// <summary>
    /// The target directory; <see langword="null"/> when none is set, so that
    /// the DNG files are written beside the X3F files (SRS-JOB-004).
    /// </summary>
    public string? TargetDirectory { get; init; }

    /// <summary>The rule for an existing target file; "skip" in a fresh installation.</summary>
    public ExistingTargetFileRule ExistingTargetFile { get; init; } = ExistingTargetFileRule.Skip;

    /// <summary>Inclusion of subdirectories when a directory is added; off in a fresh installation.</summary>
    public bool IncludeSubdirectories { get; init; }

    /// <summary>The switches of the image processing, with their own fresh values.</summary>
    public ConversionOptions Conversion { get; init; } = new();

    /// <summary>
    /// The language chosen by the user; <see langword="null"/> as long as none
    /// is stored (SRS-UI-016).
    /// </summary>
    public UiLanguage? Language { get; init; }

    /// <summary>Size and place of the main window when it was last closed; <see langword="null"/> as long as none is stored (SRS-SET-008).</summary>
    public WindowPlacement? Window { get; init; }
}
