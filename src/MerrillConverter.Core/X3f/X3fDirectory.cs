using System.Buffers.Binary;
using System.Text;

namespace MerrillConverter.Core.X3f;

/// <summary>One entry of the directory of the sections of an X3F file.</summary>
/// <param name="Offset">Position of the section in the file.</param>
/// <param name="Size">Length of the section in bytes.</param>
/// <param name="Type">Type of the section: <c>PROP</c>, <c>CAMF</c>, <c>IMAG</c> or <c>IMA2</c>.</param>
internal sealed record X3fSection(long Offset, long Size, string Type);

/// <summary>
/// The directory of the sections. The last four bytes of the file hold its
/// position; it starts with the identifier <c>SECd</c>, a version and the
/// number of entries, followed by one entry of 12 bytes per section: position,
/// length and type.
/// </summary>
internal static class X3fDirectory
{
    private const uint Identifier = 0x64434553; // "SECd"
    private const int HeaderLength = 12;
    private const int EntryLength = 12;

    /// <summary>
    /// Reads the directory. Returns null when it cannot be found. Whether a
    /// section lies inside the file is checked when the section is read.
    /// </summary>
    public static IReadOnlyList<X3fSection>? Read(Stream stream)
    {
        long fileLength = stream.Length;
        if (fileLength < X3fHeader.Length + 4) return null;

        Span<byte> buffer = stackalloc byte[HeaderLength];
        StreamUtility.ReadExactly(stream, fileLength - 4, buffer[..4]);
        long position = BinaryPrimitives.ReadUInt32LittleEndian(buffer);
        if (position + HeaderLength > fileLength) return null;

        StreamUtility.ReadExactly(stream, position, buffer);
        if (BinaryPrimitives.ReadUInt32LittleEndian(buffer) != Identifier) return null;
        long count = BinaryPrimitives.ReadUInt32LittleEndian(buffer[8..]);
        if (position + HeaderLength + count * EntryLength > fileLength) return null;

        var entries = new byte[count * EntryLength];
        StreamUtility.ReadExactly(stream, position + HeaderLength, entries);

        var sections = new List<X3fSection>((int)count);
        for (int i = 0; i < count; i++)
        {
            var entry = entries.AsSpan(i * EntryLength, EntryLength);
            long offset = BinaryPrimitives.ReadUInt32LittleEndian(entry);
            long size = BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]);
            sections.Add(new X3fSection(offset, size, Encoding.ASCII.GetString(entry[8..])));
        }
        return sections;
    }
}
