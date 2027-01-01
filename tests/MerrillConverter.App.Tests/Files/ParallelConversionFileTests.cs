using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using MerrillConverter.App.Services;
using MerrillConverter.App.Tests.ViewModel;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Files;
using Xunit;

namespace MerrillConverter.App.Tests.Files;

/// <summary>
/// The tests that count conversions at the same time run alone, so that the
/// thread pool is not busy with other tests.
/// </summary>
[CollectionDefinition(nameof(ParallelRunCollection), DisableParallelization = true)]
public sealed class ParallelRunCollection
{
}

/// <summary>
/// The number of conversions at the same time in a run with the real
/// conversion and the system information of Windows (WP-5.6; TC-F-15 of
/// section 6.4 of the test concept), through the logic of the main window as
/// the application puts it together.
/// </summary>
[Collection(nameof(ParallelRunCollection))]
public sealed class ParallelConversionFileTests
{
    private const int FileCount = 8;

    // TC-F-15: a run with 8 files on a computer with at least 4 processors.
    // More than one conversion is in progress at the same time, and never more
    // than the limit of SRS-JOB-014 for this computer: the number of logical
    // processors and the number of conversions whose memory demand fits into
    // the free physical memory at the start of the run (SRS-JOB-014).
    [Fact]
    public async Task TC_F_15_RunWithEightFiles_ConvertsSeveralAtTheSameTime_NeverMoreThanTheLimitOfTheComputer()
    {
        var systemInformation = new RecordingSystemInformation(new SystemInformation());
        Assert.SkipWhen(systemInformation.Inner.LogicalProcessors < 4,
            $"TC-F-15 needs a computer with at least 4 logical processors; this one has {systemInformation.Inner.LogicalProcessors}.");
        using var folder = new TemporaryFolder();
        IReadOnlyList<string> sources = RunSourceFiles.Take(FileCount, Path.Combine(folder.Path, "copies"));
        string targetDirectory = Path.Combine(folder.Path, "target");
        var converter = new CountingConverter(new FileConverter());
        var dispatcher = new QueueDispatcher();
        var settings = new AppSettings
        {
            TargetDirectory = targetDirectory,
            ExistingTargetFile = ExistingTargetFileRule.Rename,
            Conversion = new ConversionOptions { ColorNoiseReduction = false },
        };
        var viewModel = new MainViewModel(
            new MemorySettingsStore(), settings, new StandInDialogs(), new StandInShotDataReader(), new StandInPictureReader(),
            systemInformation, new StandInHelp(), new StandInExplorer(), converter, dispatcher.Dispatch);
        viewModel.AddPathsAndWait(dispatcher, sources);
        Assert.Equal(FileCount, viewModel.Files.Count);

        await viewModel.StartAsync().WaitAsync(TimeSpan.FromMinutes(10), TestContext.Current.CancellationToken);
        dispatcher.RunPending();

        // The limit of SRS-JOB-014 from the values that the run read at its start.
        var (processors, freeMemory) = Assert.Single(systemInformation.Read);
        int limit = ConversionConcurrency.Compute(processors, freeMemory, MainViewModel.MemoryDemandPerConversion);
        Assert.True(limit > 1,
            $"With {freeMemory} bytes of free memory only one conversion fits ({MainViewModel.MemoryDemandPerConversion} bytes each); the test needs more free memory.");

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Limit {limit} ({processors} processors, {freeMemory} bytes free); most in progress at the same time: {converter.MostRunning}; "
            + $"starts after {string.Join(", ", converter.StartTimes.Select(time => FormattableString.Invariant($"{time.TotalSeconds:0.0}")))} s.");
        Assert.All(viewModel.Files, file => Assert.Equal(ResultStatus.Converted, file.Result?.Status));
        Assert.Equal(FileCount, converter.Started);
        Assert.True(converter.MostRunning > 1, $"Never more than one conversion was in progress (limit {limit}).");
        Assert.True(converter.MostRunning <= limit, $"{converter.MostRunning} conversions were in progress at the same time; the limit is {limit}.");
    }

    /// <summary>The system information of Windows; records the values that are read, as pairs.</summary>
    private sealed class RecordingSystemInformation(ISystemInformation inner) : ISystemInformation
    {
        private int? _processors;

        public ISystemInformation Inner { get; } = inner;

        /// <summary>The number of processors and the free memory, for each time both were read.</summary>
        public List<(int Processors, long FreeMemory)> Read { get; } = [];

        public int LogicalProcessors
        {
            get
            {
                int processors = Inner.LogicalProcessors;
                _processors = processors;
                return processors;
            }
        }

        public long FreePhysicalMemory
        {
            get
            {
                long free = Inner.FreePhysicalMemory;
                Read.Add((_processors ?? Inner.LogicalProcessors, free));
                return free;
            }
        }
    }

    /// <summary>Passes every conversion on to the real one and counts how many are in progress at the same time.</summary>
    private sealed class CountingConverter(IFileConverter inner) : IFileConverter
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly ConcurrentQueue<TimeSpan> _startTimes = new();
        private int _started;
        private int _running;
        private int _mostRunning;

        public int Started => Volatile.Read(ref _started);

        public int MostRunning => Volatile.Read(ref _mostRunning);

        /// <summary>When each conversion started, counted from the creation of the converter.</summary>
        public IEnumerable<TimeSpan> StartTimes => _startTimes.Order();

        public ConversionResult Convert(string sourcePath, TargetFile target, ConversionOptions options,
            Action<ConversionProgress>? progress, CancellationToken cancellationToken)
        {
            _startTimes.Enqueue(_clock.Elapsed);
            Interlocked.Increment(ref _started);
            int running = Interlocked.Increment(ref _running);
            int most;
            do
            {
                most = Volatile.Read(ref _mostRunning);
            }
            while (running > most && Interlocked.CompareExchange(ref _mostRunning, running, most) != most);

            try
            {
                return inner.Convert(sourcePath, target, options, progress, cancellationToken);
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }
    }
}
