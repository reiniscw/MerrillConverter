using System.Collections.Concurrent;
using System.Diagnostics;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Batch;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// The cancel of a run with the real conversion (WP-5.1, WP-5.6; TC-F-13 of
/// section 6.4 of the test concept). It runs alone, so that the time it
/// measures does not depend on other tests that load the processors.
/// </summary>
[Collection(nameof(RunCollection))]
public class RunCancelFileTests
{
    private const int FileCount = 12;
    private const int ParallelConversions = 3;
    private static readonly TimeSpan MostTimeAfterCancel = TimeSpan.FromSeconds(2);

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    // TC-F-13: a run with 12 files is cancelled while conversions are in
    // progress. The run ends within 2 seconds; files that were complete stay
    // and are valid DNGs; no temporary and no partly written file remains;
    // stopped and not started files have the result "cancelled"; every file
    // has exactly one result (SRS-JOB-017, SRS-JOB-018).
    [Fact]
    public async Task TC_F_13_CancelWhileConversionsAreInProgress_EndsWithinTwoSeconds_AndLeavesNoUnfinishedFile()
    {
        using var folder = new TemporaryFolder();
        IReadOnlyList<string> sources = RunSourceFiles.Take(FileCount, Path.Combine(folder.Path, "copies"));
        string targetDirectory = Path.Combine(folder.Path, "target");
        var fileList = new FileList();
        fileList.AddFiles(sources);
        Assert.Equal(FileCount, fileList.Entries.Count);
        RunPlan plan = RunPlan.Create(fileList.Entries, targetDirectory, ExistingTargetFileRule.Rename);

        var converter = new ObservedConverter(new FileConverter());
        var run = new ConversionRun(converter);
        var completed = new ConcurrentQueue<RunFileResult>();
        run.FileCompleted += (_, e) => completed.Enqueue(e);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var options = new ConversionOptions { ColorNoiseReduction = false };

        Task<IReadOnlyList<ConversionResult>> execution = run.ExecuteAsync(plan, options, ParallelConversions, cancellation.Token);

        // A file is complete and a conversion is in progress that is not yet
        // near its end.
        Assert.True(converter.CancelPoint.Wait(TimeSpan.FromMinutes(5), TestToken), "No file was completed while another one was in progress.");
        string stateBefore = DescribeState();
        TimeSpan pausesBefore = GC.GetTotalPauseDuration();
        using var pulse = new Pulse();
        string[] inProgress = converter.MarkCancel();
        var stopwatch = Stopwatch.StartNew();
        cancellation.Cancel();
        TimeSpan signalGiven = stopwatch.Elapsed;
        IReadOnlyList<ConversionResult> results = await execution.WaitAsync(TimeSpan.FromMinutes(1), TestToken);
        stopwatch.Stop();

        // Where the time after the cancel goes, for a computer on which the
        // run ends late.
        WriteLine($"The run ended {stopwatch.Elapsed.TotalSeconds:0.000} s after the cancel; {inProgress.Length} conversions were in progress.");
        WriteLine($"Cancel() returned after {signalGiven.TotalSeconds:0.000} s; garbage collection paused for {(GC.GetTotalPauseDuration() - pausesBefore).TotalSeconds:0.000} s; a thread that only waits was held up for at most {pulse.LongestGap.TotalSeconds:0.000} s.");
        foreach (ObservedConverter.Call call in converter.Calls.Where(call => call.EndedAfterCancel is not null))
            WriteLine($"  {Path.GetFileName(call.SourcePath)}: {call.Result?.Status} {call.EndedAfterCancel?.TotalSeconds:0.000} s after the cancel, last step done: {call.LastStep?.ToString() ?? "none"}{(call.StartedAfterCancel ? ", started after the cancel" : "")}");
        WriteLine($"Before the cancel: {stateBefore}");
        WriteLine($"After the run: {DescribeState()}");
        Assert.True(stopwatch.Elapsed < MostTimeAfterCancel, FormattableString.Invariant($"The run ended {stopwatch.Elapsed.TotalSeconds:0.000} s after the cancel."));
        Assert.NotEmpty(inProgress);

        // Every file has exactly one result.
        Assert.Equal(FileCount, results.Count);
        Assert.Equal(Enumerable.Range(0, FileCount), completed.Select(e => e.Index).Order());

        var expectedFiles = new List<string>();
        int stopped = 0, notStarted = 0;
        for (int i = 0; i < FileCount; i++)
        {
            PlannedFile file = plan.Files[i];
            ObservedConverter.Call? call = converter.Find(file.SourcePath);
            switch (results[i].Status)
            {
                case ResultStatus.Converted:
                    // Complete before the cancel took effect: it stays and is a valid DNG.
                    Assert.NotNull(call);
                    CompleteDng.Check(file.TargetPath, decodeRawImage: true);
                    expectedFiles.Add(file.TargetPath);
                    break;

                case ResultStatus.Cancelled:
                    Assert.False(File.Exists(file.TargetPath), $"{file.TargetPath} exists.");
                    if (call is null) notStarted++;
                    else if (inProgress.Contains(file.SourcePath)) stopped++;
                    break;

                default:
                    Assert.Fail($"{Path.GetFileName(file.SourcePath)}: {results[i].Status} {results[i].Cause} {results[i].CauseMessage}");
                    break;
            }
        }

        Assert.NotEmpty(expectedFiles);
        Assert.True(stopped > 0, "No conversion in progress was stopped.");
        Assert.True(notStarted > 0, "Every file was started.");

        // No further file was started: a conversion that began after the
        // cancel (its worker had checked the signal just before) ended at
        // once as "cancelled", without a step.
        Assert.All(converter.Calls.Where(call => call.StartedAfterCancel), call =>
        {
            Assert.Equal(ResultStatus.Cancelled, call.Result?.Status);
            Assert.Equal(0, call.StepsReported);
        });

        // No temporary and no partly written file remains.
        Assert.Equal(
            expectedFiles.Order(StringComparer.OrdinalIgnoreCase),
            Directory.EnumerateFiles(targetDirectory, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase));
    }

    private static void WriteLine(FormattableString text) =>
        TestContext.Current.TestOutputHelper?.WriteLine(FormattableString.Invariant(text));

    /// <summary>The memory of the computer and of this process, and the thread pool, in one line.</summary>
    private static string DescribeState()
    {
        using Process process = Process.GetCurrentProcess();
        // The memory information of the garbage collector is that of its last
        // collection; the test needs it only roughly.
        GCMemoryInfo memory = GC.GetGCMemoryInfo();
        return FormattableString.Invariant(
            $"{Environment.ProcessorCount} processors; memory {memory.TotalAvailableMemoryBytes >> 20} MB, in use {memory.MemoryLoadBytes >> 20} MB at the last collection; process {process.WorkingSet64 >> 20} MB in memory, {process.PrivateMemorySize64 >> 20} MB allocated, {GC.GetTotalMemory(false) >> 20} MB managed; thread pool {ThreadPool.ThreadCount} threads, {ThreadPool.PendingWorkItemCount} waiting");
    }

    /// <summary>
    /// A thread of its own that only sleeps for a few milliseconds at a time.
    /// A long gap between two of its turns shows that the whole process was
    /// held up, and not the conversions alone.
    /// </summary>
    private sealed class Pulse : IDisposable
    {
        private readonly Thread _thread;
        private long _longestGap;
        private volatile bool _ended;

        public Pulse()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "Pulse" };
            _thread.Start();
        }

        public TimeSpan LongestGap => TimeSpan.FromTicks(Interlocked.Read(ref _longestGap));

        public void Dispose()
        {
            _ended = true;
            _thread.Join();
        }

        private void Run()
        {
            long last = Stopwatch.GetTimestamp();
            while (!_ended)
            {
                Thread.Sleep(5);
                long now = Stopwatch.GetTimestamp();
                Interlocked.Exchange(ref _longestGap, Math.Max(_longestGap, Stopwatch.GetElapsedTime(last, now).Ticks));
                last = now;
            }
        }
    }

    /// <summary>
    /// Passes every conversion on to the real one and records when it started,
    /// which steps it reported and how it ended. <see cref="CancelPoint"/> is
    /// set when a file is complete while another one is in progress and has
    /// not yet reached its preview images.
    /// </summary>
    private sealed class ObservedConverter(IFileConverter inner) : IFileConverter
    {
        private readonly Lock _gate = new();
        private readonly List<Call> _calls = [];
        private long? _cancelled;

        public ManualResetEventSlim CancelPoint { get; } = new();

        public IReadOnlyList<Call> Calls
        {
            get
            {
                lock (_gate) return [.. _calls];
            }
        }

        public Call? Find(string sourcePath)
        {
            lock (_gate) return _calls.SingleOrDefault(call => call.SourcePath == sourcePath);
        }

        /// <summary>Notes the moment of the cancel; returns the source files in conversion at this moment.</summary>
        public string[] MarkCancel()
        {
            lock (_gate)
            {
                _cancelled = Stopwatch.GetTimestamp();
                return [.. _calls.Where(call => call.Result is null).Select(call => call.SourcePath)];
            }
        }

        public ConversionResult Convert(string sourcePath, TargetFile target, ConversionOptions options,
            Action<ConversionProgress>? progress, CancellationToken cancellationToken)
        {
            var call = new Call(sourcePath);
            lock (_gate)
            {
                call.StartedAfterCancel = _cancelled is not null;
                _calls.Add(call);
                Update();
            }

            ConversionResult result = inner.Convert(sourcePath, target, options, report =>
            {
                lock (_gate)
                {
                    call.StepsReported++;
                    call.LastStep = report.CompletedStep;
                    Update();
                }

                progress?.Invoke(report);
            }, cancellationToken);

            lock (_gate)
            {
                call.Result = result;
                if (_cancelled is long cancelled) call.EndedAfterCancel = Stopwatch.GetElapsedTime(cancelled);
                Update();
            }

            return result;
        }

        private void Update()
        {
            bool fileComplete = _calls.Any(call => call.Result?.Status == ResultStatus.Converted);
            bool earlyInProgress = _calls.Any(call => call.Result is null && (call.LastStep is null || call.LastStep < ConversionStep.ColorProfile));
            if (fileComplete && earlyInProgress)
            {
                CancelPoint.Set();
            }
        }

        public sealed class Call(string sourcePath)
        {
            public string SourcePath { get; } = sourcePath;

            public bool StartedAfterCancel { get; set; }

            /// <summary>The time from the cancel to the end of the conversion; null when it ended before.</summary>
            public TimeSpan? EndedAfterCancel { get; set; }

            public int StepsReported { get; set; }

            public ConversionStep? LastStep { get; set; }

            public ConversionResult? Result { get; set; }
        }
    }
}
