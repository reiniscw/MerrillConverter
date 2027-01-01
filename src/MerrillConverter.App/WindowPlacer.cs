using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MerrillConverter.App.Services;

namespace MerrillConverter.App;

/// <summary>
/// Reads size and place of a window and restores them at the next start
/// (SRS-SET-008). The place is kept in pixels, as Windows counts them over
/// the work areas of all monitors; the size in device-independent pixels, so that it follows a
/// changed display scaling.
/// </summary>
public static class WindowPlacer
{
    private const int ShowMaximized = 3;
    private const int ShowMinimized = 2;
    private const int RestoreToMaximized = 0x0002;
    private const uint NoMonitor = 0;
    private const int Hidden = 0;

    /// <summary>Size and place of an open window; for a maximised or a minimised one those to which it returns.</summary>
    public static WindowPlacement? Read(Window window)
    {
        var native = new NativePlacement { Length = Marshal.SizeOf<NativePlacement>() };
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || !GetWindowPlacement(handle, ref native))
        {
            return null;
        }

        DpiScale scale = VisualTreeHelper.GetDpi(window);
        Edges normal = native.NormalPosition;
        bool isMaximized = native.ShowCommand == ShowMaximized
            || (native.ShowCommand == ShowMinimized && (native.Flags & RestoreToMaximized) != 0);
        return new WindowPlacement(
            normal.Left,
            normal.Top,
            (int)Math.Round((normal.Right - normal.Left) / scale.DpiScaleX),
            (int)Math.Round((normal.Bottom - normal.Top) / scale.DpiScaleY),
            isMaximized);
    }

    /// <summary>
    /// Restores size and place of a window that has its handle but is not yet
    /// visible. When the monitor of then is gone, the window keeps the place
    /// of a first start and takes only the size.
    /// </summary>
    public static void Restore(Window window, WindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(placement);

        // A point in the title bar: with it on a monitor the window can be moved.
        IntPtr handle = new WindowInteropHelper(window).Handle;
        var titleBar = new Edges { Left = placement.Left + 40, Top = placement.Top + 10, Right = placement.Left + 140, Bottom = placement.Top + 20 };
        if (MonitorFromRect(ref titleBar, NoMonitor) != IntPtr.Zero)
        {
            // First the place: the scaling of its monitor applies to the size.
            // Windows counts the place within the work area here as in Read.
            var native = new NativePlacement { Length = Marshal.SizeOf<NativePlacement>() };
            if (GetWindowPlacement(handle, ref native))
            {
                Edges normal = native.NormalPosition;
                native.NormalPosition = new Edges
                {
                    Left = placement.Left,
                    Top = placement.Top,
                    Right = placement.Left + normal.Right - normal.Left,
                    Bottom = placement.Top + normal.Bottom - normal.Top,
                };
                native.ShowCommand = Hidden;
                SetWindowPlacement(handle, ref native);
            }
        }

        window.Width = Math.Max(window.MinWidth, placement.Width);
        window.Height = Math.Max(window.MinHeight, placement.Height);
        if (placement.IsMaximized)
        {
            window.WindowState = WindowState.Maximized;
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr window, ref NativePlacement placement);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromRect(ref Edges area, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPlacement(IntPtr window, ref NativePlacement placement);

    /// <summary>The structure <c>RECT</c> of Windows.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Edges
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>The structure <c>WINDOWPLACEMENT</c> of Windows.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct NativePlacement
    {
        public int Length;
        public int Flags;
        public int ShowCommand;
        public int MinPositionX;
        public int MinPositionY;
        public int MaxPositionX;
        public int MaxPositionY;
        public Edges NormalPosition;
    }
}
