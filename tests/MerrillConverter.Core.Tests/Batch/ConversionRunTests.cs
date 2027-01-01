using System.Text;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using Xunit;

namespace MerrillConverter.Core.Tests.Batch;

/// <summary>
/// The tests of the run that need several conversions at the same time run
/// alone, so that the thread pool is not busy with other tests.
/// </summary>
[CollectionDefinition(nameof(RunCollection), DisableParallelization = true)]
public sealed class RunCollection
{
}

/// <summary>The run with stand-ins for the conversion (WP-5.6; SRS-JOB-011 to SRS-JOB-019, SRS-JOB-022).</summary>
[Collection(nameof(RunCollection))]
public class ConversionRunTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    // TC-U-74: three files with the same target file under each rule, executed
    // several times with stand-in conversions that finish in different
    // orders. The first in the file list is written under the name; for the
    // others the file counts as existing; the results are the same in every
    // execution (SRS-JOB-011).
    [Theory]
    [InlineData(ExistingTargetFileRule.Skip)]
    [InlineData(ExistingTargetFileRule.Overwrite)]
    [InlineData(ExistingTargetFileRule.Rename)]
    public async Task TC_U_74_SameTargetFile_SameOutcomeInEveryOrderOfFinishing(ExistingTargetFileRule rule)
    {
        int[][] delays = [[0, 40, 80], [0, 80, 40], [40, 0, 80], [40, 80, 0], [80, 0, 40], [80, 40, 0]];
        var outcomes = new List<string>();

        foreach (int[] delay in delays)
        {
            using var folder = new TemporaryFolder();
            string target = Path.Combine(folder.Path, "Out");
            FileListEntry[] files = RunPlanTests.ThreeFilesWithSameTarget;
            RunPlan plan = RunPlan.Create(files, target, rule);

            // Each stand-in writes the name of its source directory into its
            // target file after its delay.
            var converter = new StandInConverter(call =>
            {
                int index = Array.FindIndex(files, f => f.SourcePath == call.SourcePath);
                Thread.Sleep(delay[index]);
                SafeFileWriter.Write(
                    call.TargetPath,
                    stream => stream.Write(Encoding.UTF8.GetBytes(Path.GetFileName(Path.GetDirectoryName(call.SourcePath)!))),
                    call.CancellationToken);
                return ConversionResult.Converted();
            });

            IReadOnlyList<ConversionResult> results = await new ConversionRun(converter)
                .ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 3, TestToken);

            string written = string.Join(
                ", ",
                folder.AllFiles().Select(f => $"{f}={File.ReadAllText(Path.Combine(folder.Path, f))}"));
            outcomes.Add($"{string.Join(", ", results.Select(r => r.Status))} | {written}");
        }

        string expected = rule switch
        {
            ExistingTargetFileRule.Skip =>
                $"Converted, Skipped, Skipped | {Path.Combine("Out", "SDIM0001.dng")}=A",
            ExistingTargetFileRule.Overwrite =>
                $"Converted, Converted, Converted | {Path.Combine("Out", "SDIM0001.dng")}=C",
            _ =>
                $"Converted, Converted, Converted | {Path.Combine("Out", "SDIM0001 (1).dng")}=B, "
                + $"{Path.Combine("Out", "SDIM0001 (2).dng")}=C, {Path.Combine("Out", "SDIM0001.dng")}=A",
        };
        Assert.All(outcomes, outcome => Assert.Equal(expected, outcome));
    }

    // TC-U-74: with "overwrite" the later file replaces the earlier one only
    // after the earlier one has its result, also when that one is slower.
    [Fact]
    public async Task TC_U_74_Overwrite_LaterFileStartsAfterEarlierOneHasEnded()
    {
        RunPlan plan = RunPlan.Create(RunPlanTests.ThreeFilesWithSameTarget, @"D:\Out", ExistingTargetFileRule.Overwrite, _ => false);
        var ended = new List<string>();
        var converter = new StandInConverter(call =>
        {
            Thread.Sleep(call.SourcePath.Contains(@"\A\", StringComparison.Ordinal) ? 100 : 0);
            lock (ended) ended.Add(call.SourcePath);
            return ConversionResult.Converted();
        });

        await new ConversionRun(converter).ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 3, TestToken);

        Assert.Equal(RunPlanTests.ThreeFilesWithSameTarget.Select(f => f.SourcePath), ended);
    }

    // TC-U-76: stand-in conversions that succeed with and without notes, fail,
    // are skipped and are cancelled, and one that throws. Every file has
    // exactly one result; a failure has a cause; the other files are not
    // affected; notes are passed on (SRS-JOB-015, SRS-JOB-018, SRS-JOB-019).
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task TC_U_76_MixedResults_EveryFileHasExactlyItsOwnResult(int parallelConversions)
    {
        string[] names = ["ok", "notes", "notx3f", "skip", "cancelled", "writefailed", "throws", "ok2"];
        FileListEntry[] files = [.. names.Select(n => new FileListEntry($@"C:\Photos\{n}.X3F", null))];
        RunPlan plan = RunPlan.Create(files, null, ExistingTargetFileRule.Skip, path => path.EndsWith(@"\skip.dng", StringComparison.Ordinal));
        var converter = new StandInConverter(call =>
        {
            call.ReportSteps(ConversionStep.DefectivePixels);
            return Path.GetFileNameWithoutExtension(call.SourcePath) switch
            {
                "notes" => ConversionResult.Converted([NoteCode.BorderCorrectionNotAvailable, NoteCode.IsoValuesNotAvailable]),
                "notx3f" => ConversionResult.Failed(CauseCode.NotAnX3fFile),
                "cancelled" => ConversionResult.Cancelled(),
                "writefailed" => ConversionResult.Failed(CauseCode.WriteFailed, "There is not enough space on the disk."),
                "throws" => throw new InvalidOperationException("Something unexpected."),
                _ => ConversionResult.Converted(),
            };
        });
        var run = new ConversionRun(converter);
        var events = new List<RunFileResult>();
        var started = new List<int>();
        run.FileStarted += (_, index) =>
        {
            Assert.DoesNotContain(events, e => e.Index == index);
            started.Add(index);
        };
        run.FileCompleted += (_, e) => events.Add(e);

        IReadOnlyList<ConversionResult> results = await run.ExecuteAsync(plan, new ConversionOptions(), parallelConversions, TestToken);

        // Every file but the skipped one is announced once, before its result (SRS-JOB-025).
        Assert.Equal([0, 1, 2, 4, 5, 6, 7], started.Order());

        Assert.Equal(
            [
                "Converted", "Converted BorderCorrectionNotAvailable IsoValuesNotAvailable", "Failed NotAnX3fFile",
                "Skipped", "Cancelled", "Failed WriteFailed There is not enough space on the disk.",
                "Failed UnexpectedError Something unexpected.", "Converted",
            ],
            results.Select(Describe));

        // The skipped file names the target file that exists, the others none.
        Assert.Equal(@"C:\Photos\skip.dng", Assert.Single(results, r => r.ExistingFile is not null).ExistingFile);

        // The converted files name the DNG files that were written (SRS-JOB-023).
        Assert.All(results.Zip(plan.Files), pair => Assert.Equal(
            pair.First.Status == ResultStatus.Converted ? pair.Second.TargetPath : null, pair.First.WrittenFile));

        // Exactly one result per file, also as event.
        Assert.Equal(Enumerable.Range(0, names.Length), events.Select(e => e.Index).Order());
        Assert.All(events, e => Assert.Same(results[e.Index], e.Result));

        // The skipped file is not read; every other file is converted once,
        // with its own planned target path.
        Assert.Equal(
            names.Where(n => n != "skip").Select(n => $@"C:\Photos\{n}.X3F -> C:\Photos\{n}.dng").Order(StringComparer.Ordinal),
            converter.Calls.Select(c => $"{c.SourcePath} -> {c.TargetPath}").Order(StringComparer.Ordinal));
    }

    // TC-U-76: the options of the run reach every conversion.
    [Fact]
    public async Task TC_U_76_OptionsArePassedToEveryConversion()
    {
        var options = new ConversionOptions { ColorNoiseReduction = false, HighlightDesaturation = true };
        RunPlan plan = RunPlan.Create(
            [new FileListEntry(@"C:\Photos\a.X3F", null), new FileListEntry(@"C:\Photos\b.X3F", null)],
            null,
            ExistingTargetFileRule.Skip,
            _ => false);
        var converter = StandInConverter.Returning(ConversionResult.Converted());

        await new ConversionRun(converter).ExecuteAsync(plan, options, parallelConversions: 2, TestToken);

        Assert.All(converter.Calls, c => Assert.Same(options, c.Options));
        Assert.Equal(2, converter.Calls.Count);
    }

    // TC-U-76 / SRS-JOB-017, SRS-JOB-018: a cancel while conversions are in
    // progress. Complete files stay "converted"; the conversions in progress
    // end as "cancelled"; no further file is started and the files not
    // started are "cancelled"; every file has exactly one result.
    [Fact]
    public async Task TC_U_76_CancelDuringRun_StoppedAndNotStartedFilesAreCancelled()
    {
        FileListEntry[] files = [.. Enumerable.Range(0, 6).Select(i => new FileListEntry($@"C:\Photos\{i}.X3F", null))];
        RunPlan plan = RunPlan.Create(files, null, ExistingTargetFileRule.Skip, _ => false);
        using var blockingStarted = new CountdownEvent(2);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var converter = new StandInConverter(call =>
        {
            if (call.Name is "0.X3F" or "1.X3F")
            {
                call.ReportAllSteps();
                return ConversionResult.Converted();
            }

            // Files 2 and 3 are in progress until the cancel; file 3 stops
            // with the exception of a step, file 2 with its result.
            call.ReportSteps(ConversionStep.BlackAndWhiteLevel);
            blockingStarted.Signal();
            call.CancellationToken.WaitHandle.WaitOne(Timeout);
            if (call.Name == "2.X3F")
            {
                return ConversionResult.Cancelled();
            }

            call.CancellationToken.ThrowIfCancellationRequested();
            return ConversionResult.Converted();
        });
        var run = new ConversionRun(converter);
        var events = new List<RunFileResult>();
        var progress = new List<double>();
        var started = new List<int>();
        run.FileStarted += (_, index) => started.Add(index);
        run.FileCompleted += (_, e) => events.Add(e);
        run.ProgressChanged += (_, p) => progress.Add(p);

        Task<IReadOnlyList<ConversionResult>> execution = run.ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 2, cancellation.Token);
        Assert.True(blockingStarted.Wait(Timeout, TestToken));
        cancellation.Cancel();
        IReadOnlyList<ConversionResult> results = await execution;

        Assert.Equal(
            [ResultStatus.Converted, ResultStatus.Converted, ResultStatus.Cancelled, ResultStatus.Cancelled, ResultStatus.Cancelled, ResultStatus.Cancelled],
            results.Select(r => r.Status));
        Assert.Equal(["0.X3F", "1.X3F", "2.X3F", "3.X3F"], converter.Calls.Select(c => c.Name).Order(StringComparer.Ordinal));
        Assert.Equal([0, 1, 2, 3], started.Order());
        Assert.Equal(Enumerable.Range(0, 6), events.Select(e => e.Index).Order());
        Assert.Equal(1.0, progress[^1]);
    }

    // TC-U-76: a run cancelled before it starts converts nothing; every file
    // is "cancelled".
    [Fact]
    public async Task TC_U_76_CancelledBeforeStart_NoFileIsStarted()
    {
        FileListEntry[] files = [.. Enumerable.Range(0, 4).Select(i => new FileListEntry($@"C:\Photos\{i}.X3F", null))];
        RunPlan plan = RunPlan.Create(files, null, ExistingTargetFileRule.Skip, path => path.EndsWith(@"\1.dng", StringComparison.Ordinal));
        var converter = StandInConverter.Returning(ConversionResult.Converted());

        IReadOnlyList<ConversionResult> results = await new ConversionRun(converter)
            .ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 2, new CancellationToken(canceled: true));

        Assert.All(results, r => Assert.Equal(ResultStatus.Cancelled, r.Status));
        Assert.Equal(4, results.Count);
        Assert.Empty(converter.Calls);
    }

    // An OperationCanceledException that is not the cancel of the run is an
    // unexpected error.
    [Fact]
    public async Task OperationCanceledWithoutCancelOfRun_IsUnexpectedError()
    {
        RunPlan plan = RunPlan.Create([new FileListEntry(@"C:\Photos\a.X3F", null)], null, ExistingTargetFileRule.Skip, _ => false);
        var converter = new StandInConverter(_ => throw new OperationCanceledException("Timed out."));

        IReadOnlyList<ConversionResult> results = await new ConversionRun(converter)
            .ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 1, TestToken);

        Assert.Equal("Failed UnexpectedError Timed out.", Describe(Assert.Single(results)));
    }

    // SRS-JOB-014: never more conversions at the same time than given, and
    // that many when there are enough files. The first conversions wait for
    // each other, because on a computer with few processors the thread pool
    // needs some time to supply the threads.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task ParallelConversions_AreTheNumberGiven(int parallelConversions)
    {
        FileListEntry[] files = [.. Enumerable.Range(0, 9).Select(i => new FileListEntry($@"C:\Photos\{i}.X3F", null))];
        RunPlan plan = RunPlan.Create(files, null, ExistingTargetFileRule.Skip, _ => false);
        int started = 0;
        using var enough = new ManualResetEventSlim();
        var converter = new StandInConverter(_ =>
        {
            if (Interlocked.Increment(ref started) >= parallelConversions)
            {
                enough.Set();
            }

            enough.Wait(TimeSpan.FromSeconds(30), TestToken);
            Thread.Sleep(100);
            return ConversionResult.Converted();
        });

        IReadOnlyList<ConversionResult> results = await new ConversionRun(converter)
            .ExecuteAsync(plan, new ConversionOptions(), parallelConversions, TestToken);

        Assert.Equal(parallelConversions, converter.MostRunning);
        Assert.All(results, r => Assert.Equal(ResultStatus.Converted, r.Status));
    }

    [Fact]
    public async Task ExecuteAsync_EmptyPlan_GivesNoResult()
    {
        var converter = StandInConverter.Returning(ConversionResult.Converted());
        var run = new ConversionRun(converter);
        int events = 0;
        run.ProgressChanged += (_, _) => events++;
        run.FileCompleted += (_, _) => events++;

        IReadOnlyList<ConversionResult> results = await run.ExecuteAsync(
            RunPlan.Create([], null, ExistingTargetFileRule.Skip), new ConversionOptions(), parallelConversions: 1, TestToken);

        Assert.Empty(results);
        Assert.Equal(0, events);
    }

    // TC-U-76: an exception of a handler ends the run, also when another file
    // waits for the one whose start was announced.
    [Fact]
    public async Task TC_U_76_HandlerOfTheStartThrows_TheRunEnds()
    {
        RunPlan plan = RunPlan.Create(
            [new FileListEntry(@"C:\Photos\a.X3F", null), new FileListEntry(@"C:\Photos\A.x3f", null)],
            null,
            ExistingTargetFileRule.Overwrite,
            _ => false);
        var run = new ConversionRun(StandInConverter.Returning(ConversionResult.Converted()));
        run.FileStarted += (_, index) =>
        {
            if (index == 0)
            {
                throw new InvalidOperationException("Handler.");
            }
        };

        Task execution = run.ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 2, TestToken);

        await Assert.ThrowsAsync<InvalidOperationException>(() => execution.WaitAsync(Timeout, TestToken));
    }

    [Fact]
    public async Task ExecuteAsync_NoParallelConversion_Throws()
    {
        var run = new ConversionRun(StandInConverter.Returning(ConversionResult.Converted()));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => run.ExecuteAsync(
            RunPlan.Create([], null, ExistingTargetFileRule.Skip), new ConversionOptions(), parallelConversions: 0, TestToken));
    }

    // TC-U-77: one conversion at a time; each reports its 11 steps. The
    // progress is the mean of SRS-JOB-022: k/22 after k steps of both files.
    [Fact]
    public async Task TC_U_77_OneAtATime_ProgressIsMeanOfSteps()
    {
        RunPlan plan = RunPlan.Create(
            [new FileListEntry(@"C:\Photos\a.X3F", null), new FileListEntry(@"C:\Photos\b.X3F", null)],
            null,
            ExistingTargetFileRule.Skip,
            _ => false);
        var run = new ConversionRun(StandInConverter.Returning(ConversionResult.Converted()));
        var progress = new List<double>();
        run.ProgressChanged += (_, p) => progress.Add(p);

        await run.ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 1, TestToken);

        Assert.Equal(22, progress.Count);
        for (int k = 1; k <= 22; k++)
        {
            Assert.Equal(k / 22.0, progress[k - 1], 1e-12);
        }

        Assert.Equal(1.0, progress[^1]);
    }

    // TC-U-77: during the run a file with a result counts as 1, a file in
    // conversion with the share of its steps that are done, a file not yet
    // started as 0.
    [Fact]
    public async Task TC_U_77_DuringRun_ProgressIsMeanOverFiles()
    {
        FileListEntry[] files = [.. Enumerable.Range(0, 5).Select(i => new FileListEntry($@"C:\Photos\{i}.X3F", null))];
        RunPlan plan = RunPlan.Create(files, null, ExistingTargetFileRule.Skip, path => path.EndsWith(@"\0.dng", StringComparison.Ordinal));
        using var bothWaiting = new CountdownEvent(2);
        using var release = new ManualResetEventSlim();
        var converter = new StandInConverter(call =>
        {
            switch (call.Name)
            {
                case "1.X3F":
                    call.ReportSteps(ConversionStep.SaturatedPixels); // 5 of 11 steps
                    break;
                case "2.X3F":
                    call.ReportSteps(ConversionStep.BlackAndWhiteLevel); // 2 of 11 steps
                    break;
                default:
                    call.ReportAllSteps();
                    return ConversionResult.Converted();
            }

            bothWaiting.Signal();
            release.Wait(Timeout);
            call.ReportAllSteps();
            return ConversionResult.Converted();
        });
        var run = new ConversionRun(converter);
        var progress = new List<double>();
        run.ProgressChanged += (_, p) =>
        {
            lock (progress) progress.Add(p);
        };

        Task<IReadOnlyList<ConversionResult>> execution = run.ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 2, TestToken);
        Assert.True(bothWaiting.Wait(Timeout, TestToken));
        double during;
        lock (progress) during = progress[^1];
        release.Set();
        await execution;

        // File 0 skipped (1), file 1 at 5/11, file 2 at 2/11, files 3 and 4 not started (0).
        Assert.Equal((1 + 5 / 11.0 + 2 / 11.0) / 5, during, 1e-12);
        Assert.Equal(1.0, progress[^1]);
    }

    // TC-U-77: many files at the same time with every kind of result: the
    // progress never decreases and ends at 1.
    [Fact]
    public async Task TC_U_77_ManyFilesAtSameTime_ProgressNeverDecreasesAndEndsAtOne()
    {
        FileListEntry[] files = [.. Enumerable.Range(0, 40).Select(i => new FileListEntry($@"C:\Photos\{i}.X3F", null))];
        RunPlan plan = RunPlan.Create(files, null, ExistingTargetFileRule.Skip, path => path.EndsWith("5.dng", StringComparison.Ordinal));
        var converter = new StandInConverter(call =>
        {
            int number = int.Parse(Path.GetFileNameWithoutExtension(call.SourcePath), System.Globalization.CultureInfo.InvariantCulture);
            call.ReportSteps((ConversionStep)(number % 11));
            Thread.Sleep(number % 3);
            return (number % 4) switch
            {
                0 => throw new InvalidOperationException("Unexpected."),
                1 => ConversionResult.Failed(CauseCode.RawImageMissing),
                _ => Report(call),
            };
        });
        var run = new ConversionRun(converter);
        var progress = new List<double>();
        run.ProgressChanged += (_, p) => progress.Add(p);

        await run.ExecuteAsync(plan, new ConversionOptions(), parallelConversions: 4, TestToken);

        Assert.NotEmpty(progress);
        Assert.All(progress.Zip(progress.Skip(1)), pair => Assert.True(pair.Second > pair.First));
        Assert.True(progress[0] > 0);
        Assert.Equal(1.0, progress[^1]);

        static ConversionResult Report(StandInConverter.Call call)
        {
            call.ReportAllSteps();
            return ConversionResult.Converted();
        }
    }

    private static string Describe(ConversionResult result) =>
        string.Join(
            " ",
            new[] { result.Status.ToString(), result.Cause?.ToString(), result.CauseMessage }
                .Concat(result.Notes.Select(n => n.ToString()))
                .Where(s => s is not null));
}
