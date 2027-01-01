namespace MerrillConverter.Core;

/// <summary>
/// What every processing step of a conversion gets besides its data: the
/// cancellation signal, the notes of the result and the progress report
/// (section 6.2 of the architecture documentation, SRS-JOB-017,
/// SRS-JOB-019, SRS-JOB-021). One context belongs to the conversion of one
/// file.
/// </summary>
/// <remarks>
/// <para>
/// Cancel: a step checks <see cref="CancellationToken"/> inside its long
/// loops, once per image row or strip, with
/// <c>CancellationToken.ThrowIfCancellationRequested()</c>. A parallel loop
/// passes <see cref="ParallelOptions"/> to <c>Parallel.For</c>; a cancel then
/// ends the loop with a single <see cref="OperationCanceledException"/>, not
/// an <see cref="AggregateException"/>. A step does not catch the
/// <see cref="OperationCanceledException"/>; the conversion turns it into the
/// result "cancelled".
/// </para>
/// <para>
/// Notes: a step that is omitted because data that only it needs are missing
/// adds its note with <see cref="AddNote"/> and returns normally
/// (SRS-X3F-010). Missing basic data are reported with a
/// <see cref="ConversionException"/> instead (SRS-X3F-009).
/// </para>
/// <para>
/// Progress: the conversion calls <see cref="ReportProgress"/> after each step
/// of section 2 of the SRS, in their order, also after a step that is
/// switched off or omitted, so that the share grows steadily to 1. A step
/// does not report progress itself.
/// </para>
/// </remarks>
public sealed class StepContext
{
    /// <summary>Number of steps of section 2 of the SRS.</summary>
    public const int StepCount = 11;

    private readonly List<NoteCode> _notes = [];
    private readonly Action<ConversionProgress>? _progress;

    /// <param name="cancellationToken">The cancellation signal of the run.</param>
    /// <param name="progress">Receives the progress reports; null when nobody follows them.</param>
    public StepContext(CancellationToken cancellationToken = default, Action<ConversionProgress>? progress = null)
    {
        CancellationToken = cancellationToken;
        _progress = progress;
    }

    /// <summary>The cancellation signal, checked by the steps inside their long loops.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>Options for <c>Parallel.For</c> that carry the cancellation signal.</summary>
    public ParallelOptions ParallelOptions => new() { CancellationToken = CancellationToken };

    /// <summary>The notes added so far, each once, in the order in which they were added.</summary>
    public IReadOnlyList<NoteCode> Notes
    {
        get
        {
            lock (_notes) return [.. _notes];
        }
    }

    /// <summary>Adds a note to the result; a note that is already there is not added again.</summary>
    public void AddNote(NoteCode note)
    {
        lock (_notes)
        {
            if (!_notes.Contains(note)) _notes.Add(note);
        }
    }

    /// <summary>Reports that <paramref name="completedStep"/> is done (SRS-JOB-021).</summary>
    public void ReportProgress(ConversionStep completedStep) =>
        _progress?.Invoke(new ConversionProgress(completedStep, ((int)completedStep + 1) / (double)StepCount));
}
