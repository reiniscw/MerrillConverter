using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MerrillConverter.App;

/// <summary>
/// Keeps a window inside the work area of its monitor, the screen without the
/// taskbar (SRS-UI-024): when the window opens, and when the display scaling,
/// the resolution or the work area changes while it is open.
/// </summary>
/// <remarks>
/// <para>
/// Without it a window that is larger than the work area is centred all the
/// same, so that its title bar lies outside the screen. At 200 % a screen of
/// 1920 x 1200 pixels has only about 960 x 552 device-independent pixels.
/// </para>
/// <para>
/// A window that fits is not touched. While the user moves the window or
/// changes its size, its place is left to the user; only the smallest size
/// follows the monitor. The class works in pixels of the screen, because
/// device-independent pixels differ between monitors.
/// </para>
/// </remarks>
public sealed class WindowFitter
{
    private const int SettingChangeMessage = 0x001A;
    private const int DisplayChangeMessage = 0x007E;
    private const int EnterSizeMoveMessage = 0x0231;
    private const int ExitSizeMoveMessage = 0x0232;
    private const int DpiChangedMessage = 0x02E0;
    private const int SetWorkArea = 0x002F;
    private const uint NearestMonitor = 2;
    private const uint NoZOrderNoActivate = 0x0004 | 0x0010;

    private readonly Window _window;
    private readonly double _minWidth;
    private readonly double _minHeight;
    private bool _movedByUser;
    private bool _fitWhenNormal;

    private WindowFitter(Window window)
    {
        _window = window;
        _minWidth = window.MinWidth;
        _minHeight = window.MinHeight;
        window.SourceInitialized += OnSourceInitialized;
        window.StateChanged += OnStateChanged;
    }

    /// <summary>
    /// Keeps the window inside the work area from now on. To be called before
    /// the window is shown; its smallest size at this moment is the one that
    /// applies where the work area is large enough.
    /// </summary>
    public static void Attach(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _ = new WindowFitter(window);
    }

    /// <summary>
    /// The place of a window inside a work area: at most as large as the work
    /// area, and moved only as far as necessary.
    /// </summary>
    public static Int32Rect Fit(Int32Rect window, Int32Rect workArea)
    {
        int width = Math.Min(window.Width, workArea.Width);
        int height = Math.Min(window.Height, workArea.Height);
        return new Int32Rect(
            Math.Clamp(window.X, workArea.X, workArea.X + workArea.Width - width),
            Math.Clamp(window.Y, workArea.Y, workArea.Y + workArea.Height - height),
            width,
            height);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        // The window has its handle, size and place, but is not yet visible.
        HwndSource.FromHwnd(new WindowInteropHelper(_window).Handle)?.AddHook(OnMessage);
        FitWindow();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_fitWhenNormal && _window.WindowState == WindowState.Normal)
        {
            FitWindow();
        }
    }

    private IntPtr OnMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            case EnterSizeMoveMessage:
                _movedByUser = true;
                break;

            case ExitSizeMoveMessage:
                _movedByUser = false;
                break;

            case DpiChangedMessage:
            case DisplayChangeMessage:
            case SettingChangeMessage when wParam == SetWorkArea:
                // Later, when WPF has given the window its new size.
                _window.Dispatcher.BeginInvoke(FitWindow);
                break;
        }

        return IntPtr.Zero;
    }

    private void FitWindow()
    {
        IntPtr handle = new WindowInteropHelper(_window).Handle;
        var monitor = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (handle == IntPtr.Zero
            || HwndSource.FromHwnd(handle)?.CompositionTarget is not { } target
            || !GetMonitorInfo(MonitorFromWindow(handle, NearestMonitor), ref monitor)
            || !GetWindowRect(handle, out Edges edges))
        {
            // The window is closed already, or Windows does not tell its place.
            return;
        }

        // First the smallest size, in device-independent pixels; it would
        // otherwise prevent the window from becoming smaller.
        Int32Rect workArea = monitor.WorkArea.ToRect();
        double scaling = target.TransformToDevice.M11;
        _window.MinWidth = Math.Min(_minWidth, Math.Floor(workArea.Width / scaling));
        _window.MinHeight = Math.Min(_minHeight, Math.Floor(workArea.Height / scaling));

        _fitWhenNormal = _window.WindowState != WindowState.Normal;
        if (_fitWhenNormal || _movedByUser)
        {
            return;
        }

        Int32Rect current = edges.ToRect();
        Int32Rect fitted = Fit(current, workArea);
        if (fitted != current)
        {
            SetWindowPos(handle, IntPtr.Zero, fitted.X, fitted.Y, fitted.Width, fitted.Height, NoZOrderNoActivate);
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out Edges edges);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    /// <summary>The structure <c>RECT</c> of Windows.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Edges
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;

        public readonly Int32Rect ToRect() => new(Left, Top, Right - Left, Bottom - Top);
    }

    /// <summary>The structure <c>MONITORINFO</c> of Windows.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public Edges Monitor;
        public Edges WorkArea;
        public uint Flags;
    }
}
