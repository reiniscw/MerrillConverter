namespace MerrillConverter.Core.Batch;

/// <summary>What a run does when the target file exists (SRS-JOB-010).</summary>
/// <remarks>The settings file of the application stores the names of the values.</remarks>
public enum ExistingTargetFileRule
{
    /// <summary>The file is skipped; its result is "skipped".</summary>
    Skip,

    /// <summary>The target file is overwritten.</summary>
    Overwrite,

    /// <summary>
    /// The DNG file is written as <c>&lt;name&gt; (&lt;n&gt;).dng</c>, with the
    /// smallest whole number <c>n</c> from 1 upwards for which no file exists.
    /// </summary>
    Rename,
}
