using System.IO;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.Tests.Resources;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using Xunit;

namespace MerrillConverter.App.Tests.ViewModel;

/// <summary>
/// TC-U-122, TC-U-124, TC-U-127, TC-U-128 and TC-U-133: what the window shows
/// of a run, the reset of the options, and the place of the window, as far as
/// the view model decides it.
/// </summary>
[Collection(nameof(LanguageCollection))]
public sealed class RunDisplayTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly UiLanguage _previousLanguage = Texts.Language;
    private readonly TemporaryFolder _folder = new();
    private readonly StandInDialogs _dialogs = new();
    private readonly StandInConverter _converter = new();
    private readonly QueueDispatcher _dispatcher = new();
    private readonly MemorySettingsStore _store = new();
    private readonly ManualClock _clock = new();

    public RunDisplayTests() => Texts.Language = UiLanguage.English;

    public void Dispose()
    {
        _converter.Release();
        Texts.Language = _previousLanguage;
        _folder.Dispose();
    }

    // TC-U-122: a file of the run waits, is converted and has its result; a
    // file outside the run keeps what it shows (SRS-UI-045).
    [Fact]
    public async Task TC_U_122_States_FollowTheRun()
    {
        MainViewModel viewModel = Create(processors: 1);
        _converter.Results["c.x3f"] = ConversionResult.Failed(CauseCode.NotAnX3fFile);
        CreateFile("a.dng");
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f"), CreateFile("c.x3f"), CreateFile("d.x3f")]);
        Assert.All(viewModel.Files, file => Assert.Equal((FileState.None, "", "", file.Name), (file.State, file.ResultText, file.ResultSummary, file.AccessibleName)));

        viewModel.SetSelectedFiles([.. viewModel.Files.Take(3)]);
        _converter.Hold();
        Task run = viewModel.StartSelectedAsync();
        _dispatcher.RunUntil(() => viewModel.Files[0].State == FileState.Skipped && viewModel.Files[1].State == FileState.Converting);

        Assert.Equal([FileState.Skipped, FileState.Converting, FileState.Waiting, FileState.None], viewModel.Files.Select(file => file.State));
        Assert.Equal(("Converting \u2026", "b.x3f: Converting \u2026"), (viewModel.Files[1].ResultSummary, viewModel.Files[1].AccessibleName));
        Assert.Equal("Waiting", viewModel.Files[2].ResultText);

        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.Equal([FileState.Skipped, FileState.Converted, FileState.Failed, FileState.None], viewModel.Files.Select(file => file.State));
    }

    // TC-U-122: a cancelled run leaves no file waiting.
    [Fact]
    public async Task TC_U_122_CancelledRun_LeavesNoFileWaiting()
    {
        MainViewModel viewModel = Create(processors: 1);
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f")]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        _dispatcher.RunUntil(() => viewModel.Files[0].State == FileState.Converting);

        viewModel.CancelCommand.Execute(null);
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.All(viewModel.Files, file => Assert.Equal(FileState.Cancelled, file.State));
    }

    // TC-U-124: the options go back to the values of a fresh installation;
    // target directory, language and the place of the window stay; one
    // change is stored (SRS-UI-053).
    [Fact]
    public void TC_U_124_ResetOptions_KeepsTargetDirectoryAndLanguage()
    {
        var fresh = new AppSettings();
        var settings = new AppSettings
        {
            TargetDirectory = @"D:\DNG",
            ExistingTargetFile = ExistingTargetFileRule.Overwrite,
            IncludeSubdirectories = !fresh.IncludeSubdirectories,
            Conversion = fresh.Conversion with { ColorNoiseReduction = !fresh.Conversion.ColorNoiseReduction, ColorModeMatrix = !fresh.Conversion.ColorModeMatrix },
            Language = UiLanguage.German,
            Window = new WindowPlacement(1, 2, 800, 700, false),
        };
        _store.Stored = settings;
        MainViewModel viewModel = Create(settings);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        Assert.True(viewModel.ResetOptionsCommand.CanExecute(null));

        viewModel.ResetOptionsCommand.Execute(null);

        AppSettings expected = fresh with { TargetDirectory = settings.TargetDirectory, Language = settings.Language, Window = settings.Window };
        Assert.Equal(expected, _store.Stored);
        Assert.Equal(1, _store.SaveCount);
        Assert.Equal(fresh.Conversion.ColorNoiseReduction, viewModel.ColorNoiseReduction);
        Assert.Contains(changed, name => string.IsNullOrEmpty(name));
        Assert.False(viewModel.ResetOptionsCommand.CanExecute(null));

        viewModel.HighlightDesaturation = !viewModel.HighlightDesaturation;
        Assert.True(viewModel.ResetOptionsCommand.CanExecute(null));
    }

    [Fact]
    public async Task TC_U_124_ResetOptions_IsLockedDuringARun()
    {
        MainViewModel viewModel = Create(new AppSettings { IncludeSubdirectories = true });
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.False(viewModel.ResetOptionsCommand.CanExecute(null));

        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.True(viewModel.ResetOptionsCommand.CanExecute(null));
    }

    // TC-U-127: the end of a run is told to the window, but not when the
    // window closes (SRS-UI-050).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TC_U_127_EndOfTheRun_IsToldUnlessTheWindowCloses(bool closes)
    {
        MainViewModel viewModel = Create();
        int ended = 0;
        viewModel.RunEnded += (_, _) => ended++;
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        _dispatcher.RunUntil(() => viewModel.Files[0].State == FileState.Converting);
        _dialogs.ConfirmAnswer = closes;
        viewModel.RequestClose();
        Assert.Equal(0, ended);

        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.Equal(closes ? 0 : 1, ended);
    }

    // TC-U-128: no estimate before the first conversion has ended; then the
    // time since the start, extended to the rest; skipped files do not count
    // (SRS-UI-051).
    [Fact]
    public void TC_U_128_RemainingTime_IsTheTimeSinceTheStartExtendedToTheRest()
    {
        // Five files, one of them skipped.
        var time = new RemainingTime(_clock, 5);
        _clock.Advance(100);
        time.Start([false, true, false, false, false]);
        time.Complete(1);
        time.Update(0.2);
        Assert.Equal("", time.Text);
        _clock.Advance(10);
        time.Update(0.3);
        Assert.Equal("", time.Text);

        // One of four conversions in 20 seconds: 60 seconds for the other three.
        _clock.Advance(10);
        time.Complete(0);
        time.Update(0.4);
        Assert.Equal("about 1 minute left", time.Text);

        // Not again within a second.
        _clock.Advance(0.5);
        time.Update(0.9);
        Assert.Equal("about 1 minute left", time.Text);

        // Three of four after 40.5 seconds.
        _clock.Advance(20);
        time.Update(0.8);
        Assert.Equal("about 15 seconds left", time.Text);

        // At the end the last estimate stays until the run has ended.
        _clock.Advance(20);
        time.Update(1);
        Assert.Equal("about 15 seconds left", time.Text);
    }

    [Theory]
    [InlineData(UiLanguage.English, 0.1, "about 5 seconds left")]
    [InlineData(UiLanguage.English, 41, "about 45 seconds left")]
    [InlineData(UiLanguage.German, 40, "noch etwa 40 Sekunden")]
    [InlineData(UiLanguage.German, 55, "noch etwa 55 Sekunden")]
    [InlineData(UiLanguage.German, 56, "noch etwa 1 Minute")]
    [InlineData(UiLanguage.German, 89, "noch etwa 1 Minute")]
    [InlineData(UiLanguage.German, 90, "noch etwa 2 Minuten")]
    [InlineData(UiLanguage.German, 3569, "noch etwa 59 Minuten")]
    [InlineData(UiLanguage.German, 3570, "noch etwa 1 Std. 0 Min.")]
    [InlineData(UiLanguage.English, 5100, "about 1 h 25 min left")]
    public void TC_U_128_RemainingTime_AsText(UiLanguage language, double seconds, string expected)
    {
        Texts.Language = language;
        Assert.Equal(expected, RemainingTime.Format(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public async Task TC_U_128_RemainingTime_IsShownOnlyDuringTheRun()
    {
        MainViewModel viewModel = Create(processors: 1);
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f")]);
        Assert.Equal("", viewModel.RemainingTimeText);
        var texts = new List<string>();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.RemainingTimeText)) texts.Add(viewModel.RemainingTimeText);
        };

        // The clock goes on only here, so that the estimate does not depend on the computer.
        _converter.Hold();
        Task run = viewModel.StartAsync();
        _dispatcher.RunUntil(() => viewModel.Files[0].State == FileState.Converting);
        _clock.Advance(11);
        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.Contains(texts, text => text.StartsWith("about ", StringComparison.Ordinal));
        Assert.Equal("", viewModel.RemainingTimeText);
    }

    // TC-U-133: the place of the window is stored when it has changed, with
    // what another window has stored meanwhile; a failure gives no message,
    // because the application ends (SRS-SET-008).
    [Fact]
    public void TC_U_133_WindowPlacement_IsStoredWithoutAMessage()
    {
        MainViewModel viewModel = Create();
        Assert.Null(viewModel.WindowPlacement);
        _store.Stored = _store.Stored with { IncludeSubdirectories = true };
        var placement = new WindowPlacement(100, 50, 1100, 700, false);

        viewModel.StoreWindowPlacement(placement);
        viewModel.StoreWindowPlacement(placement);

        Assert.Equal(1, _store.SaveCount);
        Assert.Equal(new AppSettings { IncludeSubdirectories = true, Window = placement }, _store.Stored);
        _store.SaveFailure = "Access is denied.";
        viewModel.StoreWindowPlacement(placement with { Left = 200 });
        Assert.Empty(_dialogs.Messages);
    }

    // TC-U-133: a change that could not be stored before is stored with it.
    [Fact]
    public void TC_U_133_WindowPlacement_StoresEarlierChangesToo()
    {
        MainViewModel viewModel = Create();
        _store.SaveFailure = "Access is denied.";
        viewModel.IncludeSubdirectories = true;
        _store.SaveFailure = null;

        viewModel.StoreWindowPlacement(new WindowPlacement(1, 2, 800, 700, true));

        Assert.True(_store.Stored.IncludeSubdirectories);
        Assert.NotNull(_store.Stored.Window);
    }

    private MainViewModel Create(AppSettings? settings = null, int processors = 4) => new(
        _store, settings ?? new AppSettings(), _dialogs, new StandInShotDataReader(), new StandInPictureReader(),
        new StandInSystemInformation { LogicalProcessors = processors }, new StandInHelp(), new StandInExplorer(), _converter, _dispatcher.Dispatch)
    {
        Clock = _clock,
        PreventSleep = _ => { },
    };

    private string CreateFile(string name)
    {
        string path = Path.Combine(_folder.Path, name);
        File.WriteAllBytes(path, []);
        return path;
    }

    /// <summary>A clock that the test sets.</summary>
    private sealed class ManualClock : TimeProvider
    {
        private long _milliseconds;

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => Interlocked.Read(ref _milliseconds);

        public void Advance(double seconds) => Interlocked.Add(ref _milliseconds, (long)(seconds * 1000));
    }
}
