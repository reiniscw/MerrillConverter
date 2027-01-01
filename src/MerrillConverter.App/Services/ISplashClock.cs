namespace MerrillConverter.App.Services;

/// <summary>
/// The clock of the splash screen (WP-6.2, WP-6.9), behind an interface so
/// that a test can replace it and need not wait.
/// </summary>
public interface ISplashClock
{
    /// <summary>Returns a task that completes after the given time.</summary>
    Task Delay(TimeSpan duration);
}
