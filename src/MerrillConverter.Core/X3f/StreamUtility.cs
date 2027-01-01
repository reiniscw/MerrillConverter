namespace MerrillConverter.Core.X3f;

/// <summary>Reads parts of a seekable stream.</summary>
internal static class StreamUtility
{
    /// <summary>Fills <paramref name="buffer"/> with the bytes at <paramref name="position"/>.</summary>
    /// <exception cref="EndOfStreamException">The stream ends before the buffer is full.</exception>
    public static void ReadExactly(Stream stream, long position, Span<byte> buffer)
    {
        stream.Position = position;
        stream.ReadExactly(buffer);
    }

    /// <summary>
    /// Reads up to <paramref name="count"/> bytes from the start of the stream;
    /// fewer when the stream is shorter.
    /// </summary>
    public static byte[] ReadStart(Stream stream, int count)
    {
        var buffer = new byte[(int)Math.Min(count, stream.Length)];
        ReadExactly(stream, 0, buffer);
        return buffer;
    }

    /// <summary>
    /// Reads a whole section. When it does not lie inside the file, fails with
    /// <paramref name="cause"/>. Checks <paramref name="cancellationToken"/>
    /// before every block of 1 MB.
    /// </summary>
    public static byte[] ReadSection(Stream stream, X3fSection section, CauseCode cause, CancellationToken cancellationToken = default)
    {
        if (section.Offset + section.Size > stream.Length || section.Size > Array.MaxLength)
            throw new ConversionException(cause, $"The section {section.Type} reaches beyond the end of the file.");

        const int BlockLength = 1 << 20;
        var buffer = new byte[section.Size];
        stream.Position = section.Offset;
        for (int start = 0; start < buffer.Length; start += BlockLength)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stream.ReadExactly(buffer, start, Math.Min(BlockLength, buffer.Length - start));
        }
        return buffer;
    }
}
