namespace MerrillConverter.Core.Conversion;

/// <summary>
/// Where a DNG file is written and what happens when a file exists there at the
/// moment it is complete (SRS-JOB-010). The rule for an existing target file is
/// applied before the run starts (<c>RunPlan</c>); a file that appears after
/// that, or that a drive in the network did not report, is treated here.
/// </summary>
/// <param name="Path">The full path of the DNG file.</param>
/// <param name="ReplacesExisting">Whether an existing file is replaced (rule "overwrite").</param>
/// <param name="OtherPaths">
/// The paths to try one after the other when a file exists at
/// <paramref name="Path"/> (rule "rename"); <see langword="null"/> when no other
/// path is tried and the file is skipped then (rule "skip"). Not used when an
/// existing file is replaced.
/// </param>
public sealed record TargetFile(string Path, bool ReplacesExisting = true, IEnumerable<string>? OtherPaths = null);
