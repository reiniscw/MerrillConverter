namespace MerrillConverter.App.Services;

/// <summary>
/// The values of the computer from which the number of conversions at the
/// same time is computed (SRS-JOB-014). A test replaces them with a stand-in.
/// </summary>
public interface ISystemInformation
{
    /// <summary>The number of logical processors.</summary>
    int LogicalProcessors { get; }

    /// <summary>The free physical memory at this moment, in bytes.</summary>
    long FreePhysicalMemory { get; }
}
