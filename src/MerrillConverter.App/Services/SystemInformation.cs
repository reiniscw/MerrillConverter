using System.Runtime.InteropServices;

namespace MerrillConverter.App.Services;

/// <summary>
/// The number of logical processors and the free physical memory of this
/// computer, read from Windows.
/// </summary>
public sealed class SystemInformation : ISystemInformation
{
    /// <inheritdoc/>
    public int LogicalProcessors => Environment.ProcessorCount;

    /// <inheritdoc/>
    /// <remarks>
    /// The physical memory that is available to programs without paging
    /// (<c>ullAvailPhys</c> of <c>GlobalMemoryStatusEx</c>). When Windows
    /// cannot tell it, the value is 0, so that one conversion runs at a time.
    /// </remarks>
    public long FreePhysicalMemory
    {
        get
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            return GlobalMemoryStatusEx(ref status) ? (long)Math.Min(status.AvailablePhysical, long.MaxValue) : 0;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    /// <summary>The structure <c>MEMORYSTATUSEX</c> of Windows.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
