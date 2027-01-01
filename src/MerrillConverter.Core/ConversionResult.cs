namespace MerrillConverter.Core;

/// <summary>
/// The result of one file (SRS-JOB-018, SRS-JOB-019, section 8.3 of the
/// architecture documentation): converted, skipped, cancelled, or failed with
/// a cause. Only the result "converted" carries notes and the path of the
/// written file, only "failed" a cause, only "skipped" the path of the
/// existing file.
/// </summary>
public sealed class ConversionResult
{
    private ConversionResult(ResultStatus status, CauseCode? cause, string? causeMessage, NoteCode[] notes, string? existingFile = null, string? writtenFile = null)
    {
        Status = status;
        Cause = cause;
        CauseMessage = causeMessage;
        Notes = notes;
        ExistingFile = existingFile;
        WrittenFile = writtenFile;
    }

    /// <summary>Which of the four results it is.</summary>
    public ResultStatus Status { get; }

    /// <summary>Why the file failed; null unless <see cref="Status"/> is <see cref="ResultStatus.Failed"/>.</summary>
    public CauseCode? Cause { get; }

    /// <summary>
    /// A text that the application may add to the text of the cause: the
    /// message of Windows for <see cref="CauseCode.SourceFileNotReadable"/>
    /// and <see cref="CauseCode.WriteFailed"/> (SRS-JOB-020), the message of the exception for
    /// <see cref="CauseCode.UnexpectedError"/> (section 8.3 of the
    /// architecture documentation). Null when there is none.
    /// </summary>
    public string? CauseMessage { get; }

    /// <summary>
    /// The notes of a converted file, each once, in the order in which they
    /// arose (SRS-JOB-019). Empty for the other results.
    /// </summary>
    public IReadOnlyList<NoteCode> Notes { get; }

    /// <summary>
    /// The path of the target file that exists, so that the application can
    /// say where it is (SRS-UI-004); null unless <see cref="Status"/> is
    /// <see cref="ResultStatus.Skipped"/>.
    /// </summary>
    public string? ExistingFile { get; }

    /// <summary>
    /// The path of the DNG file that was written (SRS-JOB-023), also when the
    /// rule "rename" gave it another name. The conversion or the run sets it; null unless
    /// <see cref="Status"/> is <see cref="ResultStatus.Converted"/>.
    /// </summary>
    public string? WrittenFile { get; }

    /// <summary>The DNG file was written; <paramref name="notes"/> name the omitted steps.</summary>
    public static ConversionResult Converted(IEnumerable<NoteCode>? notes = null) =>
        new(ResultStatus.Converted, null, null, notes?.Distinct().ToArray() ?? []);

    /// <summary>The file was skipped because its target file exists.</summary>
    /// <param name="existingFile">The path of the target file.</param>
    public static ConversionResult Skipped(string existingFile)
    {
        ArgumentException.ThrowIfNullOrEmpty(existingFile);
        return new(ResultStatus.Skipped, null, null, [], existingFile);
    }

    /// <summary>The result "converted" with the path of the DNG file; every other result stays as it is.</summary>
    /// <param name="path">The path under which the DNG file was written.</param>
    public ConversionResult WithWrittenFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Status == ResultStatus.Converted ? new(Status, null, null, [.. Notes], writtenFile: path) : this;
    }

    /// <summary>The file was not started or its conversion was stopped on cancel.</summary>
    public static ConversionResult Cancelled() => new(ResultStatus.Cancelled, null, null, []);

    /// <summary>The file could not be converted.</summary>
    /// <param name="cause">Why.</param>
    /// <param name="causeMessage">See <see cref="CauseMessage"/>.</param>
    public static ConversionResult Failed(CauseCode cause, string? causeMessage = null) =>
        new(ResultStatus.Failed, cause, causeMessage, []);
}
