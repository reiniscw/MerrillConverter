namespace MerrillConverter.App.Services;

/// <summary>
/// Opens the Windows Explorer (SRS-UI-035, SRS-UI-036). A test replaces it
/// with a stand-in. The methods can wait for a drive in the network; they are
/// called on a thread of their own with a single-threaded apartment (SRS-UI-041).
/// </summary>
public interface IExplorerService
{
    /// <summary>Opens the directory of a file with the file marked.</summary>
    /// <param name="path">The full path of a file that exists.</param>
    /// <returns>Whether Windows has opened the Explorer.</returns>
    bool ShowFile(string path);

    /// <summary>Opens a directory.</summary>
    /// <param name="path">The full path of a directory that exists.</param>
    /// <returns>Whether Windows has opened the Explorer.</returns>
    bool OpenDirectory(string path);
}
