using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MerrillConverter.App;

/// <summary>Lets the button of a window in the taskbar flash until the user goes to the window (SRS-UI-050).</summary>
internal static class TaskbarAttention
{
    /// <summary>The button only, not the title bar, and until the window comes to the front.</summary>
    private const uint FlashTrayUntilForeground = 0x0002 | 0x000C;

    public static void Request(Window window)
    {
        var info = new FlashInfo
        {
            Size = (uint)Marshal.SizeOf<FlashInfo>(),
            Window = new WindowInteropHelper(window).Handle,
            Flags = FlashTrayUntilForeground,
            Count = 3,
        };
        if (info.Window != IntPtr.Zero)
        {
            FlashWindowEx(ref info);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FlashWindowEx(ref FlashInfo info);

    /// <summary>The structure <c>FLASHWINFO</c> of Windows.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FlashInfo
    {
        public uint Size;
        public IntPtr Window;
        public uint Flags;
        public uint Count;
        public uint Timeout;
    }
}
