namespace MerrillConverter.App.ViewModel;

/// <summary>Reads files without blocking the user interface (SRS-UI-030, SRS-UI-038, SRS-UI-041).</summary>
internal static class BackgroundReading
{
    /// <summary>
    /// Runs <paramref name="read"/> on a thread of its own and passes the
    /// result to <paramref name="show"/> on the thread of the user interface,
    /// unless the work has been cancelled until then. It waits a moment first,
    /// so that going quickly through the list does not start to read every
    /// file on the way.
    /// </summary>
    public static void Start<T>(Func<T> read, TimeSpan delay, Action<Action> dispatch, Action<T> show, CancellationToken cancellationToken) => _ = Task.Run(
        async () =>
        {
            T result;
            try
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                result = await RunAsync(read, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            dispatch(() =>
            {
                // Cancelled on this thread as well: no late result can slip through.
                if (!cancellationToken.IsCancellationRequested)
                {
                    show(result);
                }
            });
        },
        cancellationToken);

    /// <summary>
    /// Runs work that can wait long for a drive in the network. It gets a
    /// thread outside the thread pool, so that several such waits do not take
    /// the threads that a run needs. The end of the application does not wait
    /// for it.
    /// </summary>
    public static Task<T> RunAsync<T>(Func<T> work, CancellationToken cancellationToken) =>
        Task.Factory.StartNew(work, cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}
