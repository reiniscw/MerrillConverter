using System.Runtime.InteropServices;

namespace MerrillConverter.App.Services;

/// <summary>
/// Keeps Windows from going to sleep on its own while files are converted
/// (SRS-JOB-024). The screen may still be switched off, and the user can
/// still send the computer to sleep.
/// </summary>
public static class SleepPrevention
{
    private const uint Continuous = 0x80000000;     // ES_CONTINUOUS
    private const uint SystemRequired = 0x00000001; // ES_SYSTEM_REQUIRED

    /// <summary>
    /// Switches it on or off. It belongs to the thread that calls: both calls
    /// have to come from the same one, and it ends with that thread at the
    /// latest. When Windows refuses it, the run goes on without it.
    /// </summary>
    public static void Set(bool isOn) => _ = SetThreadExecutionState(isOn ? Continuous | SystemRequired : Continuous);

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}
