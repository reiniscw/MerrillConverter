using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.Core;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Histogram;

namespace MerrillConverter.App.ViewModel;

/// <summary>
/// The state and the commands of the main window (section 5.3 of the
/// architecture documentation): file list, options, preview, shot data and
/// histogram of the selected file, run with progress, results and counts, language, help.
/// </summary>
/// <remarks>
/// <para>
/// The view model is used on the thread of the user interface. The run
/// raises its events on threads of its own; the view model passes them to
/// the thread of the user interface with the dispatcher that it receives, in
/// the order of the events. The end of a run takes the same way, so that it
/// comes after the last result.
/// </para>
/// <para>
/// Shot data, preview and histogram of the selected file are read in the
/// background, each on its own (SRS-UI-030, SRS-UI-031). Their results take
/// the way through the dispatcher as well; a result that arrives after
/// another file has been selected is dropped there.
/// </para>
/// <para>
/// No access to files or directories waits on the thread of the user
/// interface (SRS-UI-041): a drive in the network that does not answer takes
/// about 20 seconds for each. The settings file, which is not in the network
/// as a rule, is the exception.
/// </para>
/// <para>
/// Every change of a setting is stored at once (SRS-SET-004). When the
/// settings file cannot be written, the change stays in effect until the
/// application ends, and the user is told so once per cause of the failure
/// (decision of the project owner).
/// </para>
/// <para>
/// Messages are shown through the dispatcher, after the action that caused
/// them has returned - for example after a drop, so that the Explorer does
/// not wait for the message window.
/// </para>
/// </remarks>
public sealed class MainViewModel : ObservableObject
{
    /// <summary>
    /// The memory demand of one conversion, for the number of conversions at
    /// the same time (SRS-JOB-014).
    /// </summary>
    /// <remarks>
    /// Measured in WP-5.5 with the measuring program (release build, default
    /// options, the 7 files of the acceptance test set, one conversion per
    /// process): peak private bytes 502 to 538 MiB, peak working set 513 to
    /// 546 MiB; rounded up to 768 MiB, a margin for the memory that the
    /// runtime frees only later (in runs of the 7 files in one process the
    /// peak private bytes were 1300, 1386, 2509 and 2288 MiB with 1, 2, 3 and
    /// 4 conversions at the same time, with 32 GiB of memory mostly free).
    /// </remarks>
    public const long MemoryDemandPerConversion = 768L << 20;

    /// <summary>How many paths that could not be added a message names.</summary>
    private const int MaxFailuresShown = 5;

    private readonly ISettingsStore _settingsStore;
    private readonly IDialogService _dialogs;
    private readonly IShotDataReader _shotDataReader;
    private readonly IPictureReader _pictureReader;
    private readonly ISystemInformation _systemInformation;
    private readonly IHelpService _help;
    private readonly IExplorerService _explorer;
    private readonly IFileConverter _converter;
    private readonly Action<Action> _dispatch;
    private readonly FileList _fileList = new();
    private readonly FileCollection _files = [];
    private readonly RelayCommand[] _commands;

    /// <summary>The message of the last failure to store the settings; null after a success.</summary>
    private string? _settingsFailure;

    /// <summary>The changes that could not be stored yet, for the next attempt; null after a success.</summary>
    private Func<AppSettings, AppSettings>? _unsavedChange;

    private AppSettings _settings;
    private UiLanguage _language;
    private IReadOnlyList<FileItemViewModel> _selectedFiles = [];
    private ShotDataDisplay? _shotData;
    private bool _isShotDataUnreadable;

    /// <summary>The file whose shot data, preview and histogram are shown.</summary>
    private FileItemViewModel? _shownFile;

    /// <summary>Ends the reading of shot data, preview and histogram of <see cref="_shownFile"/>.</summary>
    private CancellationTokenSource? _fileCancellation;
    private bool _isRemovingFiles;

    /// <summary>The additions to the file list that have not ended, and what ends them; used only on the thread of the user interface.</summary>
    private int _pendingAdditions;
    private CancellationTokenSource? _additionCancellation;

    /// <summary>The paths that are being opened in the Explorer; used only on the thread of the user interface.</summary>
    private readonly HashSet<string> _openingPaths = new(StringComparer.OrdinalIgnoreCase);

    private BitmapSource? _preview;
    private bool _isPreviewUnavailable;
    private RawHistogram? _histogram;
    private bool _isHistogramUnavailable;
    private CancellationTokenSource? _cancellation;
    private bool _isRunning;
    private bool _closeAfterRun;

    /// <summary>The current or last run; it ends without the thread of the user interface.</summary>
    private Task _run = Task.CompletedTask;
    private bool _isSessionEnding;
    private double _progress;
    private int _runFileCount;
    private int _completedCount;
    private RemainingTime? _remainingTime;
    private bool _hasCounts;
    private int _convertedCount;
    private int _skippedCount;
    private int _cancelledCount;
    private int _failedCount;

    /// <param name="settingsStore">Stores the settings at every change.</param>
    /// <param name="settings">The settings read at the start.</param>
    /// <param name="dialogs">File, directory, confirmation and message dialogs.</param>
    /// <param name="shotDataReader">Reads the shot data of the selected file.</param>
    /// <param name="pictureReader">Reads preview and histogram of the selected file.</param>
    /// <param name="systemInformation">Number of processors and free memory at the start of a run.</param>
    /// <param name="help">Opens the help.</param>
    /// <param name="explorer">Opens the Explorer.</param>
    /// <param name="converter">The conversion of one file.</param>
    /// <param name="dispatch">
    /// Runs an action on the thread of the user interface, after the actions
    /// passed to it before; the application passes the dispatcher of WPF, a
    /// test a stand-in.
    /// </param>
    public MainViewModel(
        ISettingsStore settingsStore,
        AppSettings settings,
        IDialogService dialogs,
        IShotDataReader shotDataReader,
        IPictureReader pictureReader,
        ISystemInformation systemInformation,
        IHelpService help,
        IExplorerService explorer,
        IFileConverter converter,
        Action<Action> dispatch)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(shotDataReader);
        ArgumentNullException.ThrowIfNull(pictureReader);
        ArgumentNullException.ThrowIfNull(systemInformation);
        ArgumentNullException.ThrowIfNull(help);
        ArgumentNullException.ThrowIfNull(explorer);
        ArgumentNullException.ThrowIfNull(converter);
        ArgumentNullException.ThrowIfNull(dispatch);

        _settingsStore = settingsStore;
        _settings = settings;
        _dialogs = dialogs;
        _shotDataReader = shotDataReader;
        _pictureReader = pictureReader;
        _systemInformation = systemInformation;
        _help = help;
        _explorer = explorer;
        _converter = converter;
        _dispatch = dispatch;

        // The language shown is the stored one or, when none is stored, the
        // one in effect (SRS-UI-016).
        _language = settings.Language ?? Texts.Language;

        ExistingTargetFileChoices =
            [.. Enum.GetValues<ExistingTargetFileRule>().Select(rule => new OptionChoice<ExistingTargetFileRule>(rule, Texts.Get("ExistingTargetFile_" + rule)))];
        LanguageChoices =
        [
            new OptionChoice<UiLanguage>(UiLanguage.German, Texts.Get("Language_German")),
            new OptionChoice<UiLanguage>(UiLanguage.English, Texts.Get("Language_English")),
        ];

        AddFilesCommand = new RelayCommand(AddFiles, () => CanChangeFileList);
        AddFolderCommand = new RelayCommand(AddFolder, () => CanChangeFileList);
        RemoveSelectedCommand = new RelayCommand(RemoveSelected, () => CanChangeFileList && _selectedFiles.Count > 0);
        ClearListCommand = new RelayCommand(ClearList, () => CanChangeFileList && (Files.Count > 0 || IsAddingFiles));
        ChooseTargetDirectoryCommand = new RelayCommand(ChooseTargetDirectory, () => CanEditOptions);
        RemoveTargetDirectoryCommand = new RelayCommand(RemoveTargetDirectory, () => CanEditOptions && TargetDirectory is not null);
        ResetOptionsCommand = new RelayCommand(() => ChangeSettings(ResetOptions, propertyName: null), () => CanEditOptions && ResetOptions(_settings) != _settings);
        OpenTargetDirectoryCommand = new RelayCommand(OpenTargetDirectory, () => TargetDirectory is not null);
        ShowDngFileCommand = new RelayCommand(ShowDngFile, () => _shownFile?.DngFile is not null);
        OpenLargePreviewCommand = new RelayCommand(() => LargePreviewRequested?.Invoke(this, EventArgs.Empty), () => _shownFile is not null);
        StartCommand = new RelayCommand(() => _ = StartAsync(), () => CanStart);
        StartSelectedCommand = new RelayCommand(() => _ = StartSelectedAsync(), () => CanStartSelected);
        RetryCommand = new RelayCommand(() => _ = RetryAsync(), () => CanRetry);
        CancelCommand = new RelayCommand(Cancel, () => IsAddingFiles || (_isRunning && _cancellation is { IsCancellationRequested: false }));
        HelpCommand = new RelayCommand(OpenHelp);
        _commands =
        [
            AddFilesCommand, AddFolderCommand, RemoveSelectedCommand, ClearListCommand,
            ChooseTargetDirectoryCommand, RemoveTargetDirectoryCommand, OpenTargetDirectoryCommand, ResetOptionsCommand,
            ShowDngFileCommand, OpenLargePreviewCommand, StartCommand, StartSelectedCommand, RetryCommand, CancelCommand,
        ];
    }

    /// <summary>Asks the window to close, after a run that was cancelled because the user closed the window (SRS-UI-014).</summary>
    public event EventHandler? CloseRequested;

    /// <summary>A run has ended, and the window stays open; the taskbar draws the attention to it (SRS-UI-050).</summary>
    public event EventHandler? RunEnded;

    /// <summary>Asks the window to show the large preview (SRS-UI-037).</summary>
    public event EventHandler? LargePreviewRequested;

    /// <summary>Tells the window that <see cref="SelectFile"/> has selected a file, so that the file list marks it.</summary>
    public event EventHandler<FileItemViewModel>? FileSelected;

    // ---- Name and version (SRS-UI-022) ----

    /// <summary>The name of the application.</summary>
    public string ApplicationName => DngWriter.ApplicationName;

    /// <summary>The version of the application as text, for example "Version 0.1.0".</summary>
    public string VersionText => string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_Version"), DngWriter.ApplicationVersion);

    // ---- File list (SRS-UI-002 to SRS-UI-004) ----

    /// <summary>The files of the file list, in its order.</summary>
    public ObservableCollection<FileItemViewModel> Files => _files;

    /// <summary>The files selected in the file list.</summary>
    public IReadOnlyList<FileItemViewModel> SelectedFiles => _selectedFiles;

    /// <summary>Whether files can be added and removed: not during a run (SRS-UI-013).</summary>
    public bool CanChangeFileList => !_isRunning;

    public RelayCommand AddFilesCommand { get; }

    public RelayCommand AddFolderCommand { get; }

    public RelayCommand RemoveSelectedCommand { get; }

    public RelayCommand ClearListCommand { get; }

    /// <summary>Opens the Explorer with the DNG file of the selected file marked (SRS-UI-035), also during a run.</summary>
    public RelayCommand ShowDngFileCommand { get; }

    /// <summary>Whether the Explorer is being opened (SRS-UI-041).</summary>
    public bool IsOpeningExplorer => _openingPaths.Count > 0;

    /// <summary>
    /// Whether files are being added: directories are searched in the
    /// background. No run can start meanwhile, because it would leave out the
    /// files that are still to come; <see cref="CancelCommand"/> and emptying
    /// the list end it (SRS-UI-042).
    /// </summary>
    public bool IsAddingFiles => _pendingAdditions > 0;

    /// <summary>Whether something of this is going on; the mouse pointer shows it (SRS-UI-041).</summary>
    public bool IsWaiting => IsOpeningExplorer || IsAddingFiles;

    /// <summary>Tells whether a file exists; a test passes a stand-in.</summary>
    public Func<string, bool> FileExists { get; init; } = File.Exists;

    /// <summary>Tells whether a directory exists; a test passes a stand-in.</summary>
    public Func<string, bool> DirectoryExists { get; init; } = Directory.Exists;

    /// <summary>Keeps Windows from going to sleep during a run (SRS-JOB-024); a test passes a stand-in.</summary>
    public Action<bool> PreventSleep { get; init; } = SleepPrevention.Set;

    /// <summary>The clock for the remaining time (SRS-UI-051); a test passes a stand-in.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>Opens the large preview of the selected file (SRS-UI-037), also during a run.</summary>
    public RelayCommand OpenLargePreviewCommand { get; }

    /// <summary>
    /// Adds dragged files and directories (SRS-UI-002): a directory with its
    /// files, as with the directory dialog; other paths as files. Nothing
    /// happens during a run. The files appear when they have been found
    /// (<see cref="IsAddingFiles"/>).
    /// </summary>
    public void AddPaths(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        if (CanChangeFileList)
        {
            StartAdding([.. paths], DirectoryExists, path => FileList.IsX3fFile(path) || FileExists(path));
        }
    }

    /// <summary>Takes the selection of the file list; shot data, preview and histogram of the first selected file are shown.</summary>
    public void SetSelectedFiles(IReadOnlyList<FileItemViewModel> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        if (_isRemovingFiles)
        {
            return;
        }

        _selectedFiles = [.. files];
        OnPropertyChanged(nameof(SelectedFiles));
        FileItemViewModel? shown = _selectedFiles.Count > 0 ? _selectedFiles[0] : null;
        if (shown != _shownFile)
        {
            ShowFile(shown);
        }

        RefreshCommands();
    }

    /// <summary>Selects one file, as a click on it in the file list does.</summary>
    public void SelectFile(FileItemViewModel file)
    {
        ArgumentNullException.ThrowIfNull(file);
        SetSelectedFiles([file]);
        FileSelected?.Invoke(this, file);
    }

    /// <summary>The state of a window with the large preview; to be disposed when the window closes.</summary>
    public LargePreviewViewModel CreateLargePreview() => new(this, _pictureReader, _dispatch, PictureDelay);

    /// <summary>How long a file has to be selected before its shot data, its preview and its histogram are read.</summary>
    public TimeSpan PictureDelay { get; init; } = TimeSpan.FromMilliseconds(150);

    // ---- Shot data (SRS-UI-009 to SRS-UI-011) ----

    /// <summary>The shot data of the selected file; <see langword="null"/> when none is selected, while they are read and when they cannot be read.</summary>
    public ShotDataDisplay? ShotData
    {
        get => _shotData;
        private set => SetProperty(ref _shotData, value);
    }

    /// <summary>Whether the shot data of the selected file cannot be read; the window then shows a message in their place.</summary>
    public bool IsShotDataUnreadable
    {
        get => _isShotDataUnreadable;
        private set => SetProperty(ref _isShotDataUnreadable, value);
    }

    /// <summary>The message in place of shot data that cannot be read (SRS-UI-011).</summary>
    public string ShotDataUnreadableText => Texts.Get("ShotData_Unreadable");

    // ---- Preview and histogram (SRS-UI-026 to SRS-UI-031) ----

    /// <summary>The file whose shot data, preview and histogram are shown: the first selected one; <see langword="null"/> when none is selected.</summary>
    public FileItemViewModel? ShownFile => _shownFile;

    /// <summary>Whether a file is selected, so that there is a place for its preview and its histogram.</summary>
    public bool IsFileShown => _shownFile is not null;

    /// <summary>The preview of the selected file; <see langword="null"/> when none is selected, while it is read and when it cannot be read.</summary>
    public BitmapSource? Preview
    {
        get => _preview;
        private set => SetProperty(ref _preview, value);
    }

    /// <summary>Whether the camera image of the selected file cannot be read or decoded; the window then shows a message in place of the preview.</summary>
    public bool IsPreviewUnavailable
    {
        get => _isPreviewUnavailable;
        private set => SetProperty(ref _isPreviewUnavailable, value);
    }

    /// <summary>The message in place of a preview that cannot be shown.</summary>
    public string PreviewUnavailableText => Texts.Get("Preview_Unavailable");

    /// <summary>The histogram of the selected file; <see langword="null"/> when none is selected, while it is computed and when it cannot be computed.</summary>
    public RawHistogram? Histogram
    {
        get => _histogram;
        private set
        {
            if (SetProperty(ref _histogram, value))
            {
                OnPropertyChanged(nameof(SaturatedShareText));
                OnPropertyChanged(nameof(IsHistogramPending));
            }
        }
    }

    /// <summary>Whether the histogram of the selected file cannot be computed; the window then shows a message in its place.</summary>
    public bool IsHistogramUnavailable
    {
        get => _isHistogramUnavailable;
        private set
        {
            if (SetProperty(ref _isHistogramUnavailable, value))
            {
                OnPropertyChanged(nameof(IsHistogramPending));
            }
        }
    }

    /// <summary>Whether the histogram of the selected file is still being computed; the window then says so.</summary>
    public bool IsHistogramPending => IsFileShown && _histogram is null && !_isHistogramUnavailable;

    /// <summary>The message in place of a histogram that cannot be computed.</summary>
    public string HistogramUnavailableText => Texts.Get("Histogram_Unavailable");

    /// <summary>The share of the saturated pixels as text, for example "Sensor saturated: 0.32%"; empty without a histogram (SRS-UI-028).</summary>
    public string SaturatedShareText => _histogram is { } histogram ? FormatSaturatedShare(histogram.SaturatedShare) : string.Empty;

    // ---- Options (SRS-UI-006 to SRS-UI-008) ----

    /// <summary>Whether the options can be changed: not during a run (SRS-UI-013).</summary>
    public bool CanEditOptions => !_isRunning;

    /// <summary>The target directory; <see langword="null"/> when none is set.</summary>
    public string? TargetDirectory => _settings.TargetDirectory;

    /// <summary>The target directory, or the text that says that the DNG files are written beside the X3F files.</summary>
    public string TargetDirectoryText => _settings.TargetDirectory ?? Texts.Get("Option_TargetDirectoryNone");

    /// <summary>The tooltip of the control that chooses the target directory: what it does and the complete path, which the control may cut off.</summary>
    public string TargetDirectoryHint => TargetDirectory is { } directory
        ? string.Join(Environment.NewLine, Texts.Get("Dialog_ChooseTargetDirectory"), directory)
        : Texts.Get("Dialog_ChooseTargetDirectory");

    public RelayCommand ChooseTargetDirectoryCommand { get; }

    public RelayCommand RemoveTargetDirectoryCommand { get; }

    /// <summary>Sets all options except the target directory to the values of a fresh installation (SRS-UI-053).</summary>
    public RelayCommand ResetOptionsCommand { get; }

    /// <summary>Opens the target directory in the Explorer (SRS-UI-036), also during a run.</summary>
    public RelayCommand OpenTargetDirectoryCommand { get; }

    /// <summary>The rules for an existing target file with their texts.</summary>
    public IReadOnlyList<OptionChoice<ExistingTargetFileRule>> ExistingTargetFileChoices { get; }

    public ExistingTargetFileRule ExistingTargetFile
    {
        get => _settings.ExistingTargetFile;
        set => ChangeSettings(settings => settings with { ExistingTargetFile = value });
    }

    public bool IncludeSubdirectories
    {
        get => _settings.IncludeSubdirectories;
        set => ChangeSettings(settings => settings with { IncludeSubdirectories = value });
    }

    public bool ColorNoiseReduction
    {
        get => _settings.Conversion.ColorNoiseReduction;
        set
        {
            if (ChangeSettings(settings => settings with { Conversion = settings.Conversion with { ColorNoiseReduction = value } }))
            {
                OnPropertyChanged(nameof(CanEditLuminanceNoiseReduction));
            }
        }
    }

    public bool LuminanceNoiseReduction
    {
        get => _settings.Conversion.LuminanceNoiseReduction;
        set => ChangeSettings(settings => settings with { Conversion = settings.Conversion with { LuminanceNoiseReduction = value } });
    }

    /// <summary>
    /// Whether the option for the luminance noise reduction can be changed:
    /// only while the colour noise reduction, of which it is a part, is on
    /// (SRS-UI-025). It keeps its value.
    /// </summary>
    public bool CanEditLuminanceNoiseReduction => ColorNoiseReduction;

    public bool DarkToneDesaturation
    {
        get => _settings.Conversion.DarkToneDesaturation;
        set => ChangeSettings(settings => settings with { Conversion = settings.Conversion with { DarkToneDesaturation = value } });
    }

    public bool HighlightDesaturation
    {
        get => _settings.Conversion.HighlightDesaturation;
        set => ChangeSettings(settings => settings with { Conversion = settings.Conversion with { HighlightDesaturation = value } });
    }

    public bool AdditionalBorderCorrection
    {
        get => _settings.Conversion.AdditionalBorderCorrection;
        set => ChangeSettings(settings => settings with { Conversion = settings.Conversion with { AdditionalBorderCorrection = value } });
    }

    public bool ColorModeMatrix
    {
        get => _settings.Conversion.ColorModeMatrix;
        set => ChangeSettings(settings => settings with { Conversion = settings.Conversion with { ColorModeMatrix = value } });
    }

    public bool BlueToneAdjustment
    {
        get => _settings.Conversion.BlueToneAdjustment;
        set => ChangeSettings(settings => settings with { Conversion = settings.Conversion with { BlueToneAdjustment = value } });
    }

    // ---- Language (SRS-UI-017) and help (SRS-UI-021) ----

    /// <summary>The languages with their names.</summary>
    public IReadOnlyList<OptionChoice<UiLanguage>> LanguageChoices { get; }

    /// <summary>
    /// The chosen language. A change is stored and takes effect at the next
    /// start; the texts stay as they are, and the user is told so.
    /// </summary>
    public UiLanguage Language
    {
        get => _language;
        set
        {
            if (_language == value)
            {
                return;
            }

            _language = value;
            ChangeSettings(settings => settings with { Language = value });
            OnPropertyChanged(nameof(LanguageName));
            _dispatch(() => _dialogs.ShowMessage(Texts.Get("Message_LanguageChanged")));
        }
    }

    /// <summary>The name of the chosen language.</summary>
    public string LanguageName => LanguageChoices.First(choice => choice.Value == _language).Text;

    public RelayCommand HelpCommand { get; }

    // ---- Size and place of the window (SRS-SET-008) ----

    /// <summary>Where the main window was when it was last closed; <see langword="null"/> when that is not known.</summary>
    public WindowPlacement? WindowPlacement => _settings.Window;

    /// <summary>
    /// Stores size and place of the closing window. A failure is not worth a
    /// message here: the application ends, and nothing of the work is lost.
    /// </summary>
    public void StoreWindowPlacement(WindowPlacement placement)
    {
        if (_settings.Window == placement)
        {
            return;
        }

        _settings = _settings with { Window = placement };
        try
        {
            _settingsStore.Save(settings => (_unsavedChange?.Invoke(settings) ?? settings) with { Window = placement }, _settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
        }
    }

    // ---- Run (SRS-UI-005, SRS-UI-012 to SRS-UI-014) ----

    /// <summary>Whether a run is in progress.</summary>
    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                OnPropertyChanged(nameof(CanChangeFileList));
                OnPropertyChanged(nameof(CanEditOptions));
                RefreshCommands();
            }
        }
    }

    public RelayCommand StartCommand { get; }

    /// <summary>Starts a run with the selected files (SRS-UI-033).</summary>
    public RelayCommand StartSelectedCommand { get; }

    /// <summary>Starts a run with the failed and the cancelled files (SRS-UI-034).</summary>
    public RelayCommand RetryCommand { get; }

    public RelayCommand CancelCommand { get; }

    /// <summary>The progress of the current or last run, from 0 to 1 (SRS-JOB-022).</summary>
    public double Progress
    {
        get => _progress;
        private set
        {
            SetProperty(ref _progress, value);
        }
    }

    /// <summary>The files of the run that have their result and all files of the run, for example "4 of 14 done" (SRS-UI-012).</summary>
    public string ProgressText =>
        string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_RunProgress"), _completedCount, _runFileCount);

    /// <summary>The estimated remaining time of the run as text; empty without an estimate (SRS-UI-051).</summary>
    public string RemainingTimeText => _remainingTime?.Text ?? string.Empty;

    /// <summary>Whether the counts of the last run are shown: from its end to the start of the next run (SRS-UI-005).</summary>
    public bool HasCounts
    {
        get => _hasCounts;
        private set => SetProperty(ref _hasCounts, value);
    }

    public int ConvertedCount
    {
        get => _convertedCount;
        private set => SetProperty(ref _convertedCount, value);
    }

    public int SkippedCount
    {
        get => _skippedCount;
        private set => SetProperty(ref _skippedCount, value);
    }

    public int CancelledCount
    {
        get => _cancelledCount;
        private set => SetProperty(ref _cancelledCount, value);
    }

    public int FailedCount
    {
        get => _failedCount;
        private set => SetProperty(ref _failedCount, value);
    }

    /// <summary>
    /// Executes a run with all files of the file list (SRS-JOB-013). The
    /// returned task ends when the run has ended; the state of the window is
    /// updated through the dispatcher.
    /// </summary>
    public Task StartAsync() => CanStart ? Run([.. Files]) : Task.CompletedTask;

    /// <summary>The same with the selected files (SRS-UI-033), in the order of the file list and not of their selection.</summary>
    public Task StartSelectedAsync() => CanStartSelected ? Run([.. Files.Where(_selectedFiles.Contains)]) : Task.CompletedTask;

    /// <summary>The same with the files that failed or were cancelled (SRS-UI-034).</summary>
    public Task RetryAsync() => CanRetry ? Run([.. Files.Where(IsToRepeat)]) : Task.CompletedTask;

    private Task Run(FileItemViewModel[] items) => _run = RunAsync(items);

    // The files that do not belong to the run keep their results.
    private async Task RunAsync(FileItemViewModel[] items)
    {
        foreach (FileItemViewModel item in items)
        {
            item.Wait();
        }

        // Processors and free memory are read now (SRS-JOB-014), and the
        // options are those of this moment.
        AppSettings settings = _settings;
        int parallelConversions = ConversionConcurrency.Compute(
            _systemInformation.LogicalProcessors, _systemInformation.FreePhysicalMemory, MemoryDemandPerConversion);

        _cancellation = new CancellationTokenSource();
        CancellationToken cancellationToken = _cancellation.Token;
        HasCounts = false;
        _runFileCount = items.Length;
        _completedCount = 0;
        var remainingTime = _remainingTime = new RemainingTime(Clock, items.Length);
        Progress = 0;
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(RemainingTimeText));
        IsRunning = true;
        PreventSleep(true);

        var run = new ConversionRun(_converter);
        run.FileStarted += (_, index) => _dispatch(() => items[index].Begin());
        run.FileCompleted += (_, completed) => _dispatch(() =>
        {
            items[completed.Index].Result = completed.Result;
            _completedCount++;
            remainingTime.Complete(completed.Index);
            OnPropertyChanged(nameof(ProgressText));
            ShowDngFileCommand.RaiseCanExecuteChanged();
        });
        run.ProgressChanged += (_, progress) => _dispatch(() =>
        {
            Progress = progress;
            remainingTime.Update(progress);
            OnPropertyChanged(nameof(RemainingTimeText));
        });

        IReadOnlyList<ConversionResult>? results = null;
        string? error = null;
        try
        {
            // The target paths are fixed before the first conversion starts
            // (architecture 6.1). That looks for existing target files; a
            // cancelled run does not wait for the answer of the drive.
            RunPlan plan = await BackgroundReading.RunAsync(
                () => RunPlan.Create([.. items.Select(item => item.Entry)], settings.TargetDirectory, settings.ExistingTargetFile, path =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return FileExists(path);
                }),
                cancellationToken).WaitAsync(cancellationToken).ConfigureAwait(false);
            bool[] isSkipped = [.. plan.Files.Select(file => file.IsSkipped)];
            _dispatch(() => remainingTime.Start(isSkipped));
            results = await run.ExecuteAsync(plan, settings.Conversion, parallelConversions, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancelled before the first conversion.
            results = [.. items.Select(_ => ConversionResult.Cancelled())];
        }
        catch (Exception ex)
        {
            // Not expected: the run gives every file a result. The window
            // must not stay locked all the same.
            error = ex.Message;
        }

        _dispatch(() => EndRun(items, results, error));
    }

    /// <summary>
    /// Asks whether the window may close (SRS-UI-014): without a run at once;
    /// during a run only after the user has confirmed, and then not before
    /// the run has been cancelled and has ended - <see cref="CloseRequested"/>
    /// is raised then.
    /// </summary>
    /// <returns>Whether the window may close now.</returns>
    public bool RequestClose()
    {
        if (!_isRunning || _isSessionEnding)
        {
            return true;
        }

        if (!_closeAfterRun && _dialogs.Confirm(
            Texts.Get("Message_ConfirmCloseTitle"), Texts.Get("Message_ConfirmClose"),
            Texts.Get("Message_ConfirmCloseAccept"), Texts.Get("Message_ConfirmCloseDecline")))
        {
            // The run may have ended while the question was open.
            if (!_isRunning)
            {
                return true;
            }

            _closeAfterRun = true;
            Cancel();
        }

        return false;
    }

    /// <summary>
    /// Windows signs the user out or shuts down (SRS-UI-044): a run is
    /// cancelled without a question, and the window may close afterwards. The
    /// method waits until the conversions have deleted their temporary files,
    /// but not longer than <paramref name="timeout"/>, since Windows does not
    /// wait for long either.
    /// </summary>
    /// <returns>Whether no run is going on any more.</returns>
    public bool EndSession(TimeSpan timeout)
    {
        _isSessionEnding = true;
        if (!_isRunning)
        {
            return true;
        }

        _cancellation?.Cancel();
        RefreshCommands();
        return _run.Wait(timeout);
    }

    private bool CanStart => CanStartRun && Files.Count > 0;

    private bool CanStartSelected => CanStartRun && _selectedFiles.Count > 0;

    private bool CanStartRun => !_isRunning && !IsAddingFiles;

    private bool CanRetry => CanStartRun && Files.Any(IsToRepeat);

    private static bool IsToRepeat(FileItemViewModel file) => file.Result?.Status is ResultStatus.Failed or ResultStatus.Cancelled;

    private void AddFiles()
    {
        StartAdding(_dialogs.ChooseFiles(Texts.Get("Dialog_AddFiles"), Texts.Get("Dialog_FileFilter")), _ => false, _ => true);
    }

    private void AddFolder()
    {
        if (_dialogs.ChooseDirectory(Texts.Get("Dialog_AddFolder")) is { } directory)
        {
            StartAdding([directory], _ => true, _ => true);
        }
    }

    /// <summary>
    /// Adds files and directories. They are looked at on a thread of their
    /// own; what is found is added path by path (SRS-UI-041).
    /// </summary>
    /// <param name="paths">The files and directories.</param>
    /// <param name="isDirectory">Whether a path is a directory.</param>
    /// <param name="isFile">
    /// Whether a path that is no directory is a file. When it is neither, for
    /// example a directory on a drive that does not answer, the user is told
    /// (SRS-UI-043).
    /// </param>
    private void StartAdding(IReadOnlyList<string> paths, Func<string, bool> isDirectory, Func<string, bool> isFile)
    {
        if (paths.Count == 0)
        {
            return;
        }

        bool includeSubdirectories = _settings.IncludeSubdirectories;
        _additionCancellation ??= new CancellationTokenSource();
        CancellationToken cancellationToken = _additionCancellation.Token;
        _pendingAdditions++;
        OnAdditionsChanged();
        _ = BackgroundReading.RunAsync(
            () =>
            {
                var failures = new List<(string Path, string? WindowsMessage)>();
                foreach (string path in paths)
                {
                    IReadOnlyList<FileListEntry> found = [];
                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (isDirectory(path))
                        {
                            found = FileList.FindFiles(path, includeSubdirectories, cancellationToken);
                        }
                        else if (isFile(path))
                        {
                            found = [FileList.CreateEntry(path)];
                        }
                        else
                        {
                            failures.Add((path, null));
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        return false;
                    }
                    catch (Exception ex)
                    {
                        // Nothing is added from it; the user is told why. No
                        // exception may leave the additions pending.
                        failures.Add((path, ex.Message));
                    }

                    Pass(() => AddItems(_fileList.Add(found)));
                }

                Pass(() =>
                {
                    _pendingAdditions--;
                    OnAdditionsChanged();
                    if (failures.Count > 0)
                    {
                        ShowMessage(FormatAdditionFailures(failures));
                    }
                });
                return true;
            },
            cancellationToken);

        // Nothing arrives any more after the adding has been ended.
        void Pass(Action action) => _dispatch(() =>
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                action();
            }
        });
    }

    /// <summary>
    /// One message for everything of an addition that could not be added
    /// (SRS-UI-023, SRS-UI-043): the reason for a single path; for several
    /// the first ones, each with its reason, and the number of the others.
    /// </summary>
    private static string FormatAdditionFailures(IReadOnlyList<(string Path, string? WindowsMessage)> failures)
    {
        if (failures is [var (path, windowsMessage)])
        {
            return windowsMessage is null
                ? FormatMessage("Message_PathNotFound", path)
                : WithWindowsMessage(FormatMessage("Message_FolderNotReadable", path), windowsMessage);
        }

        var culture = Texts.CultureOf(Texts.Language);
        var lines = new List<string> { string.Format(culture, Texts.Get("Message_PathsNotAdded"), failures.Count), string.Empty };
        lines.AddRange(failures.Take(MaxFailuresShown).Select(failure =>
            WithWindowsMessage(failure.Path, failure.WindowsMessage ?? Texts.Get("Reason_PathNotFound"))));
        if (failures.Count > MaxFailuresShown)
        {
            lines.Add(string.Format(culture, Texts.Get("Format_AndMore"), failures.Count - MaxFailuresShown));
        }

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Ends the adding of files (SRS-UI-042). The files that are in the list
    /// stay; what is still found does not arrive.
    /// </summary>
    private void StopAdding()
    {
        // Not disposed: the work that it ends may still use the token.
        _additionCancellation?.Cancel();
        _additionCancellation = null;
        _pendingAdditions = 0;
        OnAdditionsChanged();
    }

    private void OnAdditionsChanged()
    {
        OnPropertyChanged(nameof(IsAddingFiles));
        OnPropertyChanged(nameof(IsWaiting));
        RefreshCommands();
    }

    private void AddItems(IReadOnlyList<FileListEntry> entries)
    {
        foreach (FileListEntry entry in entries)
        {
            Files.Add(new FileItemViewModel(entry));
        }

        RefreshCommands();
    }

    private void RemoveSelected()
    {
        FileItemViewModel[] selected = [.. _selectedFiles];
        _fileList.Remove(selected.Select(item => item.Entry));

        // The list reports a changed selection when its files go; without the
        // flag a file could be read just before it goes as well.
        _isRemovingFiles = true;
        try
        {
            _files.RemoveAll(selected);
        }
        finally
        {
            _isRemovingFiles = false;
        }

        SetSelectedFiles([]);
    }

    private void ClearList()
    {
        if (IsAddingFiles)
        {
            StopAdding();
        }

        _fileList.Clear();
        Files.Clear();
        SetSelectedFiles([]);
    }

    /// <summary>
    /// Reads shot data, preview and histogram of a file in the background and ends the
    /// work for the file shown before. When the file stays the same - more
    /// files were added to the selection - nothing happens.
    /// </summary>
    private void ShowFile(FileItemViewModel? file)
    {
        // Not disposed: the work that it ends may still use the token.
        _fileCancellation?.Cancel();
        _fileCancellation = null;
        _shownFile = file;
        OnPropertyChanged(nameof(ShownFile));
        OnPropertyChanged(nameof(IsFileShown));
        OnPropertyChanged(nameof(IsHistogramPending));
        ShotData = null;
        IsShotDataUnreadable = false;
        Preview = null;
        IsPreviewUnavailable = false;
        Histogram = null;
        IsHistogramUnavailable = false;
        if (file is null)
        {
            return;
        }

        _fileCancellation = new CancellationTokenSource();
        CancellationToken cancellationToken = _fileCancellation.Token;
        string path = file.Entry.SourcePath;

        // The shot data do not wait for the pictures (SRS-UI-030). They have the
        // same delay, so that going quickly through the list does not leave a
        // waiting thread for each file when the drive does not answer.
        BackgroundReading.Start(() => _shotDataReader.Read(path), PictureDelay, _dispatch, properties =>
        {
            ShotData = properties is null ? null : ShotDataDisplay.From(properties);
            IsShotDataUnreadable = properties is null;
        }, cancellationToken);
        BackgroundReading.Start(() => _pictureReader.ReadPreview(path, cancellationToken), PictureDelay, _dispatch, preview =>
        {
            Preview = preview;
            IsPreviewUnavailable = preview is null;
        }, cancellationToken);
        BackgroundReading.Start(() => _pictureReader.ComputeHistogram(path, cancellationToken), PictureDelay, _dispatch, histogram =>
        {
            Histogram = histogram;
            IsHistogramUnavailable = histogram is null;
        }, cancellationToken);
    }

    /// <summary>The share as a percentage with two decimals; a share above 0 never appears as 0 (SRS-UI-028).</summary>
    private static string FormatSaturatedShare(double share)
    {
        const double SmallestShown = 0.0001;
        var culture = Texts.CultureOf(Texts.Language);
        string text = share is > 0 and < SmallestShown / 2
            ? string.Format(culture, Texts.Get("Format_LessThan"), SmallestShown.ToString("P2", culture))
            : share.ToString("P2", culture);
        return string.Format(culture, Texts.Get("Format_SaturatedShare"), text);
    }

    private void ChooseTargetDirectory()
    {
        if (_dialogs.ChooseDirectory(Texts.Get("Dialog_ChooseTargetDirectory")) is { } directory)
        {
            SetTargetDirectory(directory);
        }
    }

    private void RemoveTargetDirectory() => SetTargetDirectory(null);

    private void SetTargetDirectory(string? directory)
    {
        if (ChangeSettings(settings => settings with { TargetDirectory = directory }, nameof(TargetDirectory)))
        {
            OnPropertyChanged(nameof(TargetDirectoryText));
            OnPropertyChanged(nameof(TargetDirectoryHint));
            RefreshCommands();
        }
    }

    private static AppSettings ResetOptions(AppSettings settings)
    {
        var fresh = new AppSettings();
        return settings with
        {
            ExistingTargetFile = fresh.ExistingTargetFile,
            IncludeSubdirectories = fresh.IncludeSubdirectories,
            Conversion = fresh.Conversion,
        };
    }

    /// <summary>
    /// Changes the settings and stores the change (SRS-SET-004). Only the
    /// change is stored, not all settings of this window: another window of
    /// the application may have stored others since the start.
    /// </summary>
    /// <param name="change">Gives the changed settings.</param>
    /// <param name="propertyName">The property that shows the setting; <see langword="null"/> for all properties.</param>
    /// <returns>Whether the settings have changed.</returns>
    private bool ChangeSettings(Func<AppSettings, AppSettings> change, [CallerMemberName] string? propertyName = null)
    {
        AppSettings changed = change(_settings);
        if (changed == _settings)
        {
            return false;
        }

        _settings = changed;
        OnPropertyChanged(propertyName);
        ResetOptionsCommand.RaiseCanExecuteChanged();
        Func<AppSettings, AppSettings> unsaved = _unsavedChange is { } earlier ? settings => change(earlier(settings)) : change;
        try
        {
            _settingsStore.Save(unsaved, _settings);
            _settingsFailure = null;
            _unsavedChange = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            // The change stays in effect. The user is told once per cause,
            // not again at every later change while the failure persists.
            _unsavedChange = unsaved;
            if (ex.Message != _settingsFailure)
            {
                _settingsFailure = ex.Message;
                ShowMessage(WithWindowsMessage(Texts.Get("Message_SettingsNotSaved"), ex.Message));
            }
        }

        return true;
    }

    private void ShowDngFile()
    {
        if (_shownFile?.DngFile is not { } file)
        {
            return;
        }

        OpenExplorer(file, () =>
        {
            // Moved or deleted since the run: at least its directory.
            return !FileExists(file) ? OpenDirectory(Path.GetDirectoryName(file) ?? file)
                : _explorer.ShowFile(file) ? null
                : ("Message_ExplorerNotOpened", file);
        });
    }

    private void OpenTargetDirectory()
    {
        if (TargetDirectory is { } directory)
        {
            OpenExplorer(directory, () => OpenDirectory(directory));
        }
    }

    // A directory that does not exist is not created (SRS-UI-036).
    private (string Key, string Path)? OpenDirectory(string directory) =>
        !DirectoryExists(directory) ? ("Message_FolderMissing", directory)
        : _explorer.OpenDirectory(directory) ? null
        : ("Message_ExplorerNotOpened", directory);

    /// <summary>
    /// Opens the Explorer on a thread of its own. Every access to a drive in
    /// the network can wait for many seconds when the drive does not answer;
    /// the main window stays usable meanwhile (SRS-UI-041).
    /// </summary>
    /// <param name="path">The path the user asked for. While it is being opened, asking again has no effect.</param>
    /// <param name="open">Opens it; returns the message for the user, if any, and the path that it names.</param>
    private void OpenExplorer(string path, Func<(string Key, string Path)?> open)
    {
        if (!_openingPaths.Add(path))
        {
            return;
        }

        OnPropertyChanged(nameof(IsOpeningExplorer));
        OnPropertyChanged(nameof(IsWaiting));
        var thread = new Thread(() =>
        {
            (string Key, string Path)? message;
            try
            {
                message = open();
            }
            catch (Exception)
            {
                // It must not end the application from this thread.
                message = ("Message_ExplorerNotOpened", path);
            }

            _dispatch(() =>
            {
                _openingPaths.Remove(path);
                OnPropertyChanged(nameof(IsOpeningExplorer));
                OnPropertyChanged(nameof(IsWaiting));
                if (message is var (key, named))
                {
                    _dialogs.ShowMessage(FormatMessage(key, named));
                }
            });
        })
        {
            // The end of the application does not wait for the drive.
            IsBackground = true,
            Name = "Explorer",
        };

        // The functions of the Windows shell need such a thread.
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    private static string FormatMessage(string key, string path) => string.Format(Texts.CultureOf(Texts.Language), Texts.Get(key), path);

    private void OpenHelp()
    {
        UiLanguage language = Texts.Language;
        if (!_help.Open(language))
        {
            ShowMessage(string.Format(Texts.CultureOf(language), Texts.Get("Message_HelpNotOpened"), _help.GetStartPage(language)));
        }
    }

    /// <summary>Shows a message after the current action has returned.</summary>
    private void ShowMessage(string message) => _dispatch(() => _dialogs.ShowMessage(message));

    /// <summary>A text followed by the message of Windows, in the form of a cause with its message.</summary>
    private static string WithWindowsMessage(string text, string windowsMessage) =>
        string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_CauseWithMessage"), text, windowsMessage.Trim());

    /// <summary>Cancels the run, or ends the adding of files; the two never go on at the same time.</summary>
    private void Cancel()
    {
        if (IsAddingFiles)
        {
            StopAdding();
            return;
        }

        _cancellation?.Cancel();
        RefreshCommands();
    }

    private void EndRun(FileItemViewModel[] items, IReadOnlyList<ConversionResult>? results, string? error)
    {
        for (int i = 0; i < items.Length; i++)
        {
            items[i].Result = results?[i] ?? items[i].Result ?? ConversionResult.Failed(CauseCode.UnexpectedError, error);
        }

        ConvertedCount = items.Count(item => item.Result!.Status == ResultStatus.Converted);
        SkippedCount = items.Count(item => item.Result!.Status == ResultStatus.Skipped);
        CancelledCount = items.Count(item => item.Result!.Status == ResultStatus.Cancelled);
        FailedCount = items.Count(item => item.Result!.Status == ResultStatus.Failed);
        HasCounts = true;

        _cancellation?.Dispose();
        _cancellation = null;
        _remainingTime = null;
        OnPropertyChanged(nameof(RemainingTimeText));
        IsRunning = false;
        PreventSleep(false);

        if (_closeAfterRun)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            RunEnded?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RefreshCommands()
    {
        foreach (RelayCommand command in _commands)
        {
            command.RaiseCanExecuteChanged();
        }
    }
}
