using System.ComponentModel;
using System.Windows;
using MerrillConverter.Core.Dng;

namespace MerrillConverter.App.Splash;

/// <summary>
/// The window of the splash screen. It is centred on the primary monitor
/// (SRS-ART-003) and closes only when the application closes it: Alt+F4 has
/// no effect (SRS-ART-006).
/// </summary>
public partial class SplashWindow : Window, ISplashView
{
    private bool closingAllowed;

    public SplashWindow()
    {
        InitializeComponent();

        // Name and version from the one place of the build (architecture 8.8),
        // the same that the main window shows.
        NameText.Text = DngWriter.ApplicationName;
        VersionText.Text = DngWriter.ApplicationVersion;

        // Centred on the primary monitor; WindowStartupLocation.CenterScreen
        // would centre it on the monitor under the mouse (result of WP-0.10).
        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
        Top = (SystemParameters.PrimaryScreenHeight - Height) / 2;
    }

    /// <inheritdoc />
    public Task ShowAsync()
    {
        var rendered = new TaskCompletionSource();
        ContentRendered += (_, _) => rendered.TrySetResult();
        Show();
        return rendered.Task;
    }

    /// <inheritdoc />
    void ISplashView.Close()
    {
        closingAllowed = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = !closingAllowed;
        base.OnClosing(e);
    }
}
