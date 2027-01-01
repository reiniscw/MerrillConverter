namespace MerrillConverter.App.ViewModel;

/// <summary>The state of a file of the file list: before, during and after a run (SRS-UI-045).</summary>
public enum FileState
{
    /// <summary>The file has belonged to no run yet.</summary>
    None,

    /// <summary>The file belongs to the current run and has not been started.</summary>
    Waiting,

    /// <summary>The file is being converted.</summary>
    Converting,

    Converted,

    Skipped,

    Cancelled,

    Failed,
}
