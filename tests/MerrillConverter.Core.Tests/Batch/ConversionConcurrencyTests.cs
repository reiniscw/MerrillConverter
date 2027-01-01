using MerrillConverter.Core.Batch;
using Xunit;

namespace MerrillConverter.Core.Tests.Batch;

/// <summary>The number of conversions at the same time (WP-5.5; SRS-JOB-014).</summary>
public class ConversionConcurrencyTests
{
    private const long MB = 1024 * 1024;
    private const long GB = 1024 * MB;

    // TC-U-75: the smaller of both limits, at least 1; among the combinations
    // free memory below the demand of one conversion.
    [Theory]
    [InlineData(1, 16 * GB, 500 * MB, 1)]
    [InlineData(4, 16 * GB, 500 * MB, 4)]
    [InlineData(16, 16 * GB, 500 * MB, 16)]
    [InlineData(16, 4 * GB, 500 * MB, 8)]
    [InlineData(16, 4 * GB, 1 * GB, 4)]
    [InlineData(4, 3 * GB, 1 * GB, 3)]
    [InlineData(4, 3 * GB - 1, 1 * GB, 2)]
    [InlineData(16, 2 * GB + 1, 1 * GB, 2)]
    [InlineData(1, 300 * MB, 500 * MB, 1)]
    [InlineData(4, 300 * MB, 500 * MB, 1)]
    [InlineData(16, 300 * MB, 500 * MB, 1)]
    [InlineData(16, 0L, 500 * MB, 1)]
    [InlineData(0, 16 * GB, 500 * MB, 1)]
    [InlineData(16, long.MaxValue, 1L, 16)]
    public void TC_U_75_SmallerOfBothLimits_AtLeastOne(int processors, long freeMemory, long demand, int expected)
    {
        Assert.Equal(expected, ConversionConcurrency.Compute(processors, freeMemory, demand));
    }

    // A demand of nothing or less, and negative counts, are errors of the caller.
    [Theory]
    [InlineData(4, 16 * GB, 0L)]
    [InlineData(4, 16 * GB, -1L)]
    [InlineData(-1, 16 * GB, 500 * MB)]
    [InlineData(4, -1L, 500 * MB)]
    public void Compute_InvalidArguments_Throw(int processors, long freeMemory, long demand)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ConversionConcurrency.Compute(processors, freeMemory, demand));
    }
}
