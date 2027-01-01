using MerrillConverter.Core.X3f;

namespace MerrillConverter.App.Services;

/// <summary>
/// Reads the shot data of an X3F file for display (SRS-X3F-013, SRS-UI-009).
/// A test replaces it with a stand-in that returns constructed shot data.
/// </summary>
public interface IShotDataReader
{
    /// <summary>
    /// Reads the property list of a file without decoding its raw image.
    /// </summary>
    /// <param name="path">The full path of the X3F file.</param>
    /// <returns>
    /// The property list; <see langword="null"/> when the shot data cannot be
    /// read, which includes a file of the format version 4.0 or higher
    /// (SRS-UI-011, OP-124).
    /// </returns>
    PropertyList? Read(string path);
}
