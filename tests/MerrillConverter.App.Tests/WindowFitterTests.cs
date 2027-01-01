using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Xunit;

namespace MerrillConverter.App.Tests;

/// <summary>
/// TC-U-96: the main window stays inside the work area of the monitor
/// (SRS-UI-024). The places are in pixels of the screen.
/// </summary>
public sealed class WindowFitterTests(ApplicationThread application)
{
    // Window (left, top, width, height), work area, expected place.
    [Theory]
    // Fits: not touched, 1920 x 1200 at 100 % and at 150 %.
    [InlineData(440, 236, 1040, 680, 0, 0, 1920, 1152, 440, 236, 1040, 680)]
    [InlineData(180, 54, 1560, 1020, 0, 0, 1920, 1128, 180, 54, 1560, 1020)]
    // 1920 x 1200 at 200 %: larger than the work area in both directions.
    [InlineData(-80, -128, 2080, 1360, 0, 0, 1920, 1104, 0, 0, 1920, 1104)]
    // 1920 x 1080 at 150 % and at 175 %: too high only.
    [InlineData(180, -6, 1560, 1020, 0, 0, 1920, 1008, 180, 0, 1560, 1008)]
    [InlineData(50, -97, 1820, 1190, 0, 0, 1920, 996, 50, 0, 1820, 996)]
    // Small enough, but partly outside: moved only.
    [InlineData(-300, 900, 1040, 680, 0, 0, 1920, 1152, 0, 472, 1040, 680)]
    [InlineData(1500, -20, 1040, 680, 0, 0, 1920, 1152, 880, 0, 1040, 680)]
    // Taskbar at the left and at the top.
    [InlineData(0, 0, 2000, 1200, 96, 48, 1824, 1152, 96, 48, 1824, 1152)]
    // Second monitor to the left of the primary one and higher.
    [InlineData(-2000, -400, 1040, 680, -1920, -200, 1920, 1032, -1920, -200, 1040, 680)]
    public void TC_U_96_Fit_KeepsWindowInsideWorkArea(
        int left, int top, int width, int height,
        int areaLeft, int areaTop, int areaWidth, int areaHeight,
        int expectedLeft, int expectedTop, int expectedWidth, int expectedHeight)
    {
        Int32Rect fitted = WindowFitter.Fit(
            new Int32Rect(left, top, width, height),
            new Int32Rect(areaLeft, areaTop, areaWidth, areaHeight));

        Assert.Equal(new Int32Rect(expectedLeft, expectedTop, expectedWidth, expectedHeight), fitted);
    }

    // A real window that is larger than every screen, also in its smallest
    // size, lies inside the work area as soon as it has its handle.
    [Fact]
    public void TC_U_96_TooLargeWindow_IsInsideWorkAreaBeforeItIsShown()
    {
        application.Run(() =>
        {
            Rect workArea = SystemParameters.WorkArea;
            var window = new Window
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = workArea.Left - 50,
                Top = workArea.Top - 80,
                Width = workArea.Width + 100,
                Height = workArea.Height + 160,
                MinWidth = workArea.Width + 40,
                MinHeight = workArea.Height + 40,
            };
            WindowFitter.Attach(window);

            _ = new WindowInteropHelper(window).EnsureHandle();

            // One unit of tolerance for the rounding to pixels.
            Assert.Equal(workArea.Left, window.Left, 1.0);
            Assert.Equal(workArea.Top, window.Top, 1.0);
            Assert.InRange(window.Width, workArea.Width - 1, workArea.Width + 1);
            Assert.InRange(window.Height, workArea.Height - 1, workArea.Height + 1);
            Assert.True(window.MinWidth <= workArea.Width && window.MinHeight <= workArea.Height);
            window.Close();
        });
    }

    // A window that fits keeps its size, its place and its smallest size.
    [Fact]
    public void TC_U_96_WindowThatFits_IsNotTouched()
    {
        application.Run(() =>
        {
            Rect workArea = SystemParameters.WorkArea;
            var window = new Window
            {
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = workArea.Left + 20,
                Top = workArea.Top + 30,
                Width = 400,
                Height = 300,
                MinWidth = 200,
                MinHeight = 150,
            };
            WindowFitter.Attach(window);

            _ = new WindowInteropHelper(window).EnsureHandle();

            Assert.Equal(workArea.Left + 20, window.Left, 1.0);
            Assert.Equal(workArea.Top + 30, window.Top, 1.0);
            Assert.Equal((400.0, 300.0), (window.Width, window.Height));
            Assert.Equal((200.0, 150.0), (window.MinWidth, window.MinHeight));
            window.Close();
        });
    }

    // The display changes and the window is closed before it is fitted.
    [Fact]
    public void TC_U_96_WindowClosedBeforeItIsFitted_CausesNoError()
    {
        const int DisplayChangeMessage = 0x007E;
        application.Run(() =>
        {
            var window = new Window { Width = 400, Height = 300 };
            WindowFitter.Attach(window);
            IntPtr handle = new WindowInteropHelper(window).EnsureHandle();

            SendMessage(handle, DisplayChangeMessage, IntPtr.Zero, IntPtr.Zero);
            window.Close();

            // Executes what is still waiting in the dispatcher.
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        });
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
}
