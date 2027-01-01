namespace MerrillConverter.Core;

/// <summary>The steps of the conversion of one file, in the order of section 2 of the SRS.</summary>
public enum ConversionStep
{
    /// <summary>1. Read the X3F file: file header, property list, camera data, raw image.</summary>
    ReadFile,

    /// <summary>2. Determine black level and white level.</summary>
    BlackAndWhiteLevel,

    /// <summary>3. Replace defective pixels.</summary>
    DefectivePixels,

    /// <summary>4. Reduce the colour noise, if switched on.</summary>
    ColorNoiseReduction,

    /// <summary>5. Set saturated pixels to the white level.</summary>
    SaturatedPixels,

    /// <summary>6. Compute the border correction tables.</summary>
    BorderCorrectionTables,

    /// <summary>7. Desaturate dark tones, if switched on.</summary>
    DarkToneDesaturation,

    /// <summary>8. Desaturate highlights, if switched on.</summary>
    HighlightDesaturation,

    /// <summary>9. Compute the colour profile.</summary>
    ColorProfile,

    /// <summary>10. Compute the preview images.</summary>
    PreviewImages,

    /// <summary>11. Write the DNG file.</summary>
    WriteDng,
}

/// <summary>
/// A progress report of the conversion of one file (SRS-JOB-021): the step
/// that has just been completed and the share of the steps that are done.
/// </summary>
/// <param name="CompletedStep">The step that has just been completed.</param>
/// <param name="Fraction">
/// The share of the steps of section 2 of the SRS that are done, from above 0
/// to 1: the number of the completed step divided by
/// <see cref="StepContext.StepCount"/>. 1 after the last step.
/// </param>
public readonly record struct ConversionProgress(ConversionStep CompletedStep, double Fraction);
