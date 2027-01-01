using System.Buffers.Binary;

namespace MerrillConverter.Core.X3f;

/// <summary>
/// Decodes the raw image of the Merrill raw format without loss (SRS-X3F-007),
/// in any stored size (SRS-X3F-008).
/// </summary>
/// <remarks>
/// Layout of the image section: a header of 28 bytes (identifier <c>SECi</c>,
/// version, type at byte 8, format at byte 12, columns at byte 16, rows at
/// byte 20, row length), then three start values of 16 bits, one per layer,
/// and 16 unused bits, the Huffman table, the lengths of the three layers in
/// bytes (32 bits each) and the three layers, each compressed on its own. Each
/// layer starts at a multiple of 16 bytes from the start of the first one.
/// </remarks>
internal static class RawImageDecoder
{
    /// <summary>Length of the header of an image section.</summary>
    public const int SectionHeaderLength = 28;

    private const int Layers = 3;

    /// <summary>Decodes the image of an image section.</summary>
    /// <param name="section">The image section.</param>
    /// <param name="cancellationToken">Checked once per decoded row of each layer.</param>
    /// <exception cref="ConversionException">The image cannot be decoded, with the cause <see cref="CauseCode.RawImageMissing"/>.</exception>
    /// <exception cref="OperationCanceledException">The decoding was cancelled.</exception>
    public static RawImage Decode(byte[] section, CancellationToken cancellationToken)
    {
        try
        {
            return DecodeSection(section, cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
        {
            throw new ConversionException(CauseCode.RawImageMissing, "The raw image cannot be decoded: " + exception.Message, exception);
        }
        catch (AggregateException exception) when (exception.InnerException is InvalidDataException or ArgumentException)
        {
            var inner = exception.InnerException;
            throw new ConversionException(CauseCode.RawImageMissing, "The raw image cannot be decoded: " + inner.Message, inner);
        }
    }

    private static RawImage DecodeSection(byte[] section, CancellationToken cancellationToken)
    {
        var span = section.AsSpan();
        int width = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(span[16..]), int.MaxValue);
        int height = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(span[20..]), int.MaxValue);
        if (width == 0 || height == 0 || (long)width * height * Layers > Array.MaxLength)
            throw new InvalidDataException($"The size {width} x {height} of the raw image is not valid.");

        int position = SectionHeaderLength;
        var seeds = new int[Layers];
        for (int layer = 0; layer < Layers; layer++)
            seeds[layer] = BinaryPrimitives.ReadUInt16LittleEndian(span[(position + 2 * layer)..]);
        position += 8;

        ushort[] lookup = TrueDecoder.BuildLookup(span[position..], out int tableLength);
        position += tableLength;

        var starts = new long[Layers];
        var lengths = new long[Layers];
        long start = position + 4 * Layers;
        for (int layer = 0; layer < Layers; layer++)
        {
            lengths[layer] = BinaryPrimitives.ReadUInt32LittleEndian(span[(position + 4 * layer)..]);
            starts[layer] = start;
            start += (lengths[layer] + 15) / 16 * 16;
        }
        if (starts[Layers - 1] + lengths[Layers - 1] > section.Length)
            throw new InvalidDataException("The layers of the raw image reach beyond the end of the section.");

        // Every value takes at least one bit. A damaged size is recognised
        // here, before gigabytes are allocated for it.
        if ((long)width * height > 8 * lengths.Min())
            throw new InvalidDataException($"The layers of the raw image are too short for {width} x {height} values.");

        var image = new RawImage(width, height);
        // With the token in the options, a cancel ends the loop with a single
        // OperationCanceledException instead of an AggregateException.
        var options = new ParallelOptions { CancellationToken = cancellationToken };
        Parallel.For(0, Layers, options, layer =>
        {
            var data = section.AsSpan((int)starts[layer], (int)lengths[layer]);
            var sink = new LayerSink(image.Data, layer, width, cancellationToken);
            long used = TrueDecoder.Decode(data, lookup, seeds[layer], width, (long)width * height, ref sink);
            // The compressed data of a layer end exactly with its length. A
            // layer that needs more or fewer bytes is damaged.
            if (used != data.Length)
                throw new InvalidDataException($"Layer {layer} of the raw image takes {used} bytes instead of {data.Length}.");
        });
        return image;
    }

    /// <summary>Writes the decoded rows of one layer into the image; checks the cancellation signal per row.</summary>
    private readonly struct LayerSink(ushort[] data, int layer, int width, CancellationToken cancellationToken) : TrueDecoder.IRowSink
    {
        public void Write(int y, ReadOnlySpan<int> row)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var target = data.AsSpan((y * width) * Layers + layer);
            for (int x = 0; x < row.Length; x++)
            {
                int value = row[x];
                if ((uint)value > ushort.MaxValue)
                    throw new InvalidDataException($"Layer value {value} out of range at column {x}, row {y}.");
                target[x * Layers] = (ushort)value;
            }
        }
    }
}
