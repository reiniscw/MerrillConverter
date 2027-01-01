namespace MerrillConverter.App.Services;

/// <summary>The clock of the running application.</summary>
public sealed class SplashClock : ISplashClock
{
    /// <inheritdoc />
    public Task Delay(TimeSpan duration) => Task.Delay(duration);
}
