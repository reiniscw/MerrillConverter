namespace MerrillConverter.App.Splash;

/// <summary>The splash screen as the start sequence sees it; a test replaces it.</summary>
public interface ISplashView
{
    /// <summary>Shows the splash screen; the task completes when it is visible.</summary>
    Task ShowAsync();

    /// <summary>Closes the splash screen.</summary>
    void Close();
}
