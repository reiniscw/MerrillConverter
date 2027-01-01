namespace MerrillConverter.Core.Conversion;

/// <summary>
/// The switches of the image processing (SRS-UI-006). A new object holds the
/// values of a fresh installation (SRS-UI-007).
/// </summary>
/// <remarks>
/// Target directory, rule for an existing target file and inclusion of
/// subdirectories are options of the run and of the file list, not of the
/// conversion of one file.
/// </remarks>
public sealed record ConversionOptions
{
    /// <summary>Colour noise reduction (SRS-PRC-006); on in a fresh installation.</summary>
    public bool ColorNoiseReduction { get; init; } = true;

    /// <summary>
    /// Luminance noise reduction (SRS-PRC-025); on in a fresh installation.
    /// It acts only together with <see cref="ColorNoiseReduction"/> (SRS-PRC-027).
    /// </summary>
    public bool LuminanceNoiseReduction { get; init; } = true;

    /// <summary>Desaturation of dark tones (SRS-PRC-019); on in a fresh installation.</summary>
    public bool DarkToneDesaturation { get; init; } = true;

    /// <summary>Highlight desaturation (SRS-PRC-022); off in a fresh installation.</summary>
    public bool HighlightDesaturation { get; init; }

    /// <summary>Additional border correction (SRS-PRC-016); on in a fresh installation.</summary>
    public bool AdditionalBorderCorrection { get; init; } = true;

    /// <summary>Colour matrix of the colour mode (SRS-COL-004); off in a fresh installation.</summary>
    public bool ColorModeMatrix { get; init; }

    /// <summary>
    /// Blue tone adjustment (SRS-COL-015); on in a fresh installation from version
    /// 0.3.0 on (OP-171). It acts only on shots in the colour mode Neutral (SRS-COL-022).
    /// </summary>
    public bool BlueToneAdjustment { get; init; } = true;
}
