using MerrillConverter.Core.Conversion;

namespace MerrillConverter.Core.Tests.Batch;

/// <summary>
/// A stand-in for the conversion of one file (section 6.2 of the test
/// concept): it does what the test tells it and records its calls.
/// </summary>
internal sealed class StandInConverter(
    Func<StandInConverter.Call, ConversionResult> convert) : IFileConverter
{
    private readonly List<Call> _calls = [];
    private int _running;
    private int _mostRunning;

    /// <summary>The calls, in the order in which they started.</summary>
    public IReadOnlyList<Call> Calls
    {
        get
        {
            lock (_calls) return [.. _calls];
        }
    }

    /// <summary>The largest number of conversions that were in progress at the same time.</summary>
    public int MostRunning => Volatile.Read(ref _mostRunning);

    /// <summary>A stand-in that reports every step of the conversion and returns <paramref name="result"/>.</summary>
    public static StandInConverter Returning(ConversionResult result) =>
        new(call =>
        {
            call.ReportAllSteps();
            return result;
        });

    public ConversionResult Convert(
        string sourcePath,
        TargetFile target,
        ConversionOptions options,
        Action<ConversionProgress>? progress,
        CancellationToken cancellationToken)
    {
        var call = new Call(sourcePath, target.Path, options, progress, cancellationToken);
        lock (_calls) _calls.Add(call);

        int running = Interlocked.Increment(ref _running);
        int most;
        do
        {
            most = Volatile.Read(ref _mostRunning);
        }
        while (running > most && Interlocked.CompareExchange(ref _mostRunning, running, most) != most);

        try
        {
            return convert(call);
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }
    }

    /// <summary>One call of the conversion.</summary>
    public sealed record Call(
        string SourcePath,
        string TargetPath,
        ConversionOptions Options,
        Action<ConversionProgress>? Progress,
        CancellationToken CancellationToken)
    {
        /// <summary>The name of the source file.</summary>
        public string Name => Path.GetFileName(SourcePath);

        /// <summary>Reports the steps up to <paramref name="lastStep"/> as a conversion does.</summary>
        public void ReportSteps(ConversionStep lastStep)
        {
            var context = new StepContext(CancellationToken, Progress);
            for (var step = ConversionStep.ReadFile; step <= lastStep; step++)
            {
                context.ReportProgress(step);
            }
        }

        /// <summary>Reports all steps as a conversion does.</summary>
        public void ReportAllSteps() => ReportSteps(ConversionStep.WriteDng);
    }
}
