using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Conversion;

/// <summary>
/// The conversion of one file (section 5.2 of the architecture documentation,
/// building block <c>Conversion</c>): runs the steps of section 2 of the SRS
/// in their order, from the X3F file to the DNG, and returns the result.
/// </summary>
/// <remarks>
/// <para>
/// Progress: after each of the 11 steps of section 2 of the SRS the
/// conversion calls <see cref="StepContext.ReportProgress"/>, also after a
/// step that is switched off or omitted (SRS-JOB-021).
/// </para>
/// <para>
/// Results (section 8.3 of the architecture documentation): no exception
/// leaves the conversion. A <see cref="ConversionException"/> of a step
/// becomes the result "failed" with its cause and message (SRS-X3F-009); a
/// source file that cannot be opened or read fails with
/// <see cref="CauseCode.SourceFileNotReadable"/> and the message of Windows
/// (SRS-X3F-014); a cancel gives the result "cancelled" (SRS-JOB-017); any
/// other exception gives <see cref="CauseCode.UnexpectedError"/> with its
/// message. The notes of the steps go into the result "converted"
/// (SRS-JOB-019).
/// </para>
/// <para>
/// Cancel: besides the checks inside the long loops of the steps, the
/// cancellation signal is checked between the steps (section 6.2 of the
/// architecture documentation).
/// </para>
/// </remarks>
public sealed class FileConverter : IFileConverter
{
    /// <inheritdoc/>
    /// <remarks>
    /// The source file is opened for reading only (SRS-X3F-012); the DNG is
    /// written through <see cref="SafeFileWriter"/>, so that no partly written
    /// file remains after a failure or a cancel.
    /// </remarks>
    public ConversionResult Convert(string sourcePath, TargetFile target, ConversionOptions options,
        Action<ConversionProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sourcePath);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(options);

        var context = new StepContext(cancellationToken, progress);
        return Run(context, () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            X3fContent content = Read(sourcePath, context);
            Completed(ConversionStep.ReadFile, context);

            DngContent dng = Process(content, Path.GetFileName(sourcePath), options, context);

            // Step 11: write the DNG file.
            string? written = SafeFileWriter.Write(target, stream => DngWriter.Write(dng, stream, context), cancellationToken);
            context.ReportProgress(ConversionStep.WriteDng);
            return written is null
                ? ConversionResult.Skipped(target.Path)
                : ConversionResult.Converted(context.Notes).WithWrittenFile(written);
        });
    }

    /// <summary>Converts a file and replaces an existing file at <paramref name="targetPath"/>.</summary>
    public ConversionResult Convert(string sourcePath, string targetPath, ConversionOptions options,
        Action<ConversionProgress>? progress, CancellationToken cancellationToken) =>
        Convert(sourcePath, new TargetFile(targetPath), options, progress, cancellationToken);

    /// <summary>
    /// Converts the content of an X3F file that is already in memory, for
    /// example synthetic data of a test (section 8.9 of the architecture
    /// documentation), and writes the DNG to a stream. Step 1, reading the
    /// file, counts as done. Results as in
    /// <see cref="Convert(string, TargetFile, ConversionOptions, Action{ConversionProgress}?, CancellationToken)"/>.
    /// </summary>
    /// <param name="content">
    /// What was read from the X3F file. The steps change the layer values of
    /// its raw image in place.
    /// </param>
    /// <param name="originalFileName">The name of the X3F file, without directory, for <c>OriginalRawFileName</c> (SRS-MET-005).</param>
    /// <param name="output">
    /// Receives the DNG from its first byte to its last; it is neither flushed
    /// nor closed. Nothing is written when the file fails or is cancelled
    /// before the last step.
    /// </param>
    /// <param name="options">The switches of the image processing.</param>
    /// <param name="context">Cancellation signal, notes and progress of this conversion; one context per conversion.</param>
    public static ConversionResult Convert(X3fContent content, string originalFileName, Stream output,
        ConversionOptions options, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(originalFileName);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(context);

        return Run(context, () =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            Completed(ConversionStep.ReadFile, context);

            DngContent dng = Process(content, originalFileName, options, context);

            // Step 11: write the DNG file.
            DngWriter.Write(dng, output, context);
            context.ReportProgress(ConversionStep.WriteDng);
            return ConversionResult.Converted(context.Notes);
        });
    }

    /// <summary>Runs a conversion and turns its end into a result (section 8.3 of the architecture documentation).</summary>
    private static ConversionResult Run(StepContext context, Func<ConversionResult> convert)
    {
        try
        {
            return convert();
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            return ConversionResult.Cancelled();
        }
        catch (ConversionException exception)
        {
            return ConversionResult.Failed(exception.Cause, exception.Message);
        }
        catch (Exception exception)
        {
            return ConversionResult.Failed(CauseCode.UnexpectedError, exception.Message);
        }
    }

    /// <summary>
    /// Step 1: reads the X3F file. A file that cannot be opened or read fails
    /// with <see cref="CauseCode.SourceFileNotReadable"/> and the message of
    /// Windows (SRS-X3F-014, SRS-JOB-020).
    /// </summary>
    private static X3fContent Read(string sourcePath, StepContext context)
    {
        try
        {
            return X3fReader.Read(sourcePath, context.CancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ConversionException(CauseCode.SourceFileNotReadable, exception.Message, exception);
        }
    }

    /// <summary>Reports that a step is done and checks the cancellation signal before the next one.</summary>
    private static void Completed(ConversionStep step, StepContext context)
    {
        context.ReportProgress(step);
        context.CancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Steps 2 to 10 of section 2 of the SRS; returns what the DNG writer stores.</summary>
    private static DngContent Process(X3fContent content, string originalFileName, ConversionOptions options, StepContext context)
    {
        RawImage image = content.RawImage;
        CameraData cameraData = content.CameraData;

        // Step 2: black level and white level. The other basic data
        // (SRS-X3F-009) are checked here as well, before the image is changed:
        // the active area and the colour values (white balance gains of the
        // shot and of "Overcast", colour matrix). The colour values also give
        // the notes of SRS-COL-004 and SRS-COL-005.
        BlackAndWhiteLevel levels = LevelStep.Determine(cameraData, image, context);
        PixelRectangle activeArea = ActiveAreaStep.Determine(cameraData, image, context);
        ColorValues colors = ColorValuesStep.Compute(cameraData, content.Header, content.Properties, options.ColorModeMatrix, context);
        // The standard deviation of the light-shielded areas for step 4
        // (appendix B, step 1), measured like the black level on the layer
        // values as read, before step 3 replaces defective pixels in these
        // areas: as the prototype does and as the project owner decided, so
        // that the noise reduction gives the layer values of the reference
        // DNGs of R3 (TC-F-03); measured after step 3 it differs in some
        // values per file.
        IReadOnlyList<double> blackDeviation = ColorNoiseReductionStep.MeasureBlackDeviation(image, levels, cameraData, context);
        Completed(ConversionStep.BlackAndWhiteLevel, context);

        // Step 3: replace defective pixels.
        DefectivePixelStep.Apply(cameraData, image, context);
        Completed(ConversionStep.DefectivePixels, context);

        // Step 4: reduce the colour noise, if switched on, and with it the
        // luminance noise (SRS-PRC-025). Switched on, the
        // layer values and the levels are stored with steps four times as
        // fine from here on (SRS-PRC-008); all later steps use these levels.
        levels = ColorNoiseReductionStep.Apply(image, levels, blackDeviation, activeArea, colors,
            options.ColorNoiseReduction, options.LuminanceNoiseReduction, context);
        Completed(ConversionStep.ColorNoiseReduction, context);

        // Step 5: set saturated pixels to the white level.
        SaturatedPixelStep.Apply(cameraData, image, levels, context);
        Completed(ConversionStep.SaturatedPixels, context);

        // Step 6: compute the border correction tables, with the additional
        // border correction (SRS-PRC-016 to SRS-PRC-018). Null when they are
        // not available (SRS-PRC-014): the steps below then run without them.
        BorderCorrectionTables? borderCorrection = BorderCorrectionStep.Compute(cameraData, content.Properties, context);
        if (borderCorrection is not null)
        {
            borderCorrection = AdditionalBorderCorrectionStep.Apply(borderCorrection, cameraData, content.Header,
                options.AdditionalBorderCorrection, context);
        }
        Completed(ConversionStep.BorderCorrectionTables, context);

        // Step 7: desaturate dark tones, if switched on.
        if (options.DarkToneDesaturation)
            DarkToneDesaturationStep.Apply(image, levels, colors, activeArea, borderCorrection, context);
        Completed(ConversionStep.DarkToneDesaturation, context);

        // Step 8: desaturate highlights, if switched on.
        if (options.HighlightDesaturation)
            HighlightDesaturationStep.Apply(image, levels, colors, activeArea, borderCorrection, context);
        Completed(ConversionStep.HighlightDesaturation, context);

        // The blue tone adjustment acts only on shots in the colour mode that its
        // table fits; the others are converted as with the switch off (SRS-COL-022).
        bool blueToneAdjustment = options.BlueToneAdjustment
            && BlueToneAdjustment.ActsOn(ColorValuesStep.GetColorMode(cameraData, content.Header, content.Properties));

        // Step 9: compute the colour profiles.
        ColorProfile profile = ColorProfileStep.Compute(colors, blueToneAdjustment, context);
        Completed(ConversionStep.ColorProfile, context);

        // Step 10: compute the preview images.
        PreviewImages previews = PreviewRenderer.Render(image, activeArea, levels, colors, borderCorrection, blueToneAdjustment, context);
        Completed(ConversionStep.PreviewImages, context);

        return new DngContent
        {
            Image = image,
            ActiveArea = activeArea,
            Levels = levels,
            Profile = profile,
            Previews = previews,
            Rotation = content.Header.Rotation,
            Properties = content.Properties,
            OriginalFileName = originalFileName,
            BorderCorrection = borderCorrection,
        };
    }
}
