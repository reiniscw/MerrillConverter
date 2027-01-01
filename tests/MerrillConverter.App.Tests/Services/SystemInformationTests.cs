using MerrillConverter.App.Services;
using Xunit;

namespace MerrillConverter.App.Tests.Services;

/// <summary>The system information of Windows (section 8.9 of the architecture documentation).</summary>
public class SystemInformationTests
{
    [Fact]
    public void LogicalProcessors_AreThoseOfTheComputer()
    {
        Assert.Equal(Environment.ProcessorCount, new SystemInformation().LogicalProcessors);
    }

    [Fact]
    public void FreePhysicalMemory_IsAboveZeroAndBelowTotalMemory()
    {
        long free = new SystemInformation().FreePhysicalMemory;

        Assert.True(free > 0);
        Assert.True(free <= GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, $"{free} bytes free");
    }
}
