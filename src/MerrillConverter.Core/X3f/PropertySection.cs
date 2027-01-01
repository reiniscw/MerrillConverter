using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace MerrillConverter.Core.X3f;

/// <summary>
/// Reads the section <c>PROP</c> with the property list of the shot data.
/// After a header of 24 bytes (identifier <c>SECp</c>, version, number of
/// entries at byte 8, character format, reserved, length) follows one pair of
/// positions per entry, for name and value, counted in UTF-16 characters from
/// the start of the character area behind the pairs. Names and values are
/// UTF-16 texts that end with a zero character.
/// </summary>
internal static class PropertySection
{
    private const int HeaderLength = 24;
    private const int EntryLength = 8;

    /// <summary>Reads the property list, or returns null when the section cannot be interpreted.</summary>
    public static PropertyList? Parse(ReadOnlySpan<byte> section)
    {
        if (section.Length < HeaderLength) return null;

        long count = BinaryPrimitives.ReadUInt32LittleEndian(section[8..]);
        long characters = HeaderLength + count * EntryLength;
        if (characters > section.Length) return null;

        // The entries name the positions of their texts. Without a limit a small
        // file could name the same long text again and again and use up the memory;
        // texts that entries share are allowed for, since a character takes 2 bytes.
        long charactersLeft = section.Length;
        var entries = new List<KeyValuePair<string, string>>((int)count);
        for (int i = 0; i < count; i++)
        {
            var entry = section[(HeaderLength + i * EntryLength)..];
            string? name = ReadText(section, characters + 2L * BinaryPrimitives.ReadUInt32LittleEndian(entry));
            string? value = ReadText(section, characters + 2L * BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]));
            if (name is null || value is null) return null;
            charactersLeft -= name.Length + value.Length;
            if (charactersLeft < 0) return null;
            entries.Add(new(name, value));
        }
        return new PropertyList(entries);
    }

    /// <summary>Reads a UTF-16 text up to a zero character or the end of the section.</summary>
    private static string? ReadText(ReadOnlySpan<byte> section, long start)
    {
        if (start > section.Length) return null;

        var bytes = section[(int)start..];
        var text = MemoryMarshal.Cast<byte, char>(bytes[..(bytes.Length & ~1)]);
        int end = text.IndexOf('\0');
        return new string(end < 0 ? text : text[..end]);
    }
}
