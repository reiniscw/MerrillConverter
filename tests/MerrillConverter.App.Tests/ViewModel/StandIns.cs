using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Histogram;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.App.Tests.ViewModel;

/// <summary>Dialogs that answer as the test has set them and record what was asked.</summary>
internal sealed class StandInDialogs : IDialogService
{
    public IReadOnlyList<string> FilesToChoose { get; set; } = [];

    public string? DirectoryToChoose { get; set; }

    public bool ConfirmAnswer { get; set; }

    /// <summary>What happens while the question is open.</summary>
    public Action? DuringConfirm { get; set; }

    public List<string> FileDialogTitles { get; } = [];

    public List<string> DirectoryDialogTitles { get; } = [];

    public List<string> Confirmations { get; } = [];

    public List<string> Messages { get; } = [];

    public IReadOnlyList<string> ChooseFiles(string title, string filter)
    {
        FileDialogTitles.Add(title);
        return FilesToChoose;
    }

    public string? ChooseDirectory(string title)
    {
        DirectoryDialogTitles.Add(title);
        return DirectoryToChoose;
    }

    /// <summary>Heading and answers of the last question.</summary>
    public (string Title, string Accept, string Decline) Question { get; private set; }

    public bool Confirm(string title, string message, string accept, string decline)
    {
        Confirmations.Add(message);
        Question = (title, accept, decline);
        DuringConfirm?.Invoke();
        return ConfirmAnswer;
    }

    public void ShowMessage(string message) => Messages.Add(message);
}

/// <summary>Shot data constructed by the test, by path; a path without entry cannot be read.</summary>
internal sealed class StandInShotDataReader : IShotDataReader
{
    public Dictionary<string, PropertyList> ShotData { get; } = new(StringComparer.OrdinalIgnoreCase);

    private readonly ManualResetEventSlim _release = new(initialState: true);

    public ConcurrentQueue<string> Calls { get; } = new();

    /// <summary>Lets the calls wait until <see cref="Release"/>, like a drive that does not answer.</summary>
    public void Hold() => _release.Reset();

    public void Release() => _release.Set();

    public PropertyList? Read(string path)
    {
        Calls.Enqueue(path);
        _release.Wait(TimeSpan.FromSeconds(30));
        return ShotData.GetValueOrDefault(path);
    }
}

/// <summary>
/// Preview and histogram constructed by the test, by path; a path without
/// entry cannot be read. Each path can be held until the test releases it.
/// Unlike the real reader it does not react to the cancellation, so that
/// late results occur.
/// </summary>
internal sealed class StandInPictureReader : IPictureReader
{
    private readonly ConcurrentDictionary<string, ManualResetEventSlim> _held = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, BitmapSource> Previews { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, BitmapSource> LargePreviews { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, RawHistogram> Histograms { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The calls, with the token that each received.</summary>
    public ConcurrentQueue<(string Kind, string Path, CancellationToken Token)> Calls { get; } = new();

    /// <summary>The number of calls that have returned.</summary>
    public int Returned => Volatile.Read(ref _returned);

    private int _returned;

    /// <summary>Lets both calls for a path wait until <see cref="Release"/>.</summary>
    public void Hold(string path) => _held[path] = new ManualResetEventSlim();

    public void Release(string path) => _held[path].Set();

    public BitmapSource? ReadPreview(string path, CancellationToken cancellationToken) => Read("preview", path, Previews, cancellationToken);

    public BitmapSource? ReadLargePreview(string path, CancellationToken cancellationToken) => Read("large", path, LargePreviews, cancellationToken);

    public RawHistogram? ComputeHistogram(string path, CancellationToken cancellationToken) => Read("histogram", path, Histograms, cancellationToken);

    private T? Read<T>(string kind, string path, Dictionary<string, T> results, CancellationToken cancellationToken)
        where T : class
    {
        Calls.Enqueue((kind, path, cancellationToken));
        if (_held.TryGetValue(path, out ManualResetEventSlim? release))
        {
            release.Wait(TimeSpan.FromSeconds(30));
        }

        Interlocked.Increment(ref _returned);
        return results.GetValueOrDefault(path);
    }
}

internal sealed class StandInSystemInformation : ISystemInformation
{
    public int LogicalProcessors { get; set; } = 4;

    public long FreePhysicalMemory { get; set; } = 64L << 30;
}

internal sealed class StandInHelp : IHelpService
{
    public List<UiLanguage> Opened { get; } = [];

    /// <summary>Whether opening fails, as with a missing page or no program for HTML files.</summary>
    public bool Fails { get; set; }

    public string GetStartPage(UiLanguage language) => $@"C:\Program\help\{language}\index.html";

    public bool Open(UiLanguage language)
    {
        Opened.Add(language);
        return !Fails;
    }
}

/// <summary>Records what the Explorer is asked to show.</summary>
internal sealed class StandInExplorer : IExplorerService
{
    private readonly ManualResetEventSlim _release = new(initialState: true);

    public ConcurrentQueue<(string Kind, string Path)> Opened { get; } = new();

    /// <summary>The apartment of the thread of the last call.</summary>
    public ApartmentState Apartment { get; private set; }

    /// <summary>Whether Windows cannot open the Explorer.</summary>
    public bool Fails { get; set; }

    /// <summary>When set, opening fails with this exception.</summary>
    public Exception? Exception { get; set; }

    /// <summary>Lets the calls wait until <see cref="Release"/>, like a drive that does not answer.</summary>
    public void Hold() => _release.Reset();

    public void Release() => _release.Set();

    public bool ShowFile(string path) => Open("file", path);

    public bool OpenDirectory(string path) => Open("directory", path);

    private bool Open(string kind, string path)
    {
        Apartment = Thread.CurrentThread.GetApartmentState();
        Opened.Enqueue((kind, path));
        _release.Wait(TimeSpan.FromSeconds(30));
        return Exception is null ? !Fails : throw Exception;
    }
}

/// <summary>Settings store in memory; it can be made to fail like a file that cannot be written.</summary>
internal sealed class MemorySettingsStore : ISettingsStore
{
    public AppSettings Stored { get; set; } = new();

    public int SaveCount { get; private set; }

    /// <summary>When set, saving fails with an exception that carries this message of Windows.</summary>
    public string? SaveFailure { get; set; }

    public AppSettings Load() => Stored;

    public void Save(Func<AppSettings, AppSettings> change, AppSettings fallback)
    {
        if (SaveFailure is not null)
        {
            throw new UnauthorizedAccessException(SaveFailure);
        }

        Stored = change(Stored);
        SaveCount++;
    }
}

/// <summary>
/// The actions that the view model passes to the thread of the user
/// interface, kept until the test runs them on its own thread.
/// </summary>
internal sealed class QueueDispatcher
{
    private readonly ConcurrentQueue<Action> _pending = new();

    public int PendingCount => _pending.Count;

    public void Dispatch(Action action) => _pending.Enqueue(action);

    public void RunPending()
    {
        while (_pending.TryDequeue(out Action? action))
        {
            action();
        }
    }
}

/// <summary>Waits for what the main window does in the background (SRS-UI-041).</summary>
internal static class Waiting
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Adds the paths and waits until the files are in the list.</summary>
    public static void AddPathsAndWait(this MainViewModel viewModel, QueueDispatcher dispatcher, IEnumerable<string> paths)
    {
        viewModel.AddPaths(paths);
        viewModel.WaitForAdding(dispatcher);
    }

    public static void WaitForAdding(this MainViewModel viewModel, QueueDispatcher dispatcher)
    {
        dispatcher.RunUntil(() => !viewModel.IsAddingFiles);

        // Messages come after the action that caused them.
        dispatcher.RunPending();
    }

    /// <summary>Waits until the shot data of the selected file are shown or the message in their place.</summary>
    public static void WaitForShotData(this MainViewModel viewModel, QueueDispatcher dispatcher) =>
        dispatcher.RunUntil(() => viewModel.ShotData is not null || viewModel.IsShotDataUnreadable);

    /// <summary>Runs what is passed to the user interface until the condition holds.</summary>
    public static void RunUntil(this QueueDispatcher dispatcher, Func<bool> condition) => Assert.True(SpinWait.SpinUntil(
        () =>
        {
            dispatcher.RunPending();
            return condition();
        },
        Timeout));
}

/// <summary>
/// A conversion whose result the test sets per file name. It reports the
/// first step and then waits until the test releases it or the run is
/// cancelled; a cancelled conversion ends as "cancelled".
/// </summary>
internal sealed class StandInConverter : IFileConverter
{
    private readonly ManualResetEventSlim _release = new(initialState: true);
    private int _running;
    private int _maxRunning;

    public Dictionary<string, ConversionResult> Results { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ConcurrentQueue<(string Source, string Target, ConversionOptions Options)> Calls { get; } = new();

    public int MaxRunning => Volatile.Read(ref _maxRunning);

    public int Started => Calls.Count;

    /// <summary>Whether a conversion goes on after the run has been cancelled.</summary>
    public bool IgnoresCancellation { get; set; }

    /// <summary>Lets the conversions wait until <see cref="Release"/>.</summary>
    public void Hold() => _release.Reset();

    public void Release() => _release.Set();

    public ConversionResult Convert(
        string sourcePath,
        TargetFile target,
        ConversionOptions options,
        Action<ConversionProgress>? progress,
        CancellationToken cancellationToken)
    {
        int running = Interlocked.Increment(ref _running);
        InterlockedMax(ref _maxRunning, running);
        Calls.Enqueue((sourcePath, target.Path, options));
        try
        {
            progress?.Invoke(new ConversionProgress(ConversionStep.ReadFile, 1.0 / 11));
            try
            {
                _release.Wait(IgnoresCancellation ? CancellationToken.None : cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return ConversionResult.Cancelled();
            }

            return Results.GetValueOrDefault(Path.GetFileName(sourcePath)) ?? ConversionResult.Converted();
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while (value > (current = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, current) != current)
        {
        }
    }
}
