namespace MerrillConverter.Core.Batch;

/// <summary>
/// The number of conversions at the same time (SRS-JOB-014, OP-117).
/// </summary>
/// <remarks>
/// The application reads the number of logical processors and the free
/// physical memory at the start of the run and passes them in, so that a test
/// can set them. The memory demand of one conversion is measured during the
/// implementation (WP-5.5) and recorded in the design documentation.
/// </remarks>
public static class ConversionConcurrency
{
    /// <summary>
    /// At most the number of logical processors, at most the number of
    /// conversions whose memory demand fits into the free physical memory, at
    /// least 1.
    /// </summary>
    /// <param name="logicalProcessors">The number of logical processors of the computer.</param>
    /// <param name="freePhysicalMemory">The free physical memory at the start of the run, in bytes.</param>
    /// <param name="memoryDemandPerConversion">The memory demand of one conversion, in bytes.</param>
    public static int Compute(int logicalProcessors, long freePhysicalMemory, long memoryDemandPerConversion)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(logicalProcessors);
        ArgumentOutOfRangeException.ThrowIfNegative(freePhysicalMemory);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(memoryDemandPerConversion);

        long fitIntoMemory = freePhysicalMemory / memoryDemandPerConversion;
        return (int)Math.Max(1, Math.Min(logicalProcessors, fitIntoMemory));
    }
}
