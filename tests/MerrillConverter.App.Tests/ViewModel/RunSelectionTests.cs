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
/// TC-U-106 to TC-U-108: runs with the selected files and with the files to be
/// repeated, and the opening of the Explorer (SRS-JOB-013, SRS-UI-005,
/// SRS-UI-033 to SRS-UI-036, SRS-UI-040).
/// </summary>
[Collection(nameof(LanguageCollection))]
public sealed class RunSelectionTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly UiLanguage _previousLanguage = Texts.Language;
    private readonly TemporaryFolder _folder = new();
    private readonly StandInDialogs _dialogs = new();
    private readonly StandInExplorer _explorer = new();
    private readonly StandInConverter _converter = new();
    private readonly QueueDispatcher _dispatcher = new();
    private readonly MainViewModel _viewModel;

    public RunSelectionTests()
    {
        Texts.Language = UiLanguage.English;

        // One conversion at a time, so that the order of the calls is that of the run.
        _viewModel = new MainViewModel(
            new MemorySettingsStore(), new AppSettings(), _dialogs, new StandInShotDataReader(), new StandInPictureReader(),
            new StandInSystemInformation { LogicalProcessors = 1 }, new StandInHelp(), _explorer, _converter, _dispatcher.Dispatch);
    }

    public void Dispose()
    {
        _converter.Release();
        Texts.Language = _previousLanguage;
        _folder.Dispose();
    }

    [Fact]
    public async Task TC_U_106_SelectedFiles_AreConvertedInTheOrderOfTheList_TheOthersKeepTheirResults()
    {
        AddFiles("a", "b", "c", "d");
        _converter.Results["b.x3f"] = ConversionResult.Failed(CauseCode.NotAnX3fFile);
        Assert.False(_viewModel.StartSelectedCommand.CanExecute(null));
        await _viewModel.StartSelectedAsync();
        Assert.Empty(_converter.Calls);
        await EndAsync(_viewModel.StartAsync());
        ConversionResult?[] before = [.. _viewModel.Files.Select(file => file.Result)];
        _converter.Calls.Clear();

        // Selected from the last to the first.
        _viewModel.SetSelectedFiles([_viewModel.Files[3], _viewModel.Files[0]]);
        Assert.True(_viewModel.StartSelectedCommand.CanExecute(null));
        _converter.Hold();
        Task run = _viewModel.StartSelectedAsync();
        Assert.False(_viewModel.StartSelectedCommand.CanExecute(null));
        Assert.False(_viewModel.RetryCommand.CanExecute(null));
        Assert.Equal([null, before[1], before[2], null], _viewModel.Files.Select(file => file.Result));

        // The selection may change during the run; the run does not.
        _viewModel.SetSelectedFiles([_viewModel.Files[2]]);
        Assert.False(_viewModel.StartSelectedCommand.CanExecute(null));
        _converter.Release();
        await EndAsync(run);

        Assert.Equal(["a.x3f", "d.x3f"], Converted());
        Assert.Same(before[1], _viewModel.Files[1].Result);
        Assert.Same(before[2], _viewModel.Files[2].Result);
        Assert.Equal((2, 0, 0, 0), Counts());
        Assert.Equal(1, _viewModel.Progress);
        Assert.True(_viewModel.StartSelectedCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(ExistingTargetFileRule.Skip)]
    [InlineData(ExistingTargetFileRule.Overwrite)]
    [InlineData(ExistingTargetFileRule.Rename)]
    public async Task TC_U_107_FailedAndCancelledFiles_AreRepeated_WithTheOptionsOfNow(ExistingTargetFileRule rule)
    {
        AddFiles("a", "b", "c", "d");
        CreateFile("d.dng");
        _converter.Results["b.x3f"] = ConversionResult.Failed(CauseCode.WriteFailed, "Access is denied.");
        _converter.Results["c.x3f"] = ConversionResult.Cancelled();
        Assert.False(_viewModel.RetryCommand.CanExecute(null));
        await EndAsync(_viewModel.StartAsync());
        Assert.Equal((1, 1, 1, 1), Counts());
        CreateFile("a.dng");
        CreateFile("c.dng");
        ConversionResult? first = _viewModel.Files[0].Result, last = _viewModel.Files[3].Result;

        _converter.Calls.Clear();
        _converter.Results.Clear();
        _viewModel.ExistingTargetFile = rule;
        _viewModel.HighlightDesaturation = true;
        Assert.True(_viewModel.RetryCommand.CanExecute(null));
        await EndAsync(_viewModel.RetryAsync());

        // The target file of the third file exists; the rule applies to it.
        (string[] sources, string[] targets) = rule switch
        {
            ExistingTargetFileRule.Skip => (new[] { "b.x3f" }, new[] { "b.dng" }),
            ExistingTargetFileRule.Overwrite => (["b.x3f", "c.x3f"], ["b.dng", "c.dng"]),
            _ => (["b.x3f", "c.x3f"], ["b.dng", "c (1).dng"]),
        };
        Assert.Equal(sources, Converted());
        Assert.Equal(targets, _converter.Calls.Select(call => Path.GetFileName(call.Target)));
        Assert.All(_converter.Calls, call => Assert.True(call.Options.HighlightDesaturation));
        Assert.Same(first, _viewModel.Files[0].Result);
        Assert.Same(last, _viewModel.Files[3].Result);
        Assert.Equal((sources.Length, 2 - sources.Length, 0, 0), Counts());

        // Nothing is left to repeat.
        Assert.False(_viewModel.RetryCommand.CanExecute(null));
        await _viewModel.RetryAsync();
        Assert.Equal(sources.Length, _converter.Calls.Count);
    }

    [Fact]
    public async Task TC_U_107_FailedFileRemovedFromTheList_NothingToRepeat()
    {
        AddFiles("a", "b");
        _converter.Results["b.x3f"] = ConversionResult.Failed(CauseCode.NotAnX3fFile);
        await EndAsync(_viewModel.StartAsync());
        Assert.True(_viewModel.RetryCommand.CanExecute(null));

        _viewModel.SetSelectedFiles([_viewModel.Files[1]]);
        _viewModel.RemoveSelectedCommand.Execute(null);

        Assert.False(_viewModel.RetryCommand.CanExecute(null));
    }

    // Converted, renamed, skipped: the DNG file is marked. Failed, cancelled
    // and without result: the control is not available.
    [Fact]
    public async Task TC_U_108_DngFile_IsMarkedInTheExplorer()
    {
        const string Folder = "Süd, 2026 – Nr. 1";
        string[] names = ["converted", "renamed", "failed", "cancelled", "new"];
        _viewModel.AddPathsAndWait(_dispatcher, [.. names.Select(name => CreateFile(Path.Combine(Folder, name + ".x3f")))]);
        string Dng(string name) => Path.Combine(_folder.Path, Folder, name + ".dng");
        CreateFile(Dng("renamed"));
        _converter.Results["failed.x3f"] = ConversionResult.Failed(CauseCode.NotAnX3fFile);
        _converter.Results["cancelled.x3f"] = ConversionResult.Cancelled();
        _viewModel.ExistingTargetFile = ExistingTargetFileRule.Rename;
        _viewModel.SetSelectedFiles([.. _viewModel.Files.Take(4)]);
        await EndAsync(_viewModel.StartSelectedAsync());
        CreateFile(Dng("converted"));
        CreateFile(Dng("renamed (1)"));

        for (int i = 0; i < names.Length; i++)
        {
            _viewModel.SetSelectedFiles([_viewModel.Files[i]]);
            Assert.Equal(i < 2, _viewModel.ShowDngFileCommand.CanExecute(null));
            OpenExplorer(_viewModel.ShowDngFileCommand);
        }

        // Skipped: the existing file. With several files selected the first one counts.
        _viewModel.ExistingTargetFile = ExistingTargetFileRule.Skip;
        _viewModel.SetSelectedFiles([_viewModel.Files[1], _viewModel.Files[0]]);
        await EndAsync(_viewModel.StartSelectedAsync());
        Assert.Equal(ResultStatus.Skipped, _viewModel.Files[1].Result!.Status);
        OpenExplorer(_viewModel.ShowDngFileCommand);

        _viewModel.SetSelectedFiles([]);
        Assert.False(_viewModel.ShowDngFileCommand.CanExecute(null));
        Assert.Equal([("file", Dng("converted")), ("file", Dng("renamed (1)")), ("file", Dng("renamed"))], _explorer.Opened);
        Assert.Empty(_dialogs.Messages);
    }

    // During a run the DNG file of a file that is finished can be shown at once.
    [Fact]
    public async Task TC_U_108_DuringARun_BothControlsAreAvailable()
    {
        AddFiles("a", "b");
        string existing = CreateFile("a.dng");
        _dialogs.DirectoryToChoose = _folder.Path;
        _viewModel.ChooseTargetDirectoryCommand.Execute(null);
        _viewModel.SetSelectedFiles([_viewModel.Files[0]]);
        bool told = false;
        _viewModel.ShowDngFileCommand.CanExecuteChanged += (_, _) => told |= _viewModel.ShowDngFileCommand.CanExecute(null);
        _converter.Hold();
        Task run = _viewModel.StartAsync();
        Assert.False(_viewModel.ShowDngFileCommand.CanExecute(null));
        Assert.True(SpinWait.SpinUntil(
            () =>
            {
                _dispatcher.RunPending();
                return _viewModel.Files[0].Result is not null;
            },
            Timeout));

        Assert.True(_viewModel.IsRunning);
        Assert.True(told, "The view is not told that the DNG file can be shown.");
        OpenExplorer(_viewModel.ShowDngFileCommand);
        Assert.True(_viewModel.OpenTargetDirectoryCommand.CanExecute(null));
        OpenExplorer(_viewModel.OpenTargetDirectoryCommand);
        Assert.Equal([("file", existing), ("directory", _folder.Path)], _explorer.Opened);

        _converter.Release();
        await EndAsync(run);
    }

    // The DNG file deleted: its directory. That deleted as well: a message.
    [Theory]
    [InlineData(UiLanguage.English, "The folder “{0}” does not exist.")]
    [InlineData(UiLanguage.German, "Der Ordner „{0}“ ist nicht vorhanden.")]
    public async Task TC_U_108_DngFileOrDirectoryDeleted_OpensTheDirectoryOrGivesAMessage(UiLanguage language, string message)
    {
        Texts.Language = language;
        AddFiles("a");
        string target = Path.Combine(_folder.Path, "DNG");
        Directory.CreateDirectory(target);
        _dialogs.DirectoryToChoose = target;
        _viewModel.ChooseTargetDirectoryCommand.Execute(null);
        _viewModel.SetSelectedFiles([_viewModel.Files[0]]);
        await EndAsync(_viewModel.StartAsync());

        OpenExplorer(_viewModel.ShowDngFileCommand);
        Assert.Equal([("directory", target)], _explorer.Opened);

        Directory.Delete(target);
        OpenExplorer(_viewModel.ShowDngFileCommand);
        OpenExplorer(_viewModel.OpenTargetDirectoryCommand);
        _dispatcher.RunPending();

        Assert.Single(_explorer.Opened);
        Assert.Equal([string.Format(message, target), string.Format(message, target)], _dialogs.Messages);
        Assert.False(Directory.Exists(target));
    }

    [Fact]
    public void TC_U_108_TargetDirectory_IsAvailableOnlyWhenItIsSet()
    {
        Assert.False(_viewModel.OpenTargetDirectoryCommand.CanExecute(null));
        _dialogs.DirectoryToChoose = _folder.Path;
        _viewModel.ChooseTargetDirectoryCommand.Execute(null);
        Assert.True(_viewModel.OpenTargetDirectoryCommand.CanExecute(null));
        OpenExplorer(_viewModel.OpenTargetDirectoryCommand);
        _viewModel.RemoveTargetDirectoryCommand.Execute(null);

        Assert.False(_viewModel.OpenTargetDirectoryCommand.CanExecute(null));
        Assert.Equal([("directory", _folder.Path)], _explorer.Opened);
    }

    [Theory]
    [InlineData(UiLanguage.English, "Windows cannot show “{0}” in Explorer.")]
    [InlineData(UiLanguage.German, "Windows kann „{0}“ nicht im Explorer anzeigen.")]
    public void TC_U_108_ExplorerCannotBeOpened_GivesAMessage(UiLanguage language, string message)
    {
        Texts.Language = language;
        _explorer.Fails = true;
        _dialogs.DirectoryToChoose = _folder.Path;
        _viewModel.ChooseTargetDirectoryCommand.Execute(null);

        OpenExplorer(_viewModel.OpenTargetDirectoryCommand);
        _dispatcher.RunPending();

        Assert.Equal([string.Format(message, _folder.Path)], _dialogs.Messages);
    }

    // The real service reports what does not exist and opens no window for it.
    [Fact]
    public void TC_U_108_ExplorerService_ReportsWhatDoesNotExist()
    {
        var explorer = new ExplorerService();

        Assert.False(explorer.ShowFile(Path.Combine(_folder.Path, "missing.dng")));
        Assert.False(explorer.OpenDirectory(Path.Combine(_folder.Path, "missing")));
    }

    // TC-U-111: a drive that does not answer. The command returns at once and
    // the window stays usable; asking again for the same path has no effect.
    [Fact]
    public async Task TC_U_111_DriveDoesNotAnswer_TheWindowStaysUsable()
    {
        AddFiles("a", "b");
        string dng = CreateFile("a.dng");
        _dialogs.DirectoryToChoose = _folder.Path;
        _viewModel.ChooseTargetDirectoryCommand.Execute(null);
        _viewModel.SetSelectedFiles([_viewModel.Files[0]]);
        await EndAsync(_viewModel.StartSelectedAsync());
        List<bool> told = [];
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsOpeningExplorer)) told.Add(_viewModel.IsOpeningExplorer);
        };
        Assert.False(_viewModel.IsOpeningExplorer);
        _explorer.Hold();
        _explorer.Fails = true;

        _viewModel.OpenTargetDirectoryCommand.Execute(null);
        _viewModel.OpenTargetDirectoryCommand.Execute(null);
        Assert.True(SpinWait.SpinUntil(() => _explorer.Opened.Count == 1, Timeout));

        // Another path is opened all the same; a run goes through meanwhile.
        _viewModel.ShowDngFileCommand.Execute(null);
        Assert.True(SpinWait.SpinUntil(() => _explorer.Opened.Count == 2, Timeout));
        await EndAsync(_viewModel.StartAsync());
        Assert.Equal(ResultStatus.Converted, _viewModel.Files[1].Result!.Status);
        Assert.True(_viewModel.IsOpeningExplorer);
        Assert.Empty(_dialogs.Messages);

        _explorer.Release();
        WaitForExplorer();
        Assert.Equal([("directory", _folder.Path), ("file", dng)], _explorer.Opened);
        Assert.Equal(2, _dialogs.Messages.Count);
        Assert.Equal([true, true, true, false], told);
        Assert.Equal(ApartmentState.STA, _explorer.Apartment);

        // Afterwards the same path can be opened again.
        _explorer.Fails = false;
        OpenExplorer(_viewModel.OpenTargetDirectoryCommand);
        Assert.Equal(3, _explorer.Opened.Count);
        Assert.Equal(2, _dialogs.Messages.Count);
    }

    // An unexpected exception gives the message and does not end the application.
    [Fact]
    public void TC_U_111_UnexpectedException_GivesTheMessage()
    {
        _explorer.Exception = new InvalidOperationException("Unexpected.");
        _dialogs.DirectoryToChoose = _folder.Path;
        _viewModel.ChooseTargetDirectoryCommand.Execute(null);

        OpenExplorer(_viewModel.OpenTargetDirectoryCommand);

        Assert.Equal([$"Windows cannot show “{_folder.Path}” in Explorer."], _dialogs.Messages);
    }

    private void OpenExplorer(RelayCommand command)
    {
        command.Execute(null);
        WaitForExplorer();
    }

    private void WaitForExplorer() => Assert.True(SpinWait.SpinUntil(
        () =>
        {
            _dispatcher.RunPending();
            return !_viewModel.IsOpeningExplorer;
        },
        Timeout));

    private void AddFiles(params string[] names) => _viewModel.AddPathsAndWait(_dispatcher, [.. names.Select(name => CreateFile(name + ".x3f"))]);

    private string CreateFile(string relativePath)
    {
        string path = Path.Combine(_folder.Path, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
        return path;
    }

    private IEnumerable<string> Converted() => _converter.Calls.Select(call => Path.GetFileName(call.Source));

    private (int Converted, int Skipped, int Cancelled, int Failed) Counts() =>
        (_viewModel.ConvertedCount, _viewModel.SkippedCount, _viewModel.CancelledCount, _viewModel.FailedCount);

    private async Task EndAsync(Task run)
    {
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.False(_viewModel.IsRunning);
    }
}
