namespace MerrillConverter.Core.Tests.Helpers;

/// <summary>A decoded lossless JPEG stream with the values of its frame and scan headers.</summary>
internal sealed record LosslessJpegImage(
    byte FrameMarker, int Precision, int Width, int Height, int Components, int Predictor, int PointTransform,
    ushort[] Samples);

/// <summary>
/// Test helper (section 8 of the test concept): decoder for lossless JPEG
/// streams of ITU-T T.81, annex H, with Huffman coding, written after the
/// standard independently of the encoder of the library. It decodes what the
/// DNG needs: one frame (SOF3), one scan with all components interleaved,
/// sampling factors 1 x 1, predictor 1, no point transform, no restart
/// intervals. The samples are returned in pixel order.
/// </summary>
internal static class LosslessJpegDecoder
{
    public static LosslessJpegImage Decode(byte[] stream)
    {
        IReadOnlyList<JpegSegment> segments = JpegSegmentReader.Read(stream);
        var tables = new Dictionary<int, HuffmanDecoder>();
        JpegSegment? frame = null;
        JpegSegment? scan = null;

        foreach (JpegSegment segment in segments)
        {
            switch (segment.Marker)
            {
                case >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC:
                    if (frame is not null)
                        throw new InvalidDataException("More than one frame header.");
                    frame = segment;
                    break;
                case JpegSegmentReader.Dht:
                    ReadHuffmanTables(segment.Payload, tables);
                    break;
                case JpegSegmentReader.Sos:
                    if (scan is not null)
                        throw new InvalidDataException("More than one scan.");
                    if (frame is null)
                        throw new InvalidDataException("Scan before the frame header.");
                    scan = segment;
                    break;
                case 0xDD: // DRI
                    throw new NotSupportedException("Restart intervals are not supported.");
            }
        }
        if (frame is null || scan is null)
            throw new InvalidDataException("Frame header or scan is missing.");
        if (frame.Marker != 0xC3)
            throw new NotSupportedException($"Frame type 0x{frame.Marker:X2} is not lossless Huffman (0xC3).");

        // Frame header (B.2.2).
        byte[] f = frame.Payload;
        int precision = f[0];
        int height = (f[1] << 8) | f[2];
        int width = (f[3] << 8) | f[4];
        int components = f[5];
        if (f.Length != 6 + 3 * components || components < 1 || width < 1 || height < 1)
            throw new InvalidDataException("Invalid frame header.");
        if (precision is < 2 or > 16)
            throw new InvalidDataException($"Invalid precision {precision}.");
        var componentIds = new int[components];
        for (int c = 0; c < components; c++)
        {
            componentIds[c] = f[6 + 3 * c];
            if (f[7 + 3 * c] != 0x11)
                throw new NotSupportedException("Sampling factors other than 1 x 1 are not supported.");
        }

        // Scan header (B.2.3).
        byte[] s = scan.Payload;
        if (s[0] != components || s.Length != 4 + 2 * components)
            throw new NotSupportedException("The scan does not hold all components.");
        var componentTables = new HuffmanDecoder[components];
        for (int c = 0; c < components; c++)
        {
            if (s[1 + 2 * c] != componentIds[c])
                throw new InvalidDataException("Components of the scan are not in the order of the frame.");
            int tableId = s[2 + 2 * c] >> 4;
            componentTables[c] = tables.TryGetValue(tableId, out HuffmanDecoder? table)
                ? table
                : throw new InvalidDataException($"Huffman table {tableId} is missing.");
        }
        int predictor = s[1 + 2 * components];
        int end = s[2 + 2 * components];
        int pointTransform = s[3 + 2 * components] & 0x0F;
        if (end != 0 || (s[3 + 2 * components] >> 4) != 0)
            throw new InvalidDataException("Invalid scan header for the lossless process.");
        if (predictor != 1)
            throw new NotSupportedException($"Predictor {predictor} is not supported.");
        if (pointTransform != 0)
            throw new NotSupportedException("A point transform is not supported.");

        // Decoding (H.2): prediction, difference category, additional bits.
        var samples = new ushort[width * height * components];
        var bits = new BitReader(stream, scan.DataStart, scan.DataLength);
        int stride = width * components;
        int index = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                for (int c = 0; c < components; c++, index++)
                {
                    int predicted;
                    if (x == 0)
                        predicted = y == 0 ? 1 << (precision - 1) : samples[index - stride];
                    else
                        predicted = samples[index - components];

                    int category = componentTables[c].Decode(ref bits);
                    int difference = category switch
                    {
                        0 => 0,
                        16 => 32768,
                        > 16 => throw new InvalidDataException($"Invalid difference category {category}."),
                        _ => Extend(bits.Receive(category), category),
                    };
                    samples[index] = (ushort)(predicted + difference); // modulo 2^16
                }
            }
        }
        bits.CheckEnd();

        return new LosslessJpegImage(frame.Marker, precision, width, height, components, predictor, pointTransform, samples);
    }

    // F.2.2.1: a value below 2^(category - 1) stands for a negative difference.
    private static int Extend(int value, int category) =>
        value < 1 << (category - 1) ? value - (1 << category) + 1 : value;

    private static void ReadHuffmanTables(byte[] payload, Dictionary<int, HuffmanDecoder> tables)
    {
        int position = 0;
        while (position < payload.Length)
        {
            int tableClass = payload[position] >> 4, id = payload[position] & 0x0F;
            if (tableClass != 0 || id > 3)
                throw new InvalidDataException("Invalid Huffman table class or identifier.");
            var counts = payload.AsSpan(position + 1, 16).ToArray();
            int total = counts.Sum(b => b);
            var values = payload.AsSpan(position + 17, total).ToArray();
            tables[id] = new HuffmanDecoder(counts, values);
            position += 17 + total;
        }
    }

    /// <summary>Decoding of Huffman codes after F.2.2.3 (MINCODE, MAXCODE, VALPTR).</summary>
    private sealed class HuffmanDecoder
    {
        private readonly int[] minCode = new int[17];
        private readonly int[] maxCode = new int[17];
        private readonly int[] valuePointer = new int[17];
        private readonly byte[] values;

        public HuffmanDecoder(byte[] counts, byte[] values)
        {
            this.values = values;
            int code = 0, k = 0;
            for (int length = 1; length <= 16; length++)
            {
                int count = counts[length - 1];
                valuePointer[length] = k;
                minCode[length] = code;
                code += count;
                k += count;
                maxCode[length] = count == 0 ? -1 : code - 1;
                if (code > 1 << length)
                    throw new InvalidDataException("The Huffman table has too many codes.");
                code <<= 1;
            }
        }

        public int Decode(ref BitReader bits)
        {
            int code = bits.ReadBit();
            for (int length = 1; length <= 16; length++)
            {
                if (code <= maxCode[length])
                    return values[valuePointer[length] + code - minCode[length]];
                code = (code << 1) | bits.ReadBit();
            }
            throw new InvalidDataException("Invalid Huffman code.");
        }
    }

    /// <summary>Reads the entropy-coded data bit by bit and drops the stuffed zero bytes.</summary>
    private struct BitReader(byte[] stream, int start, int length)
    {
        private readonly int end = start + length;
        private int position = start;
        private int current;
        private int remaining;

        public int ReadBit()
        {
            if (remaining == 0)
            {
                if (position >= end)
                    throw new InvalidDataException("The entropy-coded data end too early.");
                current = stream[position++];
                if (current == 0xFF)
                {
                    if (position >= end || stream[position] != 0)
                        throw new InvalidDataException("0xFF without stuffed zero byte.");
                    position++;
                }
                remaining = 8;
            }
            remaining--;
            return (current >> remaining) & 1;
        }

        public int Receive(int count)
        {
            int value = 0;
            for (int i = 0; i < count; i++)
                value = (value << 1) | ReadBit();
            return value;
        }

        /// <summary>All data are used; the bits left in the last byte are 1-bits.</summary>
        public readonly void CheckEnd()
        {
            if (position != end)
                throw new InvalidDataException("Entropy-coded data are left over.");
            int fill = (1 << remaining) - 1;
            if ((current & fill) != fill)
                throw new InvalidDataException("The last byte is not filled with 1-bits.");
        }
    }
}
