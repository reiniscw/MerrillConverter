using System.IO.Enumeration;

namespace MerrillConverter.Core.Batch;

/// <summary>
/// The file list of a run (SRS-JOB-001 to SRS-JOB-003, SRS-UI-003): X3F files
/// added individually or with a directory, each file once, in the order in
/// which they were added.
/// </summary>
/// <remarks>
/// <para>
/// Paths are compared without regard to capitalisation, as Windows does. A
/// directory is searched when it is added; the option to include
/// subdirectories acts at this moment only (OP-94).
/// </para>
/// <para>
/// The list is not thread-safe; the application changes it on its user
/// interface thread and not during a run (SRS-UI-013). <see cref="FindFiles"/>
/// and <see cref="CreateEntry"/> do not use the list; the application calls
/// them on another thread, because a network drive can keep them waiting
/// (SRS-UI-041), and passes what they return to <see cref="Add(IEnumerable{FileListEntry})"/>.
/// </para>
/// </remarks>
public sealed class FileList
{
    /// <summary>The extension of the files that are taken, in any capitalisation (SRS-JOB-002).</summary>
    public const string X3fExtension = ".x3f";

    private readonly List<FileListEntry> _entries = [];
    private readonly HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The files in the order of the list.</summary>
    public IReadOnlyList<FileListEntry> Entries => _entries;

    /// <summary>
    /// Whether a path names an X3F file by its extension, in any
    /// capitalisation (SRS-JOB-002).
    /// </summary>
    public static bool IsX3fFile(string path) =>
        string.Equals(Path.GetExtension(path), X3fExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Adds files individually (SRS-JOB-001). Files without the extension
    /// <c>.x3f</c> are ignored (SRS-JOB-002); a file that is already listed
    /// keeps the way it was added first (SRS-JOB-003).
    /// </summary>
    /// <param name="paths">The paths of the files; relative paths count from the current directory.</param>
    /// <returns>The entries that were added, in their order.</returns>
    public IReadOnlyList<FileListEntry> AddFiles(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return Add(paths.Select(CreateEntry));
    }

    /// <summary>The entry of a file that is added individually (SRS-JOB-001).</summary>
    /// <param name="path">The path of the file; a relative path counts from the current directory.</param>
    public static FileListEntry CreateEntry(string path) => new(Path.GetFullPath(path), null);

    /// <summary>
    /// Adds files whose paths have been determined before. Files without the
    /// extension <c>.x3f</c> are ignored (SRS-JOB-002); a file that is already
    /// listed keeps the way it was added first (SRS-JOB-003).
    /// </summary>
    /// <returns>The entries that were added, in their order.</returns>
    public IReadOnlyList<FileListEntry> Add(IEnumerable<FileListEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var added = new List<FileListEntry>();
        foreach (FileListEntry entry in entries)
        {
            Add(entry, added);
        }

        return added;
    }

    /// <summary>
    /// Adds the X3F files of a directory (SRS-JOB-001): the files directly in
    /// it and, when <paramref name="includeSubdirectories"/> is set, the files
    /// of all its subdirectories. The directory is searched now. Files
    /// without the extension <c>.x3f</c> are ignored (SRS-JOB-002); a file
    /// that is already listed keeps the way it was added first (SRS-JOB-003).
    /// </summary>
    /// <remarks>
    /// The files found are added in the order of their paths. Subdirectories
    /// that cannot be accessed are passed over, and so are hidden files and
    /// directories and those of the system (the default of .NET), among them
    /// the recycle bin of a drive. The added directory itself must be
    /// readable; otherwise nothing is added and an exception is thrown.
    /// </remarks>
    /// <param name="directory">The path of the directory; a relative path counts from the current directory.</param>
    /// <param name="includeSubdirectories">The option to include subdirectories, as it is set at this moment.</param>
    /// <returns>The entries that were added, in their order.</returns>
    /// <exception cref="IOException">The directory does not exist or cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the directory is denied.</exception>
    public IReadOnlyList<FileListEntry> AddDirectory(string directory, bool includeSubdirectories) =>
        Add(FindFiles(directory, includeSubdirectories));

    /// <summary>Searches a directory as <see cref="AddDirectory"/> does, without adding the files that it finds.</summary>
    /// <param name="directory">The path of the directory; a relative path counts from the current directory.</param>
    /// <param name="includeSubdirectories">The option to include subdirectories, as it is set at this moment.</param>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <returns>The X3F files in the order of their paths.</returns>
    /// <exception cref="IOException">The directory does not exist or cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the directory is denied.</exception>
    /// <exception cref="OperationCanceledException">The search has been cancelled.</exception>
    public static IReadOnlyList<FileListEntry> FindFiles(string directory, bool includeSubdirectories, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        string addedDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));

        // IgnoreInaccessible below would also pass over the added directory
        // itself when its listing is denied; it is therefore opened once
        // without that option, which throws in that case.
        using (Directory.EnumerateFileSystemEntries(addedDirectory, "*", new EnumerationOptions { IgnoreInaccessible = false }).GetEnumerator())
        {
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubdirectories,
            IgnoreInaccessible = true,
        };

        // The pattern "*.x3f" of Windows also matches longer extensions; the
        // extension is therefore checked by IsX3fFile.
        var files = new List<string>();
        foreach (string file in EnumerateFiles(addedDirectory, options))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsX3fFile(file))
            {
                files.Add(file);
            }
        }

        files.Sort(StringComparer.OrdinalIgnoreCase);
        return [.. files.Select(file => new FileListEntry(file, addedDirectory))];
    }

    /// <summary>
    /// The files of a directory. Junctions and symbolic links to directories
    /// are not followed: one that leads to a directory above it would never
    /// end. Directories of a cloud storage are also reparse points, but have
    /// no link target; they are searched.
    /// </summary>
    private static FileSystemEnumerable<string> EnumerateFiles(string directory, EnumerationOptions options) =>
        new(directory, (ref FileSystemEntry entry) => entry.ToFullPath(), options)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory,
            ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                (entry.Attributes & FileAttributes.ReparsePoint) == 0 || !IsLink(entry.ToFullPath()),
        };

    private static bool IsLink(string directory)
    {
        try
        {
            return new DirectoryInfo(directory).LinkTarget is not null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A directory that cannot be opened cannot be searched either.
            return true;
        }
    }

    /// <summary>Removes files from the list (SRS-UI-003); entries that are not listed are ignored.</summary>
    public void Remove(IEnumerable<FileListEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FileListEntry entry in entries)
        {
            if (_paths.Remove(entry.SourcePath))
            {
                removed.Add(entry.SourcePath);
            }
        }

        if (removed.Count > 0)
        {
            _entries.RemoveAll(entry => removed.Contains(entry.SourcePath));
        }
    }

    /// <summary>Empties the list (SRS-UI-003).</summary>
    public void Clear()
    {
        _entries.Clear();
        _paths.Clear();
    }

    private void Add(FileListEntry entry, List<FileListEntry> added)
    {
        if (IsX3fFile(entry.SourcePath) && _paths.Add(entry.SourcePath))
        {
            _entries.Add(entry);
            added.Add(entry);
        }
    }
}
