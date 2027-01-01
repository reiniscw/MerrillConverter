using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.App.Tests.Resources;
using MerrillConverter.App.ViewModel;
using MerrillConverter.Core;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Histogram;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.App.Tests.ViewModel;

/// <summary>
/// The logic behind the main window (section 6.3 of the test concept), with
/// stand-ins for dialogs, shot data, system information, help and conversion.
/// The tests set the language of the texts and therefore run one after the
/// other.
/// </summary>
[Collection(nameof(LanguageCollection))]
public sealed class MainViewModelTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly UiLanguage _previousLanguage = Texts.Language;
    private readonly TemporaryFolder _folder = new();
    private readonly StandInDialogs _dialogs = new();
    private readonly StandInShotDataReader _shotData = new();
    private readonly StandInPictureReader _pictures = new();
    private readonly StandInSystemInformation _system = new();
    private readonly StandInHelp _help = new();
    private readonly StandInExplorer _explorer = new();
    private readonly StandInConverter _converter = new();
    private readonly QueueDispatcher _dispatcher = new();
    private readonly List<bool> _sleepPrevented = [];

    public MainViewModelTests()
    {
        Texts.Language = UiLanguage.English;
    }

    public void Dispose()
    {
        _converter.Release();
        Texts.Language = _previousLanguage;
        _folder.Dispose();
    }

    // ---- TC-U-81: settings are stored at every change and read at the start ----

    // TC-U-81: every option, the target directory and the language are read
    // back after a restart; the settings file lies in the folder "Merrill
    // Converter"; the file list is empty after the restart (SRS-SET-001 to
    // SRS-SET-004).
    [Fact]
    public void TC_U_81_ChangedSettings_AreReadBackAfterRestart_FileListIsNot()
    {
        string settingsFolder = Path.Combine(_folder.Path, "Merrill Converter");
        string targetDirectory = Path.Combine(_folder.Path, "Target");
        var store = new SettingsStore(settingsFolder);
        MainViewModel viewModel = Create(store, store.Load());

        _dialogs.DirectoryToChoose = targetDirectory;
        viewModel.ChooseTargetDirectoryCommand.Execute(null);
        viewModel.ExistingTargetFile = ExistingTargetFileRule.Rename;
        viewModel.IncludeSubdirectories = true;
        viewModel.ColorNoiseReduction = false;
        viewModel.LuminanceNoiseReduction = false;
        viewModel.DarkToneDesaturation = false;
        viewModel.HighlightDesaturation = true;
        viewModel.AdditionalBorderCorrection = false;
        viewModel.ColorModeMatrix = true;
        viewModel.BlueToneAdjustment = false;
        viewModel.Language = UiLanguage.German;
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("first.x3f"), CreateFile("second.x3f")]);
        Assert.Equal(2, viewModel.Files.Count);

        // Start anew: the settings are read as at the start of the application.
        var restartedStore = new SettingsStore(settingsFolder);
        MainViewModel restarted = Create(restartedStore, restartedStore.Load());

        Assert.Equal(targetDirectory, restarted.TargetDirectory);
        Assert.Equal(ExistingTargetFileRule.Rename, restarted.ExistingTargetFile);
        Assert.True(restarted.IncludeSubdirectories);
        Assert.False(restarted.ColorNoiseReduction);
        Assert.False(restarted.LuminanceNoiseReduction);
        Assert.False(restarted.DarkToneDesaturation);
        Assert.True(restarted.HighlightDesaturation);
        Assert.False(restarted.AdditionalBorderCorrection);
        Assert.True(restarted.ColorModeMatrix);
        Assert.False(restarted.BlueToneAdjustment);
        Assert.Equal(UiLanguage.German, restarted.Language);
        Assert.Equal(UiLanguage.German, restartedStore.Load().Language);
        Assert.Empty(restarted.Files);

        // The settings file in the folder "Merrill Converter"; it does not hold the file list (SRS-SET-002).
        string settingsFile = Path.Combine(settingsFolder, SettingsStore.FileName);
        Assert.True(File.Exists(settingsFile));
        Assert.DoesNotContain("first.x3f", File.ReadAllText(settingsFile), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Merrill Converter"),
            SettingsStore.DefaultFolder);
    }

    // TC-U-81: each change is stored at once, not only at the end (SRS-SET-004).
    [Fact]
    public void TC_U_81_EveryChange_IsStoredAtOnce()
    {
        var store = new MemorySettingsStore();
        MainViewModel viewModel = Create(store, store.Load());
        var changes = new (Action Change, Func<AppSettings, bool> IsStored)[]
        {
            (() => viewModel.ExistingTargetFile = ExistingTargetFileRule.Overwrite, s => s.ExistingTargetFile == ExistingTargetFileRule.Overwrite),
            (() => viewModel.IncludeSubdirectories = true, s => s.IncludeSubdirectories),
            (() => viewModel.ColorNoiseReduction = false, s => !s.Conversion.ColorNoiseReduction),
            (() => viewModel.LuminanceNoiseReduction = false, s => !s.Conversion.LuminanceNoiseReduction),
            (() => viewModel.DarkToneDesaturation = false, s => !s.Conversion.DarkToneDesaturation),
            (() => viewModel.HighlightDesaturation = true, s => s.Conversion.HighlightDesaturation),
            (() => viewModel.AdditionalBorderCorrection = false, s => !s.Conversion.AdditionalBorderCorrection),
            (() => viewModel.ColorModeMatrix = true, s => s.Conversion.ColorModeMatrix),
            (() => viewModel.BlueToneAdjustment = false, s => !s.Conversion.BlueToneAdjustment),
            (() => viewModel.Language = UiLanguage.German, s => s.Language == UiLanguage.German),
        };

        for (int i = 0; i < changes.Length; i++)
        {
            changes[i].Change();
            Assert.Equal(i + 1, store.SaveCount);
            Assert.True(changes[i].IsStored(store.Stored), $"Change {i} is not stored.");
        }

        // Setting the same value again stores nothing.
        viewModel.IncludeSubdirectories = true;
        Assert.Equal(changes.Length, store.SaveCount);
    }

    // A settings file that cannot be written does not end the application:
    // the change stays in effect, and the user gets a message with the
    // message of Windows (decision of the project owner).
    [Fact]
    public void TC_U_92_SettingsCannotBeSaved_ChangeStaysInEffect_MessageWithWindowsMessage()
    {
        var store = new MemorySettingsStore { SaveFailure = "Access to the path is denied." };
        MainViewModel viewModel = Create(store, store.Load());

        viewModel.HighlightDesaturation = true;
        Assert.Empty(_dialogs.Messages);   // shown after the change has returned
        _dispatcher.RunPending();

        Assert.True(viewModel.HighlightDesaturation);
        Assert.Equal(["The settings cannot be saved: Access to the path is denied."], _dialogs.Messages);
    }

    // The same failure is told once, not at every later change; a failure
    // with another cause, or the same one after a success, is told again.
    [Fact]
    public void TC_U_92_SettingsCannotBeSaved_MessageOncePerCause()
    {
        var store = new MemorySettingsStore { SaveFailure = "Access to the path is denied." };
        MainViewModel viewModel = Create(store, store.Load());

        viewModel.HighlightDesaturation = true;
        viewModel.ColorModeMatrix = true;
        viewModel.IncludeSubdirectories = true;
        _dispatcher.RunPending();
        Assert.Single(_dialogs.Messages);

        store.SaveFailure = "There is not enough space on the disk.";
        viewModel.ColorNoiseReduction = false;
        viewModel.DarkToneDesaturation = false;
        _dispatcher.RunPending();
        Assert.Equal(2, _dialogs.Messages.Count);
        Assert.Equal("The settings cannot be saved: There is not enough space on the disk.", _dialogs.Messages[1]);

        store.SaveFailure = null;
        viewModel.AdditionalBorderCorrection = false;
        store.SaveFailure = "There is not enough space on the disk.";
        viewModel.HighlightDesaturation = false;
        _dispatcher.RunPending();
        Assert.Equal(3, _dialogs.Messages.Count);
        Assert.True(store.Stored.Conversion.AdditionalBorderCorrection is false);
    }

    // A change that could not be stored is stored with the next one.
    [Fact]
    public void TC_U_92_SettingsCannotBeSaved_ChangeIsStoredWithTheNext()
    {
        var store = new MemorySettingsStore { SaveFailure = "Access to the path is denied." };
        MainViewModel viewModel = Create(store, store.Load());
        viewModel.HighlightDesaturation = true;
        viewModel.ColorModeMatrix = true;

        store.SaveFailure = null;
        viewModel.IncludeSubdirectories = true;

        Assert.Equal(
            new AppSettings { IncludeSubdirectories = true, Conversion = new ConversionOptions { HighlightDesaturation = true, ColorModeMatrix = true } },
            store.Stored);
    }

    // TC-U-81: only the change is stored; what a second window of the
    // application has stored meanwhile stays (SRS-SET-004).
    [Fact]
    public void TC_U_81_Change_KeepsWhatAnotherWindowHasStored()
    {
        var store = new MemorySettingsStore();
        MainViewModel viewModel = Create(store, store.Load());
        store.Stored = new AppSettings { TargetDirectory = @"D:\Photos" };

        viewModel.HighlightDesaturation = true;

        Assert.Equal(new AppSettings { TargetDirectory = @"D:\Photos", Conversion = new ConversionOptions { HighlightDesaturation = true } }, store.Stored);
    }

    // The message is in the language of the user interface.
    [Fact]
    public void TC_U_92_SettingsCannotBeSaved_MessageInGerman()
    {
        Texts.Language = UiLanguage.German;
        var store = new MemorySettingsStore { SaveFailure = "Zugriff verweigert." };
        MainViewModel viewModel = Create(store, store.Load());

        viewModel.IncludeSubdirectories = true;
        _dispatcher.RunPending();

        Assert.Equal(["Die Einstellungen können nicht gespeichert werden: Zugriff verweigert."], _dialogs.Messages);
    }

    // The options of the settings read at the start are shown.
    [Fact]
    public void StoredSettings_AreShownAtStart()
    {
        var settings = new AppSettings
        {
            TargetDirectory = @"D:\Photos\DNG",
            ExistingTargetFile = ExistingTargetFileRule.Overwrite,
            IncludeSubdirectories = true,
            Conversion = new ConversionOptions { ColorNoiseReduction = false, HighlightDesaturation = true },
        };

        MainViewModel viewModel = Create(new MemorySettingsStore(), settings);

        Assert.Equal(@"D:\Photos\DNG", viewModel.TargetDirectory);
        Assert.Equal(@"D:\Photos\DNG", viewModel.TargetDirectoryText);
        Assert.Equal(ExistingTargetFileRule.Overwrite, viewModel.ExistingTargetFile);
        Assert.True(viewModel.IncludeSubdirectories);
        Assert.False(viewModel.ColorNoiseReduction);
        Assert.True(viewModel.LuminanceNoiseReduction);
        Assert.True(viewModel.BlueToneAdjustment);
        Assert.True(viewModel.DarkToneDesaturation);
        Assert.True(viewModel.HighlightDesaturation);
        Assert.True(viewModel.AdditionalBorderCorrection);
        Assert.False(viewModel.ColorModeMatrix);
        Assert.Equal(UiLanguage.English, viewModel.Language);
    }

    // ---- TC-U-83: target directory ----

    // TC-U-83: a chosen target directory can be removed again; the option is
    // then empty and the DNG files lie beside the X3F files (SRS-UI-008).
    [Fact]
    public async Task TC_U_83_TargetDirectory_ChosenAndRemoved_TargetsLieBesideX3fFiles()
    {
        var store = new MemorySettingsStore();
        MainViewModel viewModel = Create(store, store.Load());
        string source = CreateFile(Path.Combine("Shots", "photo.x3f"));
        string targetDirectory = Path.Combine(_folder.Path, "Target");
        viewModel.AddPathsAndWait(_dispatcher, [source]);
        Assert.False(viewModel.RemoveTargetDirectoryCommand.CanExecute(null));

        _dialogs.DirectoryToChoose = targetDirectory;
        viewModel.ChooseTargetDirectoryCommand.Execute(null);

        Assert.Equal([Texts.Get("Dialog_ChooseTargetDirectory")], _dialogs.DirectoryDialogTitles);
        Assert.Equal(targetDirectory, viewModel.TargetDirectory);
        Assert.Equal(targetDirectory, viewModel.TargetDirectoryText);
        Assert.Equal(targetDirectory, store.Stored.TargetDirectory);
        Assert.True(viewModel.RemoveTargetDirectoryCommand.CanExecute(null));
        await RunToEndAsync(viewModel);
        Assert.True(_converter.Calls.TryDequeue(out var intoTarget));
        Assert.Equal(Path.Combine(targetDirectory, "photo.dng"), intoTarget.Target);

        viewModel.RemoveTargetDirectoryCommand.Execute(null);

        Assert.Null(viewModel.TargetDirectory);
        Assert.Null(store.Stored.TargetDirectory);
        Assert.Equal(Texts.Get("Option_TargetDirectoryNone"), viewModel.TargetDirectoryText);
        Assert.False(viewModel.RemoveTargetDirectoryCommand.CanExecute(null));
        await RunToEndAsync(viewModel);
        Assert.True(_converter.Calls.TryDequeue(out var besideSource));
        Assert.Equal(Path.Combine(Path.GetDirectoryName(source)!, "photo.dng"), besideSource.Target);
    }

    // TC-U-83: cancelling the directory dialog leaves the target directory as it is.
    [Fact]
    public void TC_U_83_DirectoryDialogCancelled_TargetDirectoryUnchanged()
    {
        var store = new MemorySettingsStore();
        MainViewModel viewModel = Create(store, new AppSettings { TargetDirectory = @"D:\Target" });
        _dialogs.DirectoryToChoose = null;

        viewModel.ChooseTargetDirectoryCommand.Execute(null);

        Assert.Equal(@"D:\Target", viewModel.TargetDirectory);
        Assert.Equal(0, store.SaveCount);
    }

    // ---- TC-U-84: shot data of the selected file ----

    // TC-U-84: camera model, lens, exposure time, aperture and ISO value; the
    // lens as "19 mm F2.8" and "17-50 mm F2.8", empty without lens entries
    // (SRS-UI-009, SRS-UI-010).
    [Theory]
    [InlineData("19", "2.8 to 16", "19 mm F2.8")]
    [InlineData("17 to 50", "2.8 to 22", "17-50 mm F2.8")]
    [InlineData(null, null, "")]
    public void TC_U_84_SelectedFile_ShowsShotData(string? focalRange, string? apertureRange, string expectedLens)
    {
        MainViewModel viewModel = Create();
        string path = CreateFile("shot.x3f");
        var entries = new List<KeyValuePair<string, string>>
        {
            new("CAMMODEL", "SIGMA DP1 Merrill"),
            new("SH_DESC", "1/160"),
            new("AP_DESC", "5.6"),
            new("ISO", "100"),
        };
        if (focalRange is not null) entries.Add(new("LENSFRANGE", focalRange));
        if (apertureRange is not null) entries.Add(new("LENSARANGE", apertureRange));
        _shotData.ShotData[path] = new PropertyList(entries);
        viewModel.AddPathsAndWait(_dispatcher, [path]);

        viewModel.SetSelectedFiles([viewModel.Files[0]]);

        viewModel.WaitForShotData(_dispatcher);
        Assert.False(viewModel.IsShotDataUnreadable);
        Assert.Equal(new ShotDataDisplay("SIGMA DP1 Merrill", expectedLens, "1/160 s", "f/5.6", "100"), viewModel.ShotData);
    }

    // TC-U-84: a file whose shot data cannot be read shows a message in their
    // place (SRS-UI-011); selecting a readable file again shows its data.
    [Fact]
    public void TC_U_84_UnreadableShotData_ShowMessageInTheirPlace()
    {
        MainViewModel viewModel = Create();
        string readable = CreateFile("readable.x3f");
        string unreadable = CreateFile("unreadable.x3f");
        _shotData.ShotData[readable] = new PropertyList([new("CAMMODEL", "SIGMA DP2 Merrill")]);
        viewModel.AddPathsAndWait(_dispatcher, [readable, unreadable]);

        viewModel.SetSelectedFiles([viewModel.Files[1]]);

        viewModel.WaitForShotData(_dispatcher);
        Assert.True(viewModel.IsShotDataUnreadable);
        Assert.Null(viewModel.ShotData);
        Assert.Equal("Shot data cannot be read", viewModel.ShotDataUnreadableText);

        viewModel.SetSelectedFiles([viewModel.Files[0]]);

        viewModel.WaitForShotData(_dispatcher);
        Assert.False(viewModel.IsShotDataUnreadable);
        Assert.Equal("SIGMA DP2 Merrill", viewModel.ShotData?.Camera);
    }

    // TC-U-84: without a selection no shot data are shown and no message.
    [Fact]
    public void TC_U_84_NoSelection_ShowsNoShotDataAndNoMessage()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("unreadable.x3f")]);
        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        viewModel.WaitForShotData(_dispatcher);

        viewModel.SetSelectedFiles([]);

        Assert.Null(viewModel.ShotData);
        Assert.False(viewModel.IsShotDataUnreadable);
    }

    // TC-U-84: exposure time and aperture from SHUTTER and APERTURE when
    // SH_DESC and AP_DESC are not present, as in the DNG (table 1 of the SRS).
    [Fact]
    public void TC_U_84_ShotData_WithoutDescriptions_UseShutterAndAperture()
    {
        var display = ShotDataDisplay.From(new PropertyList(
        [
            new("SHUTTER", "0.004"),
            new("APERTURE", "8.0"),
            new("SH_DESC", " "),
            new("LENSFRANGE", "30"),
        ]));

        Assert.Equal(new ShotDataDisplay("", "30 mm", "0.004 s", "f/8.0", ""), display);
    }

    // TC-U-84: the reading service of the application reports a file that is
    // not an X3F file, a file of the format version 4.0 and a missing file as
    // shot data that cannot be read (SRS-UI-011, OP-124).
    [Fact]
    public void TC_U_84_ShotDataReader_UnreadableFiles_GiveNull()
    {
        string notX3f = CreateFile("text.x3f", "This is not an X3F file."u8.ToArray());
        byte[] version4 = new byte[256];
        "FOVb"u8.CopyTo(version4);
        BitConverter.GetBytes(0x00040000u).CopyTo(version4, 4);
        string quattro = CreateFile("quattro.x3f", version4);
        var reader = new ShotDataReader();

        Assert.Null(reader.Read(notX3f));
        Assert.Null(reader.Read(quattro));
        Assert.Null(reader.Read(Path.Combine(_folder.Path, "missing.x3f")));
    }

    // ---- TC-U-98: the luminance noise reduction depends on the colour noise reduction ----

    // TC-U-98: while the colour noise reduction is off, the option for the
    // luminance noise reduction is not available and keeps its value, also
    // over a restart (SRS-UI-025).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TC_U_98_ColourNoiseReductionOff_LocksLuminanceNoiseReduction_WhichKeepsItsValue(bool value)
    {
        var store = new SettingsStore(Path.Combine(_folder.Path, "Merrill Converter"));
        MainViewModel viewModel = Create(store, new AppSettings());
        viewModel.LuminanceNoiseReduction = value;
        Assert.True(viewModel.CanEditLuminanceNoiseReduction);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.ColorNoiseReduction = false;

        Assert.False(viewModel.CanEditLuminanceNoiseReduction);
        Assert.Contains(nameof(MainViewModel.CanEditLuminanceNoiseReduction), changed);
        Assert.Equal(value, viewModel.LuminanceNoiseReduction);

        MainViewModel restarted = Create(store, store.Load());
        Assert.False(restarted.CanEditLuminanceNoiseReduction);
        Assert.Equal(value, restarted.LuminanceNoiseReduction);

        changed.Clear();
        viewModel.ColorNoiseReduction = true;
        Assert.True(viewModel.CanEditLuminanceNoiseReduction);
        Assert.Contains(nameof(MainViewModel.CanEditLuminanceNoiseReduction), changed);
        Assert.Equal(value, viewModel.LuminanceNoiseReduction);
    }

    // ---- TC-U-101: preview and histogram of the selected file ----

    // TC-U-101: the shot data appear at once; a late result of the file
    // selected before is not shown, and its work is cancelled (SRS-UI-030).
    [Fact]
    public void TC_U_101_AnotherFileSelected_CancelsAndDropsTheResultsOfTheFirst()
    {
        MainViewModel viewModel = Create();
        string first = CreateShot("first.x3f", 0.1), second = CreateShot("second.x3f", 0.2);
        viewModel.AddPathsAndWait(_dispatcher, [first, second]);
        _pictures.Hold(first);

        viewModel.SetSelectedFiles([viewModel.Files[0]]);

        // The shot data do not wait for the pictures.
        viewModel.WaitForShotData(_dispatcher);
        Assert.Equal("SIGMA DP1 Merrill", viewModel.ShotData?.Camera);
        Assert.True(viewModel.IsFileShown);
        AssertNothingShown(viewModel);
        WaitFor(() => _pictures.Calls.Count == 2);

        viewModel.SetSelectedFiles([viewModel.Files[1]]);
        Assert.All(_pictures.Calls.Where(call => call.Path == first), call => Assert.True(call.Token.IsCancellationRequested));
        WaitFor(() => viewModel.Preview is not null && viewModel.Histogram is not null);

        _pictures.Release(first);
        WaitFor(() => _pictures.Returned == 4);
        // Time for a result that would arrive although it must not.
        Thread.Sleep(50);
        _dispatcher.RunPending();
        Assert.Same(_pictures.Previews[second], viewModel.Preview);
        Assert.Same(_pictures.Histograms[second], viewModel.Histogram);
        Assert.All(_pictures.Calls.Where(call => call.Path == second), call => Assert.False(call.Token.IsCancellationRequested));
    }

    // TC-U-101: a result that already waits for the thread of the user
    // interface when the selection changes is dropped as well.
    [Fact]
    public void TC_U_101_ResultWaitingInTheDispatcher_IsDroppedWhenTheSelectionIsRemoved()
    {
        MainViewModel viewModel = Create();
        string path = CreateShot("shot.x3f", 0.1);
        viewModel.AddPathsAndWait(_dispatcher, [path]);
        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        Assert.True(SpinWait.SpinUntil(() => _dispatcher.PendingCount == 3, Timeout));

        viewModel.SetSelectedFiles([]);
        _dispatcher.RunPending();

        Assert.False(viewModel.IsFileShown);
        AssertNothingShown(viewModel);
        Assert.Equal("", viewModel.SaturatedShareText);
    }

    // TC-U-101: the first of several files counts; when only further files
    // join it, nothing is read again; without a selection nothing is shown.
    [Fact]
    public void TC_U_101_SeveralFiles_TheFirstCounts()
    {
        MainViewModel viewModel = Create();
        string first = CreateShot("first.x3f", 0.1), second = CreateShot("second.x3f", 0.2);
        viewModel.AddPathsAndWait(_dispatcher, [first, second]);

        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        WaitFor(() => viewModel.Preview is not null && viewModel.Histogram is not null);
        viewModel.SetSelectedFiles([.. viewModel.Files]);
        Assert.Same(_pictures.Previews[first], viewModel.Preview);
        Assert.Equal(2, _pictures.Calls.Count);

        viewModel.RemoveSelectedCommand.Execute(null);
        AssertNothingShown(viewModel);
        Assert.False(viewModel.IsFileShown);
        Assert.Null(viewModel.ShotData);
    }

    // TC-U-101: files that are selected only for a moment are not read.
    [Fact]
    public void TC_U_101_GoingQuicklyThroughTheList_ReadsOnlyTheLastFile()
    {
        MainViewModel viewModel = Create(pictureDelay: TimeSpan.FromSeconds(1));
        string[] paths = [.. Enumerable.Range(0, 20).Select(i => CreateShot($"shot{i:00}.x3f", 0.1))];
        viewModel.AddPathsAndWait(_dispatcher, paths);

        foreach (FileItemViewModel file in viewModel.Files)
        {
            // Long enough for a reading without a delay to begin, much shorter than the delay.
            viewModel.SetSelectedFiles([file]);
            Thread.Sleep(10);
        }

        WaitFor(() => viewModel.Preview is not null && viewModel.Histogram is not null);

        Assert.Equal(2, _pictures.Calls.Count);
        Assert.All(_pictures.Calls, call => Assert.Equal(paths[^1], call.Path));
        viewModel.WaitForShotData(_dispatcher);
        Assert.Equal([paths[^1]], _shotData.Calls);
    }

    // TC-U-101: while files are removed, the list reports a new selection
    // after each one; the files that go as well are not read.
    [Fact]
    public void TC_U_101_SelectedFilesRemoved_SelectionsInBetweenAreIgnored()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateShot("a.x3f", 0.1), CreateShot("b.x3f", 0.1), CreateShot("c.x3f", 0.1), CreateShot("d.x3f", 0.1)]);
        FileItemViewModel[] selected = [.. viewModel.Files.Take(3)];
        viewModel.SetSelectedFiles(selected);
        WaitFor(() => viewModel.Preview is not null && viewModel.Histogram is not null);
        viewModel.Files.CollectionChanged += (_, _) => viewModel.SetSelectedFiles([.. selected.Where(viewModel.Files.Contains)]);

        viewModel.RemoveSelectedCommand.Execute(null);

        Assert.Single(viewModel.Files);
        Assert.Empty(viewModel.SelectedFiles);
        Assert.False(viewModel.IsFileShown);
        Assert.Equal(2, _pictures.Calls.Count);
        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        Assert.True(viewModel.IsFileShown);
    }

    // TC-U-101: preview and histogram are read during a run as well.
    [Fact]
    public async Task TC_U_101_SelectionDuringARun_ShowsPreviewAndHistogram()
    {
        MainViewModel viewModel = Create();
        string path = CreateShot("shot.x3f", 0.1);
        viewModel.AddPathsAndWait(_dispatcher, [path]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(viewModel.IsRunning);

        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        WaitFor(() => viewModel.Preview is not null && viewModel.Histogram is not null);

        Assert.True(viewModel.IsRunning);
        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.False(viewModel.IsRunning);
    }

    // TC-U-101: when one of the two cannot be read, a message takes its place
    // and the other is shown (SRS-UI-031).
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void TC_U_101_Failure_GivesAMessageInThePlaceOfTheOneThatFailed(bool hasPreview, bool hasHistogram)
    {
        MainViewModel viewModel = Create();
        string path = CreateShot("shot.x3f", 0.1), other = CreateShot("other.x3f", 0.1);
        if (!hasPreview) _pictures.Previews.Remove(path);
        if (!hasHistogram) _pictures.Histograms.Remove(path);
        viewModel.AddPathsAndWait(_dispatcher, [path, other]);

        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        WaitFor(() => (viewModel.Preview is not null || viewModel.IsPreviewUnavailable)
            && (viewModel.Histogram is not null || viewModel.IsHistogramUnavailable)
            && viewModel.ShotData is not null);

        Assert.Equal((hasPreview, !hasPreview), (viewModel.Preview is not null, viewModel.IsPreviewUnavailable));
        Assert.Equal((hasHistogram, !hasHistogram), (viewModel.Histogram is not null, viewModel.IsHistogramUnavailable));
        Assert.Equal("Preview cannot be read", viewModel.PreviewUnavailableText);
        Assert.Equal("Histogram cannot be computed", viewModel.HistogramUnavailableText);
        Assert.Equal(hasHistogram, viewModel.SaturatedShareText.Length > 0);
        Assert.NotNull(viewModel.ShotData);

        // The messages disappear with the selection of another file.
        viewModel.SetSelectedFiles([viewModel.Files[1]]);
        AssertNothingShown(viewModel);
    }

    // TC-U-101: the share of the saturated pixels in both languages
    // (SRS-UI-028).
    [Theory]
    [InlineData(UiLanguage.German, 0, "Sensor gesättigt: 0,00 %")]
    [InlineData(UiLanguage.German, 0.00001, "Sensor gesättigt: unter 0,01 %")]
    [InlineData(UiLanguage.German, 0.0032, "Sensor gesättigt: 0,32 %")]
    [InlineData(UiLanguage.German, 1, "Sensor gesättigt: 100,00 %")]
    [InlineData(UiLanguage.English, 0, "Sensor saturated: 0.00%")]
    [InlineData(UiLanguage.English, 0.00001, "Sensor saturated: less than 0.01%")]
    [InlineData(UiLanguage.English, 0.0032, "Sensor saturated: 0.32%")]
    [InlineData(UiLanguage.English, 1, "Sensor saturated: 100.00%")]
    public void TC_U_101_SaturatedShare_IsAPercentageWithTwoDecimals(UiLanguage language, double share, string expected)
    {
        Texts.Language = language;
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateShot("shot.x3f", share)]);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        WaitFor(() => viewModel.Histogram is not null);

        Assert.Equal(expected, viewModel.SaturatedShareText.Replace('\u00a0', ' '));
        Assert.Contains(nameof(MainViewModel.SaturatedShareText), changed);
    }

    // ---- TC-U-85: state of the window logic during and after a run ----

    // TC-U-85: during a run adding, removing, emptying, the options and start
    // are not available, cancel is; the progress is passed on. Afterwards
    // every file shows its result with cause and notes, the four counts are
    // correct and no log file is written (SRS-UI-004, SRS-UI-005, SRS-UI-012,
    // SRS-UI-013).
    [Fact]
    public async Task TC_U_85_Run_LocksWindowLogic_ShowsProgressResultsAndCounts()
    {
        MainViewModel viewModel = Create();
        string converted = CreateFile("a.x3f");
        string failed = CreateFile("b.x3f");
        string cancelled = CreateFile("c.x3f");
        string skipped = CreateFile("d.x3f");
        CreateFile("d.dng");
        _converter.Results["a.x3f"] = ConversionResult.Converted([NoteCode.IsoValuesNotAvailable, NoteCode.BorderCorrectionNotAvailable]);
        _converter.Results["b.x3f"] = ConversionResult.Failed(CauseCode.WriteFailed, "Access is denied.");
        _converter.Results["c.x3f"] = ConversionResult.Cancelled();
        viewModel.AddPathsAndWait(_dispatcher, [converted, failed, cancelled, skipped]);
        viewModel.SetSelectedFiles([viewModel.Files[0]]);
        string[] filesBefore = AllFiles();

        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _converter.Started == 3, Timeout));

        // Nothing of the run reaches the view model before the dispatcher runs it.
        Assert.All(viewModel.Files, file => Assert.Null(file.Result));
        Assert.Equal(0, viewModel.Progress);

        double expectedProgress = (3.0 / 11 + 1) / 4;   // three files at 1/11, the skipped file at 1
        Assert.True(SpinWait.SpinUntil(
            () =>
            {
                _dispatcher.RunPending();
                return viewModel.Files[3].Result is not null && Math.Abs(viewModel.Progress - expectedProgress) < 1e-12;
            },
            Timeout));
        Assert.True(viewModel.IsRunning);
        Assert.False(viewModel.CanChangeFileList);
        Assert.False(viewModel.CanEditOptions);
        Assert.False(viewModel.AddFilesCommand.CanExecute(null));
        Assert.False(viewModel.AddFolderCommand.CanExecute(null));
        Assert.False(viewModel.RemoveSelectedCommand.CanExecute(null));
        Assert.False(viewModel.ClearListCommand.CanExecute(null));
        Assert.False(viewModel.ChooseTargetDirectoryCommand.CanExecute(null));
        Assert.False(viewModel.StartCommand.CanExecute(null));
        Assert.True(viewModel.CancelCommand.CanExecute(null));
        Assert.True(viewModel.HelpCommand.CanExecute(null));
        Assert.False(viewModel.HasCounts);

        // The number of files with a result; the progress is passed on above.
        Assert.Equal("1 of 4 done", viewModel.ProgressText);

        // The result of the skipped file is shown during the run (SRS-UI-004).
        Assert.Equal($"Skipped (target file exists): {_folder.Path}", viewModel.Files[3].ResultText);

        // Dragged files are not taken during the run.
        viewModel.AddPaths([CreateFile("late.x3f")]);
        Assert.Equal(4, viewModel.Files.Count);

        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.False(viewModel.IsRunning);
        Assert.True(viewModel.CanEditOptions);
        Assert.True(viewModel.StartCommand.CanExecute(null));
        Assert.False(viewModel.CancelCommand.CanExecute(null));
        Assert.Equal(1, viewModel.Progress);
        Assert.Equal("4 of 4 done", viewModel.ProgressText);
        Assert.Equal(
        [
            "Converted: ISO values not available; Border correction not available",
            "Failed: DNG file cannot be written: Access is denied.",
            "Cancelled",
            $"Skipped (target file exists): {_folder.Path}",
        ],
            viewModel.Files.Select(file => file.ResultText));

        // In the list the directory of the existing file is shortened.
        Assert.StartsWith("Skipped: DNG in ", viewModel.Files[3].ResultSummary, StringComparison.Ordinal);
        Assert.EndsWith(Path.GetFileName(_folder.Path), viewModel.Files[3].ResultSummary, StringComparison.Ordinal);
        Assert.All(viewModel.Files.Take(3), file => Assert.Equal(file.ResultText, file.ResultSummary));
        Assert.True(viewModel.HasCounts);
        Assert.Equal(1, viewModel.ConvertedCount);
        Assert.Equal(1, viewModel.SkippedCount);
        Assert.Equal(1, viewModel.CancelledCount);
        Assert.Equal(1, viewModel.FailedCount);

        // No log file: the folder holds the files it held before, and the late file.
        Assert.Equal([.. filesBefore, Path.Combine(_folder.Path, "late.x3f")], AllFiles());
    }

    // TC-U-85: a skipped file shows the directory of the existing target file
    // (SRS-UI-004): completely in the tooltip, with its last two names in the
    // list. A new result is told to the view.
    [Theory]
    [InlineData(@"C:\Photos\2026\Merrill\DNG\a.dng", @"C:\Photos\2026\Merrill\DNG", "\u2026\\Merrill\\DNG")]
    [InlineData(@"C:\Photos\DNG\a.dng", @"C:\Photos\DNG", @"C:\Photos\DNG")]
    [InlineData(@"D:\a.dng", @"D:\", @"D:\")]
    [InlineData(@"\\server\share\DNG\a.dng", @"\\server\share\DNG", @"\\server\share\DNG")]
    [InlineData(@"\\server\share\2026\Merrill\DNG\a.dng", @"\\server\share\2026\Merrill\DNG", "\u2026\\Merrill\\DNG")]
    public void TC_U_85_SkippedFile_ShowsDirectoryOfExistingFile(string existingFile, string complete, string shortened)
    {
        var item = new FileItemViewModel(new FileListEntry(@"C:\Photos\a.x3f", null));
        var changed = new List<string?>();
        item.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        item.Result = ConversionResult.Skipped(existingFile);

        Assert.Equal("Skipped: DNG in " + shortened, item.ResultSummary);
        Assert.Equal("Skipped (target file exists): " + complete, item.ResultText);
        Assert.Contains(nameof(FileItemViewModel.ResultSummary), changed);
        Assert.Contains(nameof(FileItemViewModel.State), changed);

        item.Result = null;

        Assert.Equal(string.Empty, item.ResultSummary);
    }

    // TC-U-85: the options of the window are passed to the run, and the
    // number of conversions at the same time follows processors and free
    // memory (SRS-JOB-014) with the memory demand of one conversion.
    [Theory]
    [InlineData(4, 64L << 30, 4)]
    [InlineData(4, MainViewModel.MemoryDemandPerConversion * 2, 2)]
    [InlineData(4, MainViewModel.MemoryDemandPerConversion / 2, 1)]
    [InlineData(1, 64L << 30, 1)]
    public async Task TC_U_85_Run_UsesOptionsAndNumberOfConversionsAtTheSameTime(int processors, long freeMemory, int expected)
    {
        MainViewModel viewModel = Create();
        viewModel.HighlightDesaturation = true;
        viewModel.ColorNoiseReduction = false;
        _system.LogicalProcessors = processors;
        _system.FreePhysicalMemory = freeMemory;
        viewModel.AddPathsAndWait(_dispatcher, [.. Enumerable.Range(1, 6).Select(i => CreateFile($"file{i}.x3f"))]);

        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _converter.Started == expected, Timeout));
        Thread.Sleep(100);
        Assert.Equal(expected, _converter.Started);
        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.Equal(expected, _converter.MaxRunning);
        Assert.All(_converter.Calls, call =>
        {
            Assert.True(call.Options.HighlightDesaturation);
            Assert.False(call.Options.ColorNoiseReduction);
        });
        Assert.Equal(6, viewModel.ConvertedCount);
    }

    // TC-U-85: cancel stops the run; stopped and not started files are
    // "cancelled"; cancel is available once.
    [Fact]
    public async Task TC_U_85_Cancel_EndsRunWithCancelledFiles()
    {
        MainViewModel viewModel = Create();
        _system.LogicalProcessors = 1;
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f"), CreateFile("c.x3f")]);

        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _converter.Started == 1, Timeout));
        viewModel.CancelCommand.Execute(null);

        Assert.False(viewModel.CancelCommand.CanExecute(null));
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.Equal(1, _converter.Started);
        Assert.All(viewModel.Files, file => Assert.Equal(ResultStatus.Cancelled, file.Result?.Status));
        Assert.Equal(3, viewModel.CancelledCount);
        Assert.Equal(0, viewModel.ConvertedCount);
    }

    // TC-U-85: a new run starts with empty results and without counts.
    [Fact]
    public async Task TC_U_85_NewRun_ClearsResultsAndCounts()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        await RunToEndAsync(viewModel);
        Assert.True(viewModel.HasCounts);

        _converter.Hold();
        Task run = viewModel.StartAsync();

        Assert.Null(viewModel.Files[0].Result);
        Assert.Equal("Waiting", viewModel.Files[0].ResultText);
        Assert.False(viewModel.HasCounts);
        Assert.Equal(0, viewModel.Progress);
        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
    }

    // TC-U-84: the aperture with the decimal separator of the language, and all values in one line.
    [Fact]
    public void TC_U_84_ShotData_InGerman()
    {
        Texts.Language = UiLanguage.German;
        ShotDataDisplay display = ShotDataDisplay.From(new PropertyList([new("CAMMODEL", "SIGMA DP1 Merrill"), new("SH_DESC", "1/160"), new("AP_DESC", "5.6"), new("ISO", "100")]));

        Assert.Equal(("f/5,6", "ISO 100"), (display.Aperture, display.IsoText));
        Assert.Equal("SIGMA DP1 Merrill \u00b7 1/160 s \u00b7 f/5,6 \u00b7 ISO 100", display.Summary);
    }

    // ---- TC-U-86: closing during a run ----

    // TC-U-86: without a run the window closes without a question.
    [Fact]
    public void TC_U_86_CloseWithoutRun_ClosesWithoutQuestion()
    {
        MainViewModel viewModel = Create();

        Assert.True(viewModel.RequestClose());
        Assert.Empty(_dialogs.Confirmations);
    }

    // TC-U-86: answered with no, the run continues and the window stays open.
    [Fact]
    public async Task TC_U_86_CloseDuringRun_AnsweredNo_RunContinues()
    {
        MainViewModel viewModel = Create();
        bool closeRequested = false;
        viewModel.CloseRequested += (_, _) => closeRequested = true;
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _converter.Started == 1, Timeout));
        _dialogs.ConfirmAnswer = false;

        Assert.False(viewModel.RequestClose());

        Assert.Equal([Texts.Get("Message_ConfirmClose")], _dialogs.Confirmations);
        Assert.Equal(("Cancel the conversion?", "Cancel and close", "Keep converting"), _dialogs.Question);
        Assert.True(viewModel.CancelCommand.CanExecute(null));
        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.Equal(ResultStatus.Converted, viewModel.Files[0].Result?.Status);
        Assert.False(closeRequested);
    }

    // TC-U-86: answered with yes, the run is cancelled, and when it has ended
    // the window is asked to close; it may close then without a question.
    [Fact]
    public async Task TC_U_86_CloseDuringRun_AnsweredYes_CancelsThenCloses()
    {
        MainViewModel viewModel = Create();
        int closeRequests = 0;
        viewModel.CloseRequested += (_, _) => closeRequests++;
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f")]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _converter.Started == 2, Timeout));
        _dialogs.ConfirmAnswer = true;

        Assert.False(viewModel.RequestClose());
        Assert.False(viewModel.RequestClose());   // asked once only while the run ends

        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal(0, closeRequests);           // not before the run has ended
        _dispatcher.RunPending();

        Assert.Single(_dialogs.Confirmations);
        Assert.Equal(1, closeRequests);
        Assert.All(viewModel.Files, file => Assert.Equal(ResultStatus.Cancelled, file.Result?.Status));
        Assert.True(viewModel.RequestClose());
        Assert.Single(_dialogs.Confirmations);
    }

    // TC-U-86: the run ends while the question is open. The window closes at
    // once, and not without a question at the end of the next run.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TC_U_86_RunEndsDuringTheQuestion_TheAnswerCounts(bool answer)
    {
        MainViewModel viewModel = Create();
        int closeRequests = 0;
        viewModel.CloseRequested += (_, _) => closeRequests++;
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        _dialogs.ConfirmAnswer = answer;
        _dialogs.DuringConfirm = () =>
        {
            _converter.Release();
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    _dispatcher.RunPending();
                    return !viewModel.IsRunning;
                },
                Timeout));
        };

        Assert.Equal(answer, viewModel.RequestClose());

        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await RunToEndAsync(viewModel);
        Assert.Equal(0, closeRequests);
        Assert.Equal(ResultStatus.Converted, viewModel.Files[0].Result?.Status);
    }

    // ---- TC-U-119: end of the Windows session; TC-U-120: no sleep during a run ----

    // TC-U-119: the run is cancelled without a question; the method returns
    // after the conversions have ended, and the window may close.
    [Fact]
    public void TC_U_119_SessionEndsDuringRun_CancelsWithoutQuestion()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f")]);
        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _converter.Started == 2, Timeout));

        Assert.True(viewModel.EndSession(Timeout));

        Assert.True(run.IsCompleted);
        Assert.True(viewModel.RequestClose());
        Assert.Empty(_dialogs.Confirmations);
        _dispatcher.RunPending();
        Assert.All(viewModel.Files, file => Assert.Equal(ResultStatus.Cancelled, file.Result?.Status));
    }

    // TC-U-119: a conversion that does not end is not waited for longer than given.
    [Fact]
    public async Task TC_U_119_ConversionDoesNotEnd_WaitEnds()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        _converter.IgnoresCancellation = true;
        _converter.Hold();
        Task run = viewModel.StartAsync();
        Assert.True(SpinWait.SpinUntil(() => _converter.Started == 1, Timeout));

        Assert.False(viewModel.EndSession(TimeSpan.FromMilliseconds(50)));
        Assert.True(viewModel.RequestClose());

        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Empty(_dialogs.Confirmations);
    }

    [Fact]
    public void TC_U_119_SessionEndsWithoutRun_ReturnsAtOnce() => Assert.True(Create().EndSession(TimeSpan.Zero));

    // TC-U-120: Windows is kept from sleeping from the start of a run to its end (SRS-JOB-024).
    [Fact]
    public async Task TC_U_120_NoSleep_FromStartToEndOfTheRun()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f")]);
        _converter.Hold();
        Assert.Empty(_sleepPrevented);

        Task run = viewModel.StartAsync();
        Assert.Equal([true], _sleepPrevented);
        _converter.Release();
        await run.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();

        Assert.Equal([true, false], _sleepPrevented);
    }

    // ---- TC-U-88: change of the language ----

    // TC-U-88: the choice is stored; the texts stay in the old language; the
    // hint that the change takes effect at the next start is shown (SRS-UI-017).
    [Fact]
    public void TC_U_88_LanguageChanged_IsStored_TextsStay_HintShown()
    {
        var store = new MemorySettingsStore();
        MainViewModel viewModel = Create(store, store.Load());
        Assert.Equal(UiLanguage.English, viewModel.Language);
        string versionText = viewModel.VersionText;

        viewModel.Language = UiLanguage.German;
        _dispatcher.RunPending();

        Assert.Equal(UiLanguage.German, store.Stored.Language);
        Assert.Equal(UiLanguage.German, viewModel.Language);
        Assert.Equal(UiLanguage.English, Texts.Language);
        Assert.Equal(versionText, viewModel.VersionText);
        Assert.Equal("Skip", viewModel.ExistingTargetFileChoices[0].Text);
        Assert.Equal(["The new language takes effect the next time the application starts."], _dialogs.Messages);
    }

    // TC-U-88: choosing the language that is in effect changes nothing.
    [Fact]
    public void TC_U_88_SameLanguage_NothingStoredNoHint()
    {
        var store = new MemorySettingsStore();
        MainViewModel viewModel = Create(store, store.Load());

        viewModel.Language = UiLanguage.English;
        _dispatcher.RunPending();

        Assert.Equal(0, store.SaveCount);
        Assert.Empty(_dialogs.Messages);
    }

    // ---- TC-U-90: help ----

    // TC-U-90: the help service is asked to open the start page in the
    // language of the user interface (SRS-UI-021, SRS-HLP-002).
    [Theory]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.English)]
    public void TC_U_90_Help_OpensStartPageInLanguageOfUserInterface(UiLanguage language)
    {
        Texts.Language = language;
        MainViewModel viewModel = Create(new MemorySettingsStore(), new AppSettings { Language = language == UiLanguage.German ? UiLanguage.English : UiLanguage.German });

        viewModel.HelpCommand.Execute(null);
        _dispatcher.RunPending();

        Assert.Equal([language], _help.Opened);
        Assert.Empty(_dialogs.Messages);
    }

    // A help page that cannot be opened - missing, or no program for HTML
    // files - gives a message with its path (decision of the project owner).
    [Theory]
    [InlineData(UiLanguage.English, @"The help page cannot be opened: C:\Program\help\English\index.html")]
    [InlineData(UiLanguage.German, @"Die Hilfeseite kann nicht geöffnet werden: C:\Program\help\German\index.html")]
    public void TC_U_94_Help_CannotBeOpened_MessageWithPath(UiLanguage language, string expected)
    {
        Texts.Language = language;
        MainViewModel viewModel = Create();
        _help.Fails = true;

        viewModel.HelpCommand.Execute(null);
        _dispatcher.RunPending();

        Assert.Equal([expected], _dialogs.Messages);
    }

    // The help service reports a page that is missing instead of passing the
    // failure over.
    [Fact]
    public void TC_U_94_HelpService_MissingPage_ReportsFailure()
    {
        var help = new HelpService(Path.Combine(_folder.Path, "NoProgram"));

        Assert.False(help.Open(UiLanguage.English));
    }

    // TC-U-90: the start page lies beside the program file in help\de and help\en.
    [Theory]
    [InlineData(UiLanguage.German, "de")]
    [InlineData(UiLanguage.English, "en")]
    public void TC_U_90_HelpService_StartPageOfLanguage(UiLanguage language, string folder)
    {
        var help = new HelpService(@"C:\Program Files\Merrill Converter");

        Assert.Equal(Path.Combine(@"C:\Program Files\Merrill Converter", "help", folder, "index.html"), help.GetStartPage(language));
    }

    // ---- File list (SRS-UI-002, SRS-UI-003) ----

    // Files of the file dialog: only X3F files, each once.
    [Fact]
    public void AddFiles_WithFileDialog_TakesX3fFilesOnce()
    {
        MainViewModel viewModel = Create();
        string first = CreateFile("first.x3f");
        _dialogs.FilesToChoose = [first, CreateFile("second.X3F"), CreateFile("notes.txt")];

        viewModel.AddFilesCommand.Execute(null);
        viewModel.WaitForAdding(_dispatcher);
        _dialogs.FilesToChoose = [first];
        viewModel.AddFilesCommand.Execute(null);
        viewModel.WaitForAdding(_dispatcher);

        Assert.Equal(["first.x3f", "second.X3F"], viewModel.Files.Select(file => file.Name));
        Assert.Equal(_folder.Path, viewModel.Files[0].Directory);
        Assert.Equal([Texts.Get("Dialog_AddFiles"), Texts.Get("Dialog_AddFiles")], _dialogs.FileDialogTitles);
        Assert.True(viewModel.StartCommand.CanExecute(null));
        Assert.True(viewModel.ClearListCommand.CanExecute(null));
    }

    // A directory of the directory dialog: its X3F files, subdirectories as
    // the option is set at this moment (SRS-JOB-001).
    [Theory]
    [InlineData(false, new[] { "top.x3f" })]
    [InlineData(true, new[] { "deep.x3f", "top.x3f" })]
    public void AddFolder_WithDirectoryDialog_FollowsOptionForSubdirectories(bool includeSubdirectories, string[] expected)
    {
        MainViewModel viewModel = Create();
        viewModel.IncludeSubdirectories = includeSubdirectories;
        CreateFile(Path.Combine("Shots", "top.x3f"));
        CreateFile(Path.Combine("Shots", "Sub", "deep.x3f"));
        _dialogs.DirectoryToChoose = Path.Combine(_folder.Path, "Shots");

        viewModel.AddFolderCommand.Execute(null);
        viewModel.WaitForAdding(_dispatcher);

        Assert.Equal(expected, viewModel.Files.Select(file => file.Name).Order());
        Assert.Equal([Texts.Get("Dialog_AddFolder")], _dialogs.DirectoryDialogTitles);
        Assert.All(viewModel.Files, file => Assert.Equal(Path.Combine(_folder.Path, "Shots"), file.Entry.AddedDirectory));
    }

    // Dragged files and directories (SRS-UI-002): directories with their X3F
    // files, other files ignored without notice (SRS-JOB-002).
    [Fact]
    public void AddPaths_DraggedFilesAndDirectory_AreAdded()
    {
        MainViewModel viewModel = Create();
        string single = CreateFile("single.x3f");
        CreateFile(Path.Combine("Shots", "inside.x3f"));
        CreateFile(Path.Combine("Shots", "image.jpg"));

        viewModel.AddPathsAndWait(_dispatcher, [single, Path.Combine(_folder.Path, "Shots"), CreateFile("readme.txt")]);

        Assert.Equal(["single.x3f", "inside.x3f"], viewModel.Files.Select(file => file.Name));
        Assert.Null(viewModel.Files[0].Entry.AddedDirectory);
        Assert.Equal(Path.Combine(_folder.Path, "Shots"), viewModel.Files[1].Entry.AddedDirectory);
        Assert.Empty(_dialogs.Messages);
    }

    // TC-U-93: a dragged path that is neither a file nor a directory, for
    // example a directory on a drive that does not answer, gives a message
    // (SRS-UI-043); the other paths are added.
    [Theory]
    [InlineData(UiLanguage.English, "“{0}” was not found, or its drive does not answer. Nothing was added from it.")]
    [InlineData(UiLanguage.German, "„{0}“ wurde nicht gefunden, oder das Laufwerk antwortet nicht. Daraus wurde nichts hinzugefügt.")]
    public void TC_U_93_DraggedPathNotFound_GivesAMessage(UiLanguage language, string message)
    {
        Texts.Language = language;
        MainViewModel viewModel = Create();
        string missing = Path.Combine(_folder.Path, "missing");

        viewModel.AddPathsAndWait(_dispatcher, [missing, CreateFile("single.x3f")]);
        _dispatcher.RunPending();

        Assert.Equal(["single.x3f"], viewModel.Files.Select(file => file.Name));
        Assert.Equal([string.Format(message, missing)], _dialogs.Messages);
    }

    // TC-U-93: several paths of one addition give one message with the first
    // five and the number of the others.
    [Theory]
    [InlineData(UiLanguage.English, 2, "Nothing was added from 2 paths:", "{0}: not found, or the drive does not answer", null)]
    [InlineData(UiLanguage.German, 5, "Aus 5 Pfaden wurde nichts hinzugefügt:", "{0}: nicht gefunden, oder das Laufwerk antwortet nicht", null)]
    [InlineData(UiLanguage.English, 8, "Nothing was added from 8 paths:", "{0}: not found, or the drive does not answer", "and 3 more")]
    [InlineData(UiLanguage.German, 6, "Aus 6 Pfaden wurde nichts hinzugefügt:", "{0}: nicht gefunden, oder das Laufwerk antwortet nicht", "und 1 weitere")]
    public void TC_U_93_SeveralPathsNotFound_GiveOneMessage(UiLanguage language, int count, string heading, string line, string? end)
    {
        Texts.Language = language;
        MainViewModel viewModel = Create();
        string[] missing = [.. Enumerable.Range(1, count).Select(i => Path.Combine(_folder.Path, $"missing{i}"))];

        viewModel.AddPathsAndWait(_dispatcher, [.. missing, CreateFile("single.x3f")]);
        _dispatcher.RunPending();

        string[] expected = [heading, "", .. missing.Take(5).Select(path => string.Format(line, path)), .. end is null ? Array.Empty<string>() : [end]];
        Assert.Equal([string.Join(Environment.NewLine, expected)], _dialogs.Messages);
        Assert.Equal(["single.x3f"], viewModel.Files.Select(file => file.Name));
    }

    // Many files are removed with a single notification of the list.
    [Fact]
    public void RemoveSelected_ManyFiles_OneNotification()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [.. Enumerable.Range(0, 200).Select(i => CreateFile($"{i:000}.x3f"))]);
        viewModel.SetSelectedFiles([.. viewModel.Files.Where((_, i) => i % 4 != 0)]);
        int notifications = 0;
        viewModel.Files.CollectionChanged += (_, _) => notifications++;

        viewModel.RemoveSelectedCommand.Execute(null);

        Assert.Equal(1, notifications);
        Assert.Equal(Enumerable.Range(0, 50).Select(i => $"{4 * i:000}.x3f"), viewModel.Files.Select(file => file.Name));
        Assert.Empty(viewModel.SelectedFiles);
        Assert.Null(viewModel.ShownFile);
    }

    // A directory of the directory dialog that cannot be read adds nothing;
    // the user gets a message with the directory and the message of Windows
    // (decision of the project owner).
    [Fact]
    public void TC_U_93_AddFolder_DirectoryCannotBeRead_AddsNothing_MessageWithDirectoryAndWindowsMessage()
    {
        MainViewModel viewModel = Create();
        string missing = Path.Combine(_folder.Path, "missing");
        _dialogs.DirectoryToChoose = missing;

        viewModel.AddFolderCommand.Execute(null);
        viewModel.WaitForAdding(_dispatcher);
        _dispatcher.RunPending();

        Assert.Empty(viewModel.Files);
        string message = Assert.Single(_dialogs.Messages);
        string windowsMessage = Assert.Throws<DirectoryNotFoundException>(() => Directory.EnumerateFiles(missing).Any()).Message;
        Assert.Equal($"The folder “{missing}” cannot be read: {windowsMessage}", message);
    }

    // A dragged directory without the right to read it adds nothing and is
    // told; the other dragged paths are added all the same.
    [Fact]
    public void TC_U_93_AddPaths_DraggedDirectoryCannotBeRead_OtherPathsAdded_Message()
    {
        MainViewModel viewModel = Create();
        string denied = Path.Combine(_folder.Path, "Denied");
        CreateFile(Path.Combine("Denied", "hidden.x3f"));
        string single = CreateFile("single.x3f");
        string other = Path.Combine(_folder.Path, "Other");
        CreateFile(Path.Combine("Other", "inside.x3f"));
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        var directory = new DirectoryInfo(denied);
        DirectorySecurity security = directory.GetAccessControl();
        security.AddAccessRule(rule);
        directory.SetAccessControl(security);
        try
        {
            viewModel.AddPathsAndWait(_dispatcher, [denied, single, other]);
            _dispatcher.RunPending();
        }
        finally
        {
            security.RemoveAccessRule(rule);
            directory.SetAccessControl(security);
        }

        Assert.Equal(["single.x3f", "inside.x3f"], viewModel.Files.Select(file => file.Name));
        string message = Assert.Single(_dialogs.Messages);
        Assert.StartsWith($"The folder “{denied}” cannot be read: ", message);
        Assert.True(message.Length > $"The folder “{denied}” cannot be read: ".Length, message);
    }

    // The message is in the language of the user interface.
    [Fact]
    public void TC_U_93_AddFolder_DirectoryCannotBeRead_MessageInGerman()
    {
        Texts.Language = UiLanguage.German;
        MainViewModel viewModel = Create();
        string missing = Path.Combine(_folder.Path, "missing");
        _dialogs.DirectoryToChoose = missing;

        viewModel.AddFolderCommand.Execute(null);
        viewModel.WaitForAdding(_dispatcher);
        _dispatcher.RunPending();

        Assert.StartsWith($"Der Ordner „{missing}“ kann nicht gelesen werden: ", Assert.Single(_dialogs.Messages));
    }

    // Selected files can be removed, and the list can be emptied (SRS-UI-003).
    [Fact]
    public void RemoveSelected_AndClearList_RemoveFiles()
    {
        MainViewModel viewModel = Create();
        viewModel.AddPathsAndWait(_dispatcher, [CreateFile("a.x3f"), CreateFile("b.x3f"), CreateFile("c.x3f")]);
        Assert.False(viewModel.RemoveSelectedCommand.CanExecute(null));

        viewModel.SetSelectedFiles([viewModel.Files[0], viewModel.Files[2]]);
        Assert.True(viewModel.RemoveSelectedCommand.CanExecute(null));
        viewModel.RemoveSelectedCommand.Execute(null);

        Assert.Equal(["b.x3f"], viewModel.Files.Select(file => file.Name));
        Assert.Empty(viewModel.SelectedFiles);
        Assert.False(viewModel.RemoveSelectedCommand.CanExecute(null));

        // A removed file can be added again.
        viewModel.AddPathsAndWait(_dispatcher, [Path.Combine(_folder.Path, "a.x3f")]);
        Assert.Equal(["b.x3f", "a.x3f"], viewModel.Files.Select(file => file.Name));

        viewModel.ClearListCommand.Execute(null);

        Assert.Empty(viewModel.Files);
        Assert.False(viewModel.ClearListCommand.CanExecute(null));
        Assert.False(viewModel.StartCommand.CanExecute(null));
    }

    // ---- Name and version (SRS-UI-022) ----

    [Fact]
    public void NameAndVersion_AreThoseOfTheApplication()
    {
        MainViewModel viewModel = Create();

        Assert.Equal("Merrill Converter", viewModel.ApplicationName);
        Assert.Equal("Version " + DngWriter.ApplicationVersion, viewModel.VersionText);
    }

    // ---- Helpers ----

    private MainViewModel Create(TimeSpan pictureDelay = default) => Create(new MemorySettingsStore(), new AppSettings(), pictureDelay);

    private MainViewModel Create(ISettingsStore store, AppSettings settings, TimeSpan pictureDelay = default) =>
        new(store, settings, _dialogs, _shotData, _pictures, _system, _help, _explorer, _converter, _dispatcher.Dispatch) { PictureDelay = pictureDelay, PreventSleep = _sleepPrevented.Add };

    private async Task RunToEndAsync(MainViewModel viewModel)
    {
        await viewModel.StartAsync().WaitAsync(Timeout, TestContext.Current.CancellationToken);
        _dispatcher.RunPending();
        Assert.False(viewModel.IsRunning);
    }

    /// <summary>A file with shot data, preview and histogram.</summary>
    private string CreateShot(string name, double saturatedShare)
    {
        string path = CreateFile(name);
        _shotData.ShotData[path] = new PropertyList([new("CAMMODEL", "SIGMA DP1 Merrill")]);
        BitmapSource preview = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new byte[3], 3);
        preview.Freeze();
        _pictures.Previews[path] = preview;
        long[] curve = new long[RawHistogram.ClassCount];
        _pictures.Histograms[path] = new RawHistogram(curve, curve, curve, curve, saturatedShare);
        return path;
    }

    /// <summary>Runs what the background work passes to the user interface until the condition holds.</summary>
    private void WaitFor(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(
        () =>
        {
            _dispatcher.RunPending();
            return condition();
        },
        Timeout));

    private static void AssertNothingShown(MainViewModel viewModel)
    {
        Assert.Null(viewModel.Preview);
        Assert.Null(viewModel.Histogram);
        Assert.False(viewModel.IsPreviewUnavailable);
        Assert.False(viewModel.IsHistogramUnavailable);
    }

    private string CreateFile(string relativePath, byte[]? content = null)
    {
        string path = Path.Combine(_folder.Path, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content ?? []);
        return path;
    }

    private string[] AllFiles() =>
        [.. Directory.GetFiles(_folder.Path, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase)];
}
