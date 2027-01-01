using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Threading;
using Xunit;

[assembly: AssemblyFixture(typeof(MerrillConverter.App.Tests.ApplicationThread))]

namespace MerrillConverter.App.Tests;

/// <summary>
/// One thread with the application object, whose resources hold the theme.
/// There can be only one in a process. It is created before the first test:
/// WPF takes over the size of the texts from the theme when the first element
/// of the process is created, and without the application that would be 12
/// and not the 14 that the user sees.
/// </summary>
public sealed class ApplicationThread : IDisposable
{
    private readonly Thread _thread;
    private Application? _application;

    public ApplicationThread()
    {
        using var started = new ManualResetEventSlim();
        _thread = new Thread(() =>
        {
            // The real application with its resources, so that the tests
            // measure the texts in the size that the user sees. Without
            // Run it does not start: no window, no settings of the user.
            var application = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            application.InitializeComponent();
            _application = application;
            started.Set();
            Dispatcher.Run();
        });
        _thread.SetApartmentState(ApartmentState.STA);
        _thread.IsBackground = true;
        _thread.Start();
        started.Wait();
    }

    public void Run(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        _application!.Dispatcher.Invoke(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        failure?.Throw();
    }

    public void Dispose()
    {
        _application!.Dispatcher.Invoke(_application.Shutdown);
        _application.Dispatcher.InvokeShutdown();
        _thread.Join(TimeSpan.FromSeconds(10));
    }
}
