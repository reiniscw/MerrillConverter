using MerrillConverter.Core.Conversion;

namespace MerrillConverter.Core.Batch;

/// <summary>
/// A run over the files of a planned run (section 6.1 of the architecture
/// documentation, SRS-JOB-011 to SRS-JOB-019, SRS-JOB-022): several
/// conversions at the same time, one result per file, progress, cancel.
/// </summary>
/// <remarks>
/// <para>
/// The events are raised on threads of the run, one at a time and in the
/// order of the changes; a handler must return quickly and passes the values
/// on to the thread of the user interface itself. An exception of a handler
/// ends the run with this exception.
/// </para>
/// <para>
/// Cancel: when the cancellation signal is set, no further file is started;
/// conversions in progress stop and end as "cancelled"; files not started get
/// the result "cancelled" (SRS-JOB-017, SRS-JOB-018). Every file gets exactly
/// one result, also after a cancel.
/// </para>
/// </remarks>
public sealed class ConversionRun
{
    private readonly IFileConverter _converter;

    /// <param name="converter">The conversion of one file; a test passes a stand-in.</param>
    public ConversionRun(IFileConverter converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        _converter = converter;
    }

    /// <summary>
    /// The conversion of a file begins; the value is the index of the file in
    /// the plan. Not raised for a file that is skipped or cancelled before.
    /// </summary>
    public event EventHandler<int>? FileStarted;

    /// <summary>A file has its result (SRS-JOB-018); raised once per file.</summary>
    public event EventHandler<RunFileResult>? FileCompleted;

    /// <summary>
    /// The progress of the run has grown (SRS-JOB-022): the mean of the
    /// progress of its files, where a file with a result counts as 1, a file
    /// in conversion with the share of its steps that are done and a file not
    /// yet started as 0. The value grows from above 0 to 1; 1 is raised when
    /// the last file has its result.
    /// </summary>
    public event EventHandler<double>? ProgressChanged;

    /// <summary>Executes a run (SRS-JOB-013).</summary>
    /// <param name="plan">The files with their target paths, planned before the run starts.</param>
    /// <param name="options">The switches of the image processing.</param>
    /// <param name="parallelConversions">
    /// The number of conversions at the same time
    /// (<see cref="ConversionConcurrency.Compute"/>); at least 1.
    /// </param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The result of each file, in the order of the plan.</returns>
    public async Task<IReadOnlyList<ConversionResult>> ExecuteAsync(
        RunPlan plan,
        ConversionOptions options,
        int parallelConversions,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(parallelConversions, 1);

        var state = new RunState(this, plan.Files.Count);
        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = parallelConversions };

        // The files are taken in the order of the plan, so that a file that
        // waits for a preceding file never waits for one not yet started.
        await Parallel.ForEachAsync(
            Enumerable.Range(0, plan.Files.Count),
            parallelOptions,
            async (index, _) =>
            {
                PlannedFile file = plan.Files[index];
                if (file.PrecedingFile is int preceding)
                {
                    await state.WaitForResultAsync(preceding).ConfigureAwait(false);
                }

                ConversionResult result =
                    cancellationToken.IsCancellationRequested ? ConversionResult.Cancelled()
                    : file.IsSkipped ? ConversionResult.Skipped(file.TargetPath)
                    : Convert(file, plan.GetTarget(index), options, state, index, cancellationToken);
                state.Complete(index, result);
            }).ConfigureAwait(false);

        return state.Results;
    }

    // A failure of one file does not leave the run (SRS-JOB-015): the
    // conversion returns its result; an exception that escapes it all the
    // same becomes "failed" with the cause "unexpected error".
    private ConversionResult Convert(
        PlannedFile file,
        TargetFile target,
        ConversionOptions options,
        RunState state,
        int index,
        CancellationToken cancellationToken)
    {
        state.Start(index);
        try
        {
            ConversionResult result = _converter.Convert(
                file.SourcePath,
                target,
                options,
                progress => state.ReportFileProgress(index, progress.Fraction),
                cancellationToken);
            return result.WrittenFile is null ? result.WithWrittenFile(target.Path) : result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ConversionResult.Cancelled();
        }
        catch (Exception ex)
        {
            return ConversionResult.Failed(CauseCode.UnexpectedError, ex.Message);
        }
    }

    /// <summary>Results and progress of one execution.</summary>
    private sealed class RunState
    {
        private readonly ConversionRun _run;
        private readonly ConversionResult?[] _results;
        private readonly double[] _fractions;
        private readonly TaskCompletionSource[] _ended;
        private readonly Lock _gate = new();
        private double _reported;

        public RunState(ConversionRun run, int count)
        {
            _run = run;
            _results = new ConversionResult?[count];
            _fractions = new double[count];
            _ended = new TaskCompletionSource[count];
            for (int i = 0; i < count; i++)
            {
                _ended[i] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }

        public IReadOnlyList<ConversionResult> Results => [.. _results.Select(r => r!)];

        public Task WaitForResultAsync(int index) => _ended[index].Task;

        public void Start(int index)
        {
            try
            {
                lock (_gate)
                {
                    _run.FileStarted?.Invoke(_run, index);
                }
            }
            catch
            {
                // The file gets no result then; no other file waits for it for ever.
                _ended[index].SetResult();
                throw;
            }
        }

        public void ReportFileProgress(int index, double fraction)
        {
            lock (_gate)
            {
                if (_results[index] is not null || !(fraction > _fractions[index]))
                {
                    return;
                }

                _fractions[index] = Math.Min(fraction, 1);
                RaiseProgress();
            }
        }

        public void Complete(int index, ConversionResult result)
        {
            try
            {
                lock (_gate)
                {
                    _results[index] = result;
                    _fractions[index] = 1;
                    _run.FileCompleted?.Invoke(_run, new RunFileResult(index, result));
                    RaiseProgress();
                }
            }
            finally
            {
                // Also when a handler throws, so that no file waits for ever.
                _ended[index].SetResult();
            }
        }

        private void RaiseProgress()
        {
            double progress = _fractions.Sum() / _fractions.Length;
            if (progress > _reported)
            {
                _reported = progress;
                _run.ProgressChanged?.Invoke(_run, progress);
            }
        }
    }
}

/// <summary>The result of one file of a run.</summary>
/// <param name="Index">The index of the file in the plan.</param>
/// <param name="Result">Its result.</param>
public sealed record RunFileResult(int Index, ConversionResult Result);
