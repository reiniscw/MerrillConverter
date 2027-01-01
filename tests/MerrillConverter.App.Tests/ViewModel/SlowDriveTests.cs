using System.IO;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.Tests.Resources;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.App.Tests.ViewModel;

/// <summary>
/// TC-U-112: a drive in the network that does not answer keeps the
/// main window waiting neither when files are added or a file is selected nor
/// when a run starts (SRS-UI-041), and no run misses files (SRS-UI-042). The drive is a
/// stand-in that answers only when the test lets it.
/// </summary>
[Collection(nameof(LanguageCollection))]
public sealed class SlowDriveTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly TemporaryFolder _folder = new();
    private readonly UiLanguage _language = Texts.Language;
    private readonly StandInDialogs _dialogs = new();
    private readonly StandInShotDataReader _shotData = new();
    private readonly StandInConverter _converter = new();
    private readonly QueueDispatcher _dispatcher = new();
    private readonly ManualResetEventSlim _drive = new(initialState: true);
    private readonly MainViewModel _viewModel;
    private int _asked;

    public SlowDriveTests()
    {
        Texts.Language = UiLanguage.English;
        _viewModel = new MainViewModel(
            new MemorySettingsStore(), new AppSettings(), _dialogs, _shotData, new StandInPictureReader(),
            new StandInSystemInformation(), new StandInHelp(), new StandInExplorer(), _converter, _dispatcher.Dispatch)
        {
            FileExists = path => Ask(path) && File.Exists(path),
            DirectoryExists = path => Ask(path) && Directory.Exists(path),
        };
    }

    public void Dispose()
    {
        _drive.Set();
        _shotData.Release();
        Texts.Language = _language;
        _folder.Dispose();
    }

    // While files are being added the window stays usable, but no run starts
    // that would leave them out. More can be added meanwhile.
    [Fact]
    public async Task TC_U_112_Adding_DoesNotWait_AndNoRunStartsBeforeItsEnd()
    {
        _viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        _viewModel.SetSelectedFiles([_viewModel.Files[0]]);
        Assert.True(_viewModel.StartCommand.CanExecute(null));
        CreateFile(Path.Combine("Slow", "b.x3f"));
        CreateFile(Path.Combine("Fast", "c.x3f"));
        List<bool> told = [];
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsWaiting)) told.Add(_viewModel.IsWaiting);
        };

        HoldDrive();
        _viewModel.AddPaths([Path.Combine(_folder.Path, "Slow")]);
        WaitUntilAsked();
        Assert.True(_viewModel.IsAddingFiles && _viewModel.IsWaiting);
        Assert.False(_viewModel.StartCommand.CanExecute(null));
        Assert.False(_viewModel.StartSelectedCommand.CanExecute(null));
        await _viewModel.StartAsync();
        Assert.False(_viewModel.IsRunning);

        // The directory dialog needs no look at whether it is a directory.
        _dialogs.DirectoryToChoose = Path.Combine(_folder.Path, "Fast");
        _viewModel.AddFolderCommand.Execute(null);
        _dispatcher.RunUntil(() => _viewModel.Files.Count == 2);
        Assert.True(_viewModel.IsAddingFiles);

        _drive.Set();
        _viewModel.WaitForAdding(_dispatcher);
        Assert.Equal(["a.x3f", "c.x3f", "b.x3f"], _viewModel.Files.Select(file => file.Name));
        Assert.True(_viewModel.StartCommand.CanExecute(null));
        Assert.Equal([true, true, true, false], told);
        Assert.Empty(_dialogs.Messages);
    }

    // Emptying the list ends the adding: nothing arrives afterwards, and
    // files can be added again at once.
    [Fact]
    public void TC_U_112_ClearList_EndsTheAdding()
    {
        HoldDrive();
        string late = CreateFile("late.x3f");
        _viewModel.AddPaths([late]);
        WaitUntilAsked();
        Assert.Empty(_viewModel.Files);
        Assert.True(_viewModel.ClearListCommand.CanExecute(null));

        _viewModel.ClearListCommand.Execute(null);
        Assert.False(_viewModel.IsAddingFiles || _viewModel.IsWaiting);
        Assert.False(_viewModel.ClearListCommand.CanExecute(null));

        _dialogs.FilesToChoose = [CreateFile("new.x3f")];
        _viewModel.AddFilesCommand.Execute(null);
        _viewModel.WaitForAdding(_dispatcher);
        _drive.Set();
        // Time for a file that would arrive although it must not.
        Thread.Sleep(100);
        _dispatcher.RunPending();

        Assert.Equal(["new.x3f"], _viewModel.Files.Select(file => file.Name));
        Assert.False(_viewModel.IsAddingFiles);
    }

    // "Cancel" ends the adding as well, but the files that are in the list
    // stay, and a run can start at once.
    [Fact]
    public void TC_U_112_Cancel_EndsTheAdding_AndKeepsTheList()
    {
        Assert.False(_viewModel.CancelCommand.CanExecute(null));
        _viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        HoldDrive();
        _viewModel.AddPaths([CreateFile("late.x3f")]);
        WaitUntilAsked();
        Assert.True(_viewModel.CancelCommand.CanExecute(null));

        _viewModel.CancelCommand.Execute(null);
        Assert.False(_viewModel.IsAddingFiles || _viewModel.IsWaiting);
        Assert.False(_viewModel.CancelCommand.CanExecute(null));
        Assert.True(_viewModel.StartCommand.CanExecute(null));
        _drive.Set();
        // Time for a file that would arrive although it must not.
        Thread.Sleep(100);
        _dispatcher.RunPending();

        Assert.Equal(["a.x3f"], _viewModel.Files.Select(file => file.Name));
        Assert.Empty(_dialogs.Messages);
    }

    // The shot data of a slow drive arrive later; those of a file that is no
    // longer selected are dropped.
    [Fact]
    public void TC_U_112_ShotData_DoNotWait_AndLateOnesAreDropped()
    {
        string first = CreateFile("a.x3f"), second = CreateFile("b.x3f");
        _shotData.ShotData[first] = new PropertyList([new("CAMMODEL", "SIGMA DP1 Merrill")]);
        _shotData.ShotData[second] = new PropertyList([new("CAMMODEL", "SIGMA DP2 Merrill")]);
        _viewModel.AddPathsAndWait(_dispatcher, [first, second]);

        _shotData.Hold();
        _viewModel.SetSelectedFiles([_viewModel.Files[0]]);
        Assert.True(SpinWait.SpinUntil(() => _shotData.Calls.Count == 1, Timeout));
        Assert.Null(_viewModel.ShotData);
        Assert.False(_viewModel.IsShotDataUnreadable);
        _viewModel.SetSelectedFiles([_viewModel.Files[1]]);
        Assert.True(SpinWait.SpinUntil(() => _shotData.Calls.Count == 2, Timeout));

        List<string?> shown = [];
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.ShotData)) shown.Add(_viewModel.ShotData?.Camera);
        };
        _shotData.Release();
        _viewModel.WaitForShotData(_dispatcher);
        Thread.Sleep(50);
        _dispatcher.RunPending();
        Assert.Equal(["SIGMA DP2 Merrill"], shown);
    }

    // The start looks for existing target files. Cancelling meanwhile ends
    // the run at once, although the drive has not answered.
    [Fact]
    public async Task TC_U_112_StartOfARun_DoesNotWait_AndCanBeCancelled()
    {
        _viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f")]);
        HoldDrive();

        Task run = _viewModel.StartAsync();
        WaitUntilAsked();
        Assert.True(_viewModel.IsRunning);
        Assert.False(_viewModel.CanChangeFileList);
        _viewModel.CancelCommand.Execute(null);
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.False(_drive.IsSet);
        Assert.False(_viewModel.IsRunning);
        Assert.Equal(2, _viewModel.CancelledCount);
        Assert.Equal(0, _converter.Started);

        // The second run finds an answer, with the options of its start.
        HoldDrive();
        run = _viewModel.StartAsync();
        WaitUntilAsked();
        CreateFile("a.dng");
        _drive.Set();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.Equal((1, 1), (_viewModel.SkippedCount, _viewModel.ConvertedCount));
    }

    // Closing the window during the search for target files does not wait either.
    [Fact]
    public async Task TC_U_112_ClosingDuringTheStartOfARun_DoesNotWait()
    {
        bool closeRequested = false;
        _viewModel.CloseRequested += (_, _) => closeRequested = true;
        _viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        HoldDrive();
        Task run = _viewModel.StartAsync();
        WaitUntilAsked();

        _dialogs.ConfirmAnswer = true;
        Assert.False(_viewModel.RequestClose());
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.True(closeRequested);
        Assert.False(_drive.IsSet);
    }

    // An unexpected failure of the search gives every file a result; the
    // window does not stay locked.
    [Fact]
    public async Task TC_U_112_UnexpectedFailureAtTheStart_EndsTheRun()
    {
        var viewModel = new MainViewModel(
            new MemorySettingsStore(), new AppSettings(), _dialogs, _shotData, new StandInPictureReader(),
            new StandInSystemInformation(), new StandInHelp(), new StandInExplorer(), _converter, _dispatcher.Dispatch)
        {
            FileExists = _ => throw new InvalidOperationException("Unexpected."),
        };
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);

        await viewModel.StartAsync().WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.False(viewModel.IsRunning);
        Assert.Equal(1, viewModel.FailedCount);
        Assert.Equal(CauseCode.UnexpectedError, viewModel.Files[0].Result!.Cause);
    }

    private bool Ask(string path)
    {
        Interlocked.Increment(ref _asked);
        return _drive.Wait(TimeSpan.FromSeconds(30)) && path.Length > 0;
    }

    private void HoldDrive()
    {
        _drive.Reset();
        Volatile.Write(ref _asked, 0);
    }

    private void WaitUntilAsked() => Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref _asked) > 0, Timeout));

    private string CreateFile(string relativePath)
    {
        string path = Path.Combine(_folder.Path, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
        return path;
    }
}
