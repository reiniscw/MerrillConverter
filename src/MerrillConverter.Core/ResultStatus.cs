namespace MerrillConverter.Core;

/// <summary>The result of a file in a run (SRS-JOB-018).</summary>
public enum ResultStatus
{
    /// <summary>The DNG file was written.</summary>
    Converted,

    /// <summary>The target file exists and the rule for existing target files is "skip".</summary>
    Skipped,

    /// <summary>The run was cancelled before the file was started or while it was converted.</summary>
    Cancelled,

    /// <summary>The file could not be converted; the result carries the cause.</summary>
    Failed,
}
