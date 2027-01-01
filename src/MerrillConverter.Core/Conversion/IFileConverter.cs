namespace MerrillConverter.Core.Conversion;

/// <summary>
/// The conversion of one file as the run uses it (sections 6.1 and 8.9 of the
/// architecture documentation). The conversion of the library implements it;
/// a test replaces it by a stand-in.
/// </summary>
public interface IFileConverter
{
    /// <summary>
    /// Converts one X3F file into one DNG file.
    /// </summary>
    /// <remarks>
    /// <para>
    /// No exception leaves the conversion (section 8.3 of the architecture
    /// documentation): every failure is a result "failed" with its cause, a
    /// cancel is the result "cancelled" (SRS-JOB-017, SRS-JOB-018).
    /// </para>
    /// <para>
    /// The DNG file is written at the path of <paramref name="target"/>. The
    /// run has applied the rule for an existing target file already; when a
    /// file exists there all the same, <paramref name="target"/> says what
    /// happens (SRS-JOB-010). Missing directories are created; the file is
    /// written under a temporary name and renamed when complete
    /// (<see cref="SafeFileWriter"/>).
    /// </para>
    /// <para>
    /// Several conversions run at the same time on threads of the thread
    /// pool; <paramref name="progress"/> is called on the thread of the
    /// conversion.
    /// </para>
    /// </remarks>
    /// <param name="sourcePath">The full path of the X3F file.</param>
    /// <param name="target">The path of the DNG file and what happens when a file exists there.</param>
    /// <param name="options">The switches of the image processing.</param>
    /// <param name="progress">Receives the progress after each step (SRS-JOB-021); null when nobody follows it.</param>
    /// <param name="cancellationToken">The cancellation signal of the run.</param>
    /// <returns>
    /// The result of the file: converted with its notes and the written file,
    /// skipped because a file exists, cancelled, or failed with its cause.
    /// </returns>
    ConversionResult Convert(
        string sourcePath,
        TargetFile target,
        ConversionOptions options,
        Action<ConversionProgress>? progress,
        CancellationToken cancellationToken);
}
