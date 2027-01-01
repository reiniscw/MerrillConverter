using MerrillConverter.Core.Conversion;

namespace MerrillConverter.Core.Batch;

/// <summary>
/// The target paths of all files of a run and what happens with an existing
/// target file, fixed before the first conversion starts (section 6.1 of the
/// architecture documentation, SRS-JOB-004 to SRS-JOB-011).
/// </summary>
/// <remarks>
/// The files are planned in the order of the file list. A target path that
/// an earlier file of the run will write counts as existing for every later
/// file (SRS-JOB-011, OP-99), so that the outcome does not depend on which
/// conversion finishes first. The rule applies once more when a DNG file gets
/// its name (<see cref="GetTarget"/>).
/// </remarks>
public sealed class RunPlan
{
    /// <summary>The extension of the DNG files (SRS-JOB-009).</summary>
    public const string DngExtension = ".dng";

    private readonly ExistingTargetFileRule _rule;

    // The target path of each file before the rule was applied.
    private readonly string[] _paths;

    private RunPlan(PlannedFile[] files, ExistingTargetFileRule rule, string[] paths) => (Files, _rule, _paths) = (files, rule, paths);

    /// <summary>The planned files, in the order of the file list.</summary>
    public IReadOnlyList<PlannedFile> Files { get; }

    /// <summary>
    /// The target file of a planned file for its conversion. The rule stays in
    /// force until the DNG file gets its name: a file that did not exist when
    /// the run was planned, or that a drive in the network did not report, is
    /// replaced only with the rule "overwrite" (SRS-JOB-010).
    /// </summary>
    /// <param name="index">The index of the file in <see cref="Files"/>.</param>
    public TargetFile GetTarget(int index)
    {
        string path = _paths[index];
        return new TargetFile(
            Files[index].TargetPath,
            ReplacesExisting: _rule == ExistingTargetFileRule.Overwrite,
            OtherPaths: _rule == ExistingTargetFileRule.Rename ? GetNumberedPaths(path) : null);
    }

    /// <summary>Plans a run.</summary>
    /// <param name="files">The files of the file list, in its order.</param>
    /// <param name="targetDirectory">The target directory; <see langword="null"/> when none is set (SRS-JOB-004).</param>
    /// <param name="rule">The rule for an existing target file (SRS-JOB-010).</param>
    /// <param name="fileExists">
    /// Tells whether a file exists; <see cref="File.Exists(string)"/> when
    /// <see langword="null"/>. A test passes a stand-in.
    /// </param>
    public static RunPlan Create(
        IReadOnlyList<FileListEntry> files,
        string? targetDirectory,
        ExistingTargetFileRule rule,
        Func<string, bool>? fileExists = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        fileExists ??= File.Exists;

        // The target paths planned so far and the last file that writes each.
        var writtenBy = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        bool Exists(string path) => writtenBy.ContainsKey(path) || fileExists(path);

        var planned = new PlannedFile[files.Count];
        var paths = new string[files.Count];
        for (int i = 0; i < files.Count; i++)
        {
            string sourcePath = files[i].SourcePath;
            string targetPath = GetTargetPath(files[i], targetDirectory);
            paths[i] = targetPath;
            int? precedingFile = null;

            if (Exists(targetPath))
            {
                switch (rule)
                {
                    case ExistingTargetFileRule.Skip:
                        planned[i] = new PlannedFile(sourcePath, targetPath, IsSkipped: true, PrecedingFile: null);
                        continue;

                    case ExistingTargetFileRule.Overwrite:
                        // An earlier file of the run writes the same file: this
                        // one replaces it only after the earlier one has ended.
                        precedingFile = writtenBy.TryGetValue(targetPath, out int earlier) ? earlier : null;
                        break;

                    case ExistingTargetFileRule.Rename:
                        targetPath = GetNumberedPaths(targetPath).First(path => !Exists(path));
                        break;

                    default:
                        throw new ArgumentOutOfRangeException(nameof(rule), rule, "Unknown rule for an existing target file.");
                }
            }

            writtenBy[targetPath] = i;
            planned[i] = new PlannedFile(sourcePath, targetPath, IsSkipped: false, precedingFile);
        }

        return new RunPlan(planned, rule, paths);
    }

    /// <summary>
    /// The target path of a file before the rule for an existing target file
    /// applies (SRS-JOB-004 to SRS-JOB-007, SRS-JOB-009). It is computed from
    /// the paths alone, without the file system.
    /// </summary>
    /// <param name="entry">The file and the way it was added.</param>
    /// <param name="targetDirectory">The target directory; <see langword="null"/> when none is set.</param>
    public static string GetTargetPath(FileListEntry entry, string? targetDirectory)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string fileName = Path.ChangeExtension(Path.GetFileName(entry.SourcePath), DngExtension);

        if (targetDirectory is null)
        {
            // Beside the X3F file (SRS-JOB-004).
            return Path.Combine(Path.GetDirectoryName(entry.SourcePath) ?? string.Empty, fileName);
        }

        string target = Path.GetFullPath(targetDirectory);
        if (entry.AddedDirectory is null)
        {
            // Directly in the target directory (SRS-JOB-005).
            return Path.Combine(target, fileName);
        }

        // Name of the added directory, then the path relative to it
        // (SRS-JOB-006); the root of a drive has no name (SRS-JOB-007).
        string addedDirectory = Path.TrimEndingDirectorySeparator(entry.AddedDirectory);
        string directoryName = Path.GetFileName(addedDirectory);
        string relativeDirectory = Path.GetDirectoryName(Path.GetRelativePath(addedDirectory, entry.SourcePath)) ?? string.Empty;
        return Path.Combine(target, directoryName, relativeDirectory, fileName);
    }

    // "<name> (<n>).dng" with n from 1 upwards; the first of them for which no
    // file exists is the one to be used (SRS-JOB-010).
    private static IEnumerable<string> GetNumberedPaths(string targetPath)
    {
        string directory = Path.GetDirectoryName(targetPath) ?? string.Empty;
        string name = Path.GetFileNameWithoutExtension(targetPath);
        string extension = Path.GetExtension(targetPath);
        for (int n = 1; ; n++)
        {
            yield return Path.Combine(directory, $"{name} ({n}){extension}");
        }
    }
}

/// <summary>A file of a planned run (<see cref="RunPlan"/>).</summary>
/// <param name="SourcePath">The full path of the X3F file.</param>
/// <param name="TargetPath">
/// The path of the DNG file after the rule for an existing target file has
/// been applied; for a skipped file the path of the existing file.
/// </param>
/// <param name="IsSkipped">
/// The target file exists and the rule is "skip": the file gets the result
/// "skipped" without being read (section 6.1 of the architecture
/// documentation).
/// </param>
/// <param name="PrecedingFile">
/// With the rule "overwrite": the index of the earlier file of the run that
/// writes the same target file. This file is converted only after that one
/// has its result, so that the later file in the file list replaces the
/// earlier one in every execution (SRS-JOB-011). <see langword="null"/>
/// otherwise.
/// </param>
public sealed record PlannedFile(string SourcePath, string TargetPath, bool IsSkipped, int? PrecedingFile);
