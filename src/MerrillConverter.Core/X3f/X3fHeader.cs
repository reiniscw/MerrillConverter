using System.Buffers.Binary;
using System.Text;

namespace MerrillConverter.Core.X3f;

/// <summary>
/// The values of the file header of an X3F file (SRS-X3F-006).
/// </summary>
/// <param name="VersionMajor">Major number of the format version, for example 3 for 3.0.</param>
/// <param name="VersionMinor">Minor number of the format version, for example 0 for 3.0.</param>
/// <param name="Rotation">Rotation of the picture in degrees, as stored by the camera.</param>
/// <param name="WhiteBalance">White balance setting of the shot, for example "Auto" or "Sunlight".</param>
/// <param name="ColorMode">Colour mode of the shot, for example "Standard".</param>
public sealed record X3fHeader(int VersionMajor, int VersionMinor, uint Rotation, string WhiteBalance, string ColorMode)
{
    /// <summary>The identifier <c>FOVb</c> at the start of the file, little-endian.</summary>
    internal const uint Identifier = 0x62564f46;

    /// <summary>Bytes needed to tell the identifier and the format version.</summary>
    internal const int VersionEnd = 8;

    /// <summary>Length of the file header up to the end of the colour mode.</summary>
    internal const int Length = 104;

    private const int RotationOffset = 36;
    private const int WhiteBalanceOffset = 40;
    private const int ColorModeOffset = 72;
    private const int TextLength = 32;

    /// <summary>
    /// Checks the identifier (SRS-X3F-001) and the format version
    /// (SRS-X3F-003) in the first bytes of a file.
    /// </summary>
    /// <param name="start">The first bytes of the file, at most <see cref="VersionEnd"/> of them are used.</param>
    internal static void CheckIdentifierAndVersion(ReadOnlySpan<byte> start)
    {
        if (start.Length < 4 || BinaryPrimitives.ReadUInt32LittleEndian(start) != Identifier)
            throw new ConversionException(CauseCode.NotAnX3fFile, "The file does not start with the identifier FOVb.");
        if (start.Length < VersionEnd)
            throw new ConversionException(CauseCode.FileHeaderMissing, "The file header is cut off.");

        uint version = BinaryPrimitives.ReadUInt32LittleEndian(start[4..]);
        if (version >> 16 >= 4)
            throw new ConversionException(CauseCode.CameraNotSupported,
                $"Format version {version >> 16}.{version & 0xffff} is not supported.");
    }

    /// <summary>
    /// Reads the file header. Every format version below 4.0 is read in the
    /// same way (SRS-X3F-004).
    /// </summary>
    /// <param name="header">The first bytes of the file, at least <see cref="Length"/> of them when the file is that long.</param>
    internal static X3fHeader Parse(ReadOnlySpan<byte> header)
    {
        CheckIdentifierAndVersion(header);
        if (header.Length < Length)
            throw new ConversionException(CauseCode.FileHeaderMissing, "The file header is cut off.");

        uint version = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        return new X3fHeader(
            (int)(version >> 16),
            (int)(version & 0xffff),
            BinaryPrimitives.ReadUInt32LittleEndian(header[RotationOffset..]),
            ReadText(header.Slice(WhiteBalanceOffset, TextLength)),
            ReadText(header.Slice(ColorModeOffset, TextLength)));
    }

    /// <summary>Reads a text field that ends with a zero byte or at the end of the field.</summary>
    private static string ReadText(ReadOnlySpan<byte> field)
    {
        int end = field.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? field : field[..end]).Trim();
    }
}
