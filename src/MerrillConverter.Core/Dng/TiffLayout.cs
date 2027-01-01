using System.Buffers.Binary;

namespace MerrillConverter.Core.Dng;

/// <summary>
/// Lays out a little-endian TIFF file: the blocks after the 8-byte header in
/// the order in which they are added, each starting at an even position.
/// Because a block is placed when it is added, an image directory can refer
/// to every block added before it; the first image directory is therefore
/// added last. Nothing is written before <see cref="WriteTo"/>, which writes
/// the header with the position of the first image directory and then the
/// blocks, from the start of the file to its end. The block of an additional
/// colour profile has the same structure (<see cref="ToProfileBlock"/>).
/// </summary>
internal sealed class TiffLayout
{
    private const int HeaderLength = 8;
    private const ushort TiffIdentifier = 42;

    /// <summary>The identifier of a colour profile in the place of the 42 of TIFF (DNG specification, <c>ExtraCameraProfiles</c>).</summary>
    private const ushort ProfileIdentifier = 0x4352;

    private static readonly byte[] Padding = [0];

    private readonly List<ReadOnlyMemory<byte>> _blocks = [];

    /// <summary>Length of the file so far, in bytes.</summary>
    public long Length { get; private set; } = HeaderLength;

    /// <summary>Places a block of data (the block is not copied) and returns its position.</summary>
    /// <exception cref="IOException">The file would grow beyond the 4 GB that TIFF can address.</exception>
    public uint Add(ReadOnlyMemory<byte> data)
    {
        if ((Length & 1) != 0) Append(Padding);
        uint position = Position(Length);
        Append(data);
        return position;
    }

    /// <summary>
    /// Places an image directory without a following directory: first the
    /// values longer than four bytes, then the directory with its entries in
    /// ascending order of their tags. Returns the position of the directory.
    /// </summary>
    public uint AddDirectory(IEnumerable<TiffEntry> entries)
    {
        TiffEntry[] sorted = [.. entries.OrderBy(entry => entry.Tag)];
        for (int i = 1; i < sorted.Length; i++)
        {
            if (sorted[i].Tag == sorted[i - 1].Tag)
                throw new InvalidOperationException($"The tag {sorted[i].Tag} occurs more than once in an image directory.");
        }

        var valuePositions = new uint[sorted.Length];
        for (int i = 0; i < sorted.Length; i++)
        {
            if (sorted[i].Value.Length > 4) valuePositions[i] = Add(sorted[i].Value);
        }

        var directory = new byte[2 + 12 * sorted.Length + 4];
        BinaryPrimitives.WriteUInt16LittleEndian(directory, checked((ushort)sorted.Length));
        for (int i = 0; i < sorted.Length; i++)
        {
            TiffEntry entry = sorted[i];
            Span<byte> slot = directory.AsSpan(2 + 12 * i, 12);
            BinaryPrimitives.WriteUInt16LittleEndian(slot, entry.Tag);
            BinaryPrimitives.WriteUInt16LittleEndian(slot[2..], (ushort)entry.Type);
            BinaryPrimitives.WriteUInt32LittleEndian(slot[4..], (uint)entry.Count);
            if (entry.Value.Length > 4) BinaryPrimitives.WriteUInt32LittleEndian(slot[8..], valuePositions[i]);
            else entry.Value.CopyTo(slot[8..]);
        }
        // The last four bytes stay 0: no following directory.
        return Add(directory);
    }

    /// <summary>
    /// Writes the header, which points to <paramref name="firstDirectory"/>,
    /// and all blocks. The cancellation signal is checked before each block.
    /// </summary>
    public void WriteTo(Stream stream, uint firstDirectory, CancellationToken cancellationToken) =>
        WriteTo(stream, TiffIdentifier, firstDirectory, cancellationToken);

    /// <summary>
    /// The block of a colour profile for <c>ExtraCameraProfiles</c>: built like
    /// a TIFF file with one image directory, but with an identifier of its own;
    /// all positions in it count from the beginning of the block.
    /// </summary>
    public static byte[] ToProfileBlock(IEnumerable<TiffEntry> entries)
    {
        var layout = new TiffLayout();
        uint directory = layout.AddDirectory(entries);
        using var block = new MemoryStream();
        layout.WriteTo(block, ProfileIdentifier, directory, CancellationToken.None);
        return block.ToArray();
    }

    private void WriteTo(Stream stream, ushort identifier, uint firstDirectory, CancellationToken cancellationToken)
    {
        Span<byte> header = stackalloc byte[HeaderLength];
        header[0] = (byte)'I';
        header[1] = (byte)'I';
        BinaryPrimitives.WriteUInt16LittleEndian(header[2..], identifier);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], firstDirectory);
        stream.Write(header);

        foreach (ReadOnlyMemory<byte> block in _blocks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stream.Write(block.Span);
        }
    }

    private void Append(ReadOnlyMemory<byte> data)
    {
        Position(Length + data.Length);
        _blocks.Add(data);
        Length += data.Length;
    }

    private static uint Position(long position) =>
        position <= uint.MaxValue ? (uint)position : throw new IOException("The DNG file would be larger than 4 GB.");
}
