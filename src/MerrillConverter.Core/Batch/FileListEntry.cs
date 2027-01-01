namespace MerrillConverter.Core.Batch;

/// <summary>
/// A file of the file list and the way it was added (SRS-JOB-001,
/// SRS-JOB-003): individually, or with a directory, which decides its target
/// path (SRS-JOB-005, SRS-JOB-006).
/// </summary>
/// <param name="SourcePath">The full path of the X3F file.</param>
/// <param name="AddedDirectory">
/// The full path of the directory with which the file was added, without a
/// directory separator at its end unless it is the root of a drive;
/// <see langword="null"/> for a file that was added individually.
/// </param>
public sealed record FileListEntry(string SourcePath, string? AddedDirectory);
