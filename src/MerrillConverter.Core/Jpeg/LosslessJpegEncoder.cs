using System.Numerics;

namespace MerrillConverter.Core.Jpeg;

/// <summary>
/// Lossless JPEG encoder for the raw image (ITU-T T.81, annex H, with Huffman
/// coding): precision 16 bits, predictor 1 (left neighbour), no point
/// transform, one Huffman table per component built for the data of the
/// stream (SRS-DNG-005). The raw image is divided into strips of 64 rows;
/// each strip is a stream of its own.
/// </summary>
/// <remarks>
/// The samples are 16-bit values in pixel order: row after row, pixel after
/// pixel, the components of a pixel next to each other (section 8.1 of the
/// architecture documentation).
/// </remarks>
public static class LosslessJpegEncoder
{
    /// <summary>Rows of the raw image per strip (SRS-DNG-005).</summary>
    public const int RowsPerStrip = 64;

    private const int Precision = 16;
    private const int Predictor = 1;

    // Difference categories (bit counts) 0 to 16 of a 16-bit difference.
    private const int Categories = 17;

    /// <summary>Number of strips of an image of <paramref name="height"/> rows.</summary>
    public static int GetStripCount(int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        return (height + RowsPerStrip - 1) / RowsPerStrip;
    }

    /// <summary>
    /// Divides an image into strips of <see cref="RowsPerStrip"/> rows, the last
    /// one shorter if the height is no multiple of it, and encodes each strip as
    /// one lossless JPEG stream. The strips are encoded in parallel.
    /// </summary>
    /// <param name="samples">The samples of the whole image, <c>width * height * components</c> values in pixel order.</param>
    /// <param name="width">Pixels per row, 1 to 65535.</param>
    /// <param name="height">Rows, at least 1.</param>
    /// <param name="components">Samples per pixel, 1 to 4.</param>
    /// <param name="cancellationToken">Cancels the encoding with an <see cref="OperationCanceledException"/>.</param>
    /// <returns>The streams of the strips, from the top of the image down.</returns>
    public static byte[][] EncodeStrips(
        ReadOnlyMemory<ushort> samples, int width, int height, int components, CancellationToken cancellationToken)
    {
        CheckArguments(samples.Length, width, height, components, int.MaxValue);

        int stride = width * components;
        var strips = new byte[GetStripCount(height)][];
        var options = new ParallelOptions { CancellationToken = cancellationToken };
        Parallel.For(0, strips.Length, options, strip =>
        {
            int firstRow = strip * RowsPerStrip;
            int rows = Math.Min(RowsPerStrip, height - firstRow);
            strips[strip] = EncodeStrip(samples.Span.Slice(firstRow * stride, rows * stride), width, rows, components);
        });
        return strips;
    }

    /// <summary>Encodes an image as one lossless JPEG stream.</summary>
    /// <param name="samples"><c>width * height * components</c> values in pixel order.</param>
    /// <param name="width">Pixels per row, 1 to 65535.</param>
    /// <param name="height">Rows, 1 to 65535.</param>
    /// <param name="components">Samples per pixel, 1 to 4.</param>
    public static byte[] EncodeStrip(ReadOnlySpan<ushort> samples, int width, int height, int components)
    {
        CheckArguments(samples.Length, width, height, components, ushort.MaxValue);
        int stride = width * components;

        // Pass 1: how often each difference category occurs per component.
        Span<int> frequencies = stackalloc int[components * Categories];
        frequencies.Clear();
        for (int row = 0; row < height; row++)
        {
            ReadOnlySpan<ushort> current = samples.Slice(row * stride, stride);
            for (int c = 0; c < components; c++)
                frequencies[c * Categories + Category(Difference(samples, current, row, stride, c))]++;
            for (int i = components; i < stride; i += components)
                for (int c = 0; c < components; c++)
                    frequencies[c * Categories + Category((short)(current[i + c] - current[i + c - components]))]++;
        }

        var tables = new HuffmanTable[components];
        var codes = new uint[components * Categories];
        var lengths = new int[components * Categories];
        long totalBits = 0;
        for (int c = 0; c < components; c++)
        {
            tables[c] = HuffmanTable.Create(frequencies.Slice(c * Categories, Categories));
            for (int n = 0; n < Categories; n++)
            {
                codes[c * Categories + n] = tables[c].Codes[n];
                lengths[c * Categories + n] = tables[c].Lengths[n];
                // Category n has n additional bits, except 16, which has none (H.1.2.2).
                totalBits += (long)frequencies[c * Categories + n] * (tables[c].Lengths[n] + (n & 15));
            }
        }

        // Room for the data, some stuffed bytes and the reserve of one row (below);
        // more is added if needed.
        long dataBytes = totalBits / 8 + 1;
        int rowReserve = stride * 8 + 16;
        var output = new JpegStreamWriter(
            (int)Math.Min(int.MaxValue / 2, dataBytes + dataBytes / 32 + rowReserve + 1024));
        WriteHeader(output, tables, width, height, components);

        // Pass 2: each difference as the code of its category followed by the
        // category's number of bits (H.1.2.2 and F.1.2.1).
        for (int row = 0; row < height; row++)
        {
            // At most 32 bits per sample, each byte possibly followed by a stuffed byte.
            output.EnsureCapacity(rowReserve);
            ReadOnlySpan<ushort> current = samples.Slice(row * stride, stride);
            for (int c = 0; c < components; c++)
                Put(output, codes, lengths, c * Categories, Difference(samples, current, row, stride, c));
            for (int i = components; i < stride; i += components)
                for (int c = 0; c < components; c++)
                    Put(output, codes, lengths, c * Categories, (short)(current[i + c] - current[i + c - components]));
        }
        output.FlushBits();
        output.WriteMarker(0xD9); // EOI
        return output.ToArray();
    }

    private static void CheckArguments(int sampleCount, int width, int height, int components, int maxHeight)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, ushort.MaxValue);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, maxHeight);
        ArgumentOutOfRangeException.ThrowIfLessThan(components, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(components, 4);
        if ((long)width * height * components != sampleCount)
            throw new ArgumentException("The number of samples is not width * height * components.", "samples");
    }

    private static void WriteHeader(JpegStreamWriter output, HuffmanTable[] tables, int width, int height, int components)
    {
        output.WriteMarker(0xD8); // SOI

        // Frame header of the lossless process (SOF3, B.2.2).
        output.WriteSegmentStart(0xC3, 6 + 3 * components);
        output.WriteByte(Precision);
        output.WriteUInt16(height);
        output.WriteUInt16(width);
        output.WriteByte(components);
        for (int c = 0; c < components; c++)
        {
            output.WriteByte(c + 1); // component identifier
            output.WriteByte(0x11);  // sampling factors 1 x 1
            output.WriteByte(0);     // no quantisation table in the lossless process
        }

        for (int c = 0; c < components; c++)
            tables[c].WriteSegment(output, 0, c);

        // Scan header (SOS, B.2.3): all components, predictor, no point transform.
        output.WriteSegmentStart(0xDA, 4 + 2 * components);
        output.WriteByte(components);
        for (int c = 0; c < components; c++)
        {
            output.WriteByte(c + 1);
            output.WriteByte(c << 4); // Huffman table c
        }
        output.WriteByte(Predictor);
        output.WriteByte(0);
        output.WriteByte(0);
    }

    /// <summary>
    /// Difference of the first sample of a row to its prediction: 2^15 in the
    /// first row, the sample above in every other row (H.1.2.1).
    /// </summary>
    private static short Difference(ReadOnlySpan<ushort> samples, ReadOnlySpan<ushort> current, int row, int stride, int c)
    {
        int predicted = row == 0 ? 1 << (Precision - 1) : samples[(row - 1) * stride + c];
        return (short)(current[c] - predicted); // modulo 2^16
    }

    private static int Category(int difference) =>
        32 - BitOperations.LeadingZeroCount((uint)Math.Abs(difference)); // -32768 has category 16

    private static void Put(JpegStreamWriter output, uint[] codes, int[] lengths, int table, int difference)
    {
        int category = Category(difference);

        // The category's number of additional bits: none for 0 and 16. A
        // negative difference is sent as difference - 1 in these bits (F.1.2.1.1).
        int extraBits = category & 15;
        uint extra = (uint)(difference + (difference >> 31)) & ((1u << extraBits) - 1);
        output.WriteBits((codes[table + category] << extraBits) | extra, lengths[table + category] + extraBits);
    }
}
