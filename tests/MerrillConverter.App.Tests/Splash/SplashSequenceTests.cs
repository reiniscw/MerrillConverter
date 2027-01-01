using MerrillConverter.App.Services;
using MerrillConverter.App.Splash;
using Xunit;

namespace MerrillConverter.App.Tests.Splash;

/// <summary>
/// TC-U-91: the start with a stand-in clock. The splash screen closes after
/// 2 seconds or when the main window is ready, whichever is later, and the
/// main window is shown only when the splash screen closes (SRS-ART-005).
/// Times are in milliseconds.
/// </summary>
public class SplashSequenceTests
{
    [Theory]
    [InlineData(500, 2000)]
    [InlineData(3000, 3000)]
    public void TC_U_91_SplashClosesAfterTwoSecondsAndWhenMainWindowIsReady(int readyAfter, int expectedClose)
    {
        // Without a synchronization context, the continuations of the sequence
        // run at once when the stand-in clock completes a delay.
        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            var clock = new StandInClock();
            var events = new List<string>();
            var splash = new StandInSplash(clock, events);

            Task run = new SplashSequence(clock).RunAsync(
                splash,
                async () =>
                {
                    await clock.Delay(TimeSpan.FromMilliseconds(readyAfter));
                    events.Add($"main window ready at {clock.Milliseconds}");
                },
                () => events.Add($"main window shown at {clock.Milliseconds}"));

            // Just before the expected time, the splash screen is still open
            // and the main window is not shown.
            clock.AdvanceTo(expectedClose - 1);
            Assert.False(splash.IsClosed);
            Assert.DoesNotContain(events, e => e.StartsWith("main window shown", StringComparison.Ordinal));
            Assert.False(run.IsCompleted);

            clock.AdvanceTo(10_000);
            Assert.True(run.IsCompletedSuccessfully);
            Assert.Equal(
                [
                    "splash shown at 0",
                    $"main window ready at {readyAfter}",
                    $"main window shown at {expectedClose}",
                    $"splash closed at {expectedClose}",
                ],
                events);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void TC_U_91_TwoSecondsCountFromTheSplashScreenBeingVisible()
    {
        SynchronizationContext? previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            var clock = new StandInClock();
            var events = new List<string>();
            var splash = new StandInSplash(clock, events, visibleAfter: 500);

            Task run = new SplashSequence(clock).RunAsync(
                splash,
                () => Task.CompletedTask,
                () => events.Add($"main window shown at {clock.Milliseconds}"));

            clock.AdvanceTo(10_000);
            Assert.True(run.IsCompletedSuccessfully);
            Assert.Equal(["splash shown at 500", "main window shown at 2500", "splash closed at 2500"], events);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    /// <summary>A clock whose time moves only when the test advances it.</summary>
    private sealed class StandInClock : ISplashClock
    {
        private readonly List<(TimeSpan Due, TaskCompletionSource Completion)> waiting = [];

        private TimeSpan now;

        public int Milliseconds => (int)now.TotalMilliseconds;

        public Task Delay(TimeSpan duration)
        {
            var completion = new TaskCompletionSource();
            waiting.Add((now + duration, completion));
            return completion.Task;
        }

        /// <summary>Moves the time forward, completing every delay that falls due, in order of time.</summary>
        public void AdvanceTo(int milliseconds)
        {
            TimeSpan time = TimeSpan.FromMilliseconds(milliseconds);
            while (true)
            {
                var due = waiting.Where(w => w.Due <= time).OrderBy(w => w.Due).ToList();
                if (due.Count == 0)
                {
                    break;
                }

                (TimeSpan Due, TaskCompletionSource Completion) next = due[0];
                waiting.Remove(next);
                now = next.Due;
                next.Completion.SetResult();
            }

            now = time;
        }
    }

    private sealed class StandInSplash(StandInClock clock, List<string> events, int visibleAfter = 0) : ISplashView
    {
        public bool IsClosed { get; private set; }

        public async Task ShowAsync()
        {
            await clock.Delay(TimeSpan.FromMilliseconds(visibleAfter));
            events.Add($"splash shown at {clock.Milliseconds}");
        }

        public void Close()
        {
            IsClosed = true;
            events.Add($"splash closed at {clock.Milliseconds}");
        }
    }
}
