using MerrillConverter.App.Services;

namespace MerrillConverter.App.Splash;

/// <summary>
/// The start of the application with the splash screen (architecture 6.4):
/// the splash screen is shown, the main window is prepared, and when the
/// main window is ready and the splash screen has been visible for at least
/// 2 seconds, the main window is shown and the splash screen closes
/// (SRS-ART-005).
/// </summary>
public sealed class SplashSequence(ISplashClock clock)
{
    /// <summary>The shortest time the splash screen is visible (SRS-ART-005, OP-111).</summary>
    public static readonly TimeSpan MinimumDuration = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Runs the start. The 2 seconds count from the moment the splash screen
    /// is visible. The main window is shown before the splash screen closes,
    /// so that the application never is without a window.
    /// </summary>
    /// <param name="splash">The splash screen.</param>
    /// <param name="prepareMainWindow">Steps 2 to 4 of the start: settings, language, main window.</param>
    /// <param name="showMainWindow">Shows the prepared main window.</param>
    public async Task RunAsync(ISplashView splash, Func<Task> prepareMainWindow, Action showMainWindow)
    {
        await splash.ShowAsync();
        Task minimumDuration = clock.Delay(MinimumDuration);
        await prepareMainWindow();
        await minimumDuration;
        showMainWindow();
        splash.Close();
    }
}
