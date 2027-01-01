using System.Windows;
using MerrillConverter.App.Services;

namespace MerrillConverter.App.Splash;

/// <summary>The start of the application with the splash screen, called from <c>App.OnStartup</c>.</summary>
public static class StartupSplash
{
    /// <summary>
    /// Shows the splash screen, then calls <paramref name="prepareMainWindow"/>
    /// on the user interface thread (reading of the settings, the language,
    /// creation of the main window, steps 2 to 4 of architecture 6.4), makes
    /// the window it returns the main window of the application, and shows it
    /// when the splash screen has been visible for at least 2 seconds; then the
    /// splash screen closes (SRS-ART-005). Returns at once; the rest runs on
    /// the dispatcher. An exception of <paramref name="prepareMainWindow"/>
    /// reaches the dispatcher as an unhandled exception, as it would if it
    /// were thrown in <c>OnStartup</c>.
    /// </summary>
    public static async void Show(Func<Window> prepareMainWindow)
    {
        Window? mainWindow = null;
        await new SplashSequence(new SplashClock()).RunAsync(
            new SplashWindow(),
            () =>
            {
                mainWindow = prepareMainWindow();
                Application.Current.MainWindow = mainWindow;
                return Task.CompletedTask;
            },
            () => mainWindow!.Show());
    }
}
