using MerrillConverter.Core.X3f;

namespace MerrillConverter.App.Services;

/// <summary>
/// Reads the shot data with the conversion library
/// (<see cref="X3fReader.ReadShotData(string)"/>).
/// </summary>
public sealed class ShotDataReader : IShotDataReader
{
    /// <inheritdoc/>
    public PropertyList? Read(string path)
    {
        try
        {
            return X3fReader.ReadShotData(path);
        }
        catch (Exception)
        {
            // Whatever the reason - not an X3F file, a format version of 4.0
            // or higher, a cut-off file, no access, a read error - the main
            // window says that the shot data cannot be read (SRS-UI-011).
            return null;
        }
    }
}
