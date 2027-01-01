using System.IO;
using MerrillConverter.App.Resources;
using MerrillConverter.Core;
using MerrillConverter.Core.Batch;

namespace MerrillConverter.App.ViewModel;

/// <summary>
/// A file of the file list: its name, its directory and, during and after a
/// run, its state or its result with cause and notes, for a skipped file also
/// the directory of the existing target file (SRS-UI-004, SRS-UI-045).
/// </summary>
public sealed class FileItemViewModel : ObservableObject
{
    private ConversionResult? _result;

    /// <summary>The state while the file has no result.</summary>
    private FileState _openState;

    public FileItemViewModel(FileListEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Entry = entry;
    }

    /// <summary>The file and the way it was added.</summary>
    public FileListEntry Entry { get; }

    /// <summary>The name of the file.</summary>
    public string Name => Path.GetFileName(Entry.SourcePath);

    /// <summary>The directory of the file.</summary>
    public string Directory => Path.GetDirectoryName(Entry.SourcePath) ?? string.Empty;

    /// <summary>The result of the last run; <see langword="null"/> before the file has one.</summary>
    public ConversionResult? Result
    {
        get => _result;
        set
        {
            _openState = FileState.None;
            SetProperty(ref _result, value);
            OnStateChanged();
        }
    }

    /// <summary>What the symbol in the file list shows (SRS-UI-045).</summary>
    public FileState State => _result?.Status switch
    {
        null => _openState,
        ResultStatus.Converted => FileState.Converted,
        ResultStatus.Skipped => FileState.Skipped,
        ResultStatus.Cancelled => FileState.Cancelled,
        _ => FileState.Failed,
    };

    /// <summary>The file belongs to a run that begins: its result goes, and it waits.</summary>
    public void Wait()
    {
        Result = null;
        _openState = FileState.Waiting;
        OnStateChanged();
    }

    /// <summary>The conversion of the file begins.</summary>
    public void Begin()
    {
        if (_openState == FileState.Waiting)
        {
            _openState = FileState.Converting;
            OnStateChanged();
        }
    }

    /// <summary>
    /// The complete result as text: the result, followed for "failed" by the
    /// cause, for "converted" by the notes, if there are any, and for
    /// "skipped" by the directory of the existing target file (SRS-JOB-018 to
    /// SRS-JOB-020, SRS-UI-004). Before the file has a result, its state in a
    /// run; empty without a run. The file list shows it as tooltip.
    /// </summary>
    public string ResultText => _result is not null ? Format(_result) : _openState switch
    {
        FileState.Waiting => Texts.Get("State_Waiting"),
        FileState.Converting => Texts.Get("State_Converting"),
        _ => string.Empty,
    };

    /// <summary>
    /// The result in the file list: <see cref="ResultText"/>, for "skipped"
    /// with the directory of the existing target file shortened to its last two
    /// names, because the column is narrow and the end of the path tells the
    /// directories apart.
    /// </summary>
    public string ResultSummary =>
        _result?.ExistingFile is { } file
            ? string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_SkippedInList"), Shorten(DirectoryOf(file)))
            : ResultText;

    /// <summary>The row as a screen reader reads it: the name and, if there is one, the state or the result (SRS-UI-055).</summary>
    public string AccessibleName => ResultText.Length == 0
        ? Name
        : string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_ResultWithDetails"), Name, ResultText);

    /// <summary>
    /// The DNG file of this file: for "converted" the one that was written,
    /// for "skipped" the existing one (SRS-UI-035). <see langword="null"/>
    /// for the other results and before the file has a result.
    /// </summary>
    public string? DngFile => _result?.WrittenFile ?? _result?.ExistingFile;

    /// <summary>The name, for everything that asks for a text of this object.</summary>
    public override string ToString() => Name;

    private void OnStateChanged()
    {
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(ResultText));
        OnPropertyChanged(nameof(ResultSummary));
        OnPropertyChanged(nameof(AccessibleName));
    }

    private static string DirectoryOf(string path) => Path.GetDirectoryName(path) ?? path;

    private static string Shorten(string directory)
    {
        string root = Path.GetPathRoot(directory) ?? string.Empty;
        string[] names = directory[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        return names.Length <= 2 ? directory : Path.Combine("\u2026", names[^2], names[^1]);
    }

    private static string Format(ConversionResult result)
    {
        string status = Texts.ForStatus(result.Status);
        string details =
            result.Cause is { } cause ? Texts.ForCause(cause, result.CauseMessage)
            : result.ExistingFile is { } existingFile ? DirectoryOf(existingFile)
            : string.Join("; ", result.Notes.Select(Texts.ForNote));
        return details.Length == 0
            ? status
            : string.Format(Texts.CultureOf(Texts.Language), Texts.Get("Format_ResultWithDetails"), status, details);
    }
}
