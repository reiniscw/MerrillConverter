using System.Numerics;

namespace MerrillConverter.Core.Jpeg;

/// <summary>
/// Baseline JPEG encoder for the JPEG preview image (SRS-PRV-011): JFIF
/// header, 8 bits per sample, YCbCr without chroma subsampling in one
/// interleaved scan, quantisation tables of annex K of ITU-T T.81 multiplied
/// by 0.2, Huffman tables built for the image (annex K.2).
/// </summary>
public static class BaselineJpegEncoder
{
    private const int Components = 3;

    // Position in the 8 x 8 block (row * 8 + column) of each step of the zig-zag sequence (figure A.6).
    private static readonly byte[] ZigZag =
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5,
        12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
        58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    // Tables K.1 (luminance) and K.2 (chrominance) in the order of the block.
    private static readonly byte[] LuminanceBase =
    [
        16, 11, 10, 16, 24, 40, 51, 61,
        12, 12, 14, 19, 26, 58, 60, 55,
        14, 13, 16, 24, 40, 57, 69, 56,
        14, 17, 22, 29, 51, 87, 80, 62,
        18, 22, 37, 56, 68, 109, 103, 77,
        24, 35, 55, 64, 81, 104, 113, 92,
        49, 64, 78, 87, 103, 121, 120, 101,
        72, 92, 95, 98, 112, 100, 103, 99,
    ];

    private static readonly byte[] ChrominanceBase =
    [
        17, 18, 24, 47, 99, 99, 99, 99,
        18, 21, 26, 66, 99, 99, 99, 99,
        24, 26, 56, 99, 99, 99, 99, 99,
        47, 66, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99,
    ];

    // Quantisation tables 0 (Y) and 1 (Cb, Cr) in the order of the block.
    private static readonly byte[][] Quantisation = [Scale(LuminanceBase), Scale(ChrominanceBase)];

    // Basis of the cosine transform (A.3.3): Basis[u * 8 + x] = C(u) / 2 * cos((2x + 1) u pi / 16).
    private static readonly double[] Basis = CreateBasis();

    /// <summary>Encodes an 8-bit RGB image as a baseline JPEG stream.</summary>
    /// <param name="rgb">Red, green and blue of each pixel, row after row; <c>width * height * 3</c> values.</param>
    /// <param name="width">Pixels per row, 1 to 65535.</param>
    /// <param name="height">Rows, 1 to 65535.</param>
    public static byte[] Encode(ReadOnlySpan<byte> rgb, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, ushort.MaxValue);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, ushort.MaxValue);
        if ((long)width * height * Components != rgb.Length)
            throw new ArgumentException("The number of values is not width * height * 3.", nameof(rgb));

        short[] coefficients = Transform(rgb, width, height);

        // Table 0 codes Y, table 1 codes Cb and Cr; DC categories 0 to 11, AC symbols 0 to 255.
        var counter = new SymbolCounter
        {
            Dc = [new int[12], new int[12]],
            Ac = [new int[256], new int[256]],
        };
        CodeBlocks(coefficients, ref counter);
        var writer = new SymbolWriter
        {
            Dc = [HuffmanTable.Create(counter.Dc[0]), HuffmanTable.Create(counter.Dc[1])],
            Ac = [HuffmanTable.Create(counter.Ac[0]), HuffmanTable.Create(counter.Ac[1])],
            Output = new JpegStreamWriter(coefficients.Length / 4 + 1024),
        };

        WriteHeader(writer, width, height);
        CodeBlocks(coefficients, ref writer);
        writer.Output.FlushBits();
        writer.Output.WriteMarker(0xD9); // EOI
        return writer.Output.ToArray();
    }

    private static byte[] Scale(byte[] values)
    {
        // Multiplied by 0.2 and rounded (SRS-PRV-011); no product lies exactly halfway.
        var scaled = new byte[64];
        for (int i = 0; i < 64; i++)
            scaled[i] = (byte)((values[i] * 2 + 5) / 10);
        return scaled;
    }

    private static double[] CreateBasis()
    {
        var basis = new double[64];
        for (int u = 0; u < 8; u++)
            for (int x = 0; x < 8; x++)
                basis[u * 8 + x] = (u == 0 ? Math.Sqrt(0.125) : 0.5) * Math.Cos((2 * x + 1) * u * Math.PI / 16);
        return basis;
    }

    /// <summary>
    /// Converts the image block by block to level-shifted YCbCr (JFIF),
    /// transforms and quantises it. The result holds the blocks in the order
    /// of the scan, Y, Cb and Cr of each block position, each block in zig-zag
    /// order. Beyond the right and bottom edge the last column and row are
    /// repeated.
    /// </summary>
    private static short[] Transform(ReadOnlySpan<byte> rgb, int width, int height)
    {
        int blockColumns = (width + 7) / 8, blockRows = (height + 7) / 8;
        var coefficients = new short[blockColumns * blockRows * Components * 64];
        Span<double> samples = stackalloc double[Components * 64];
        Span<double> rows = stackalloc double[64];
        Span<double> reciprocal = stackalloc double[2 * 64];
        for (int i = 0; i < 64; i++)
        {
            reciprocal[i] = 1.0 / Quantisation[0][i];
            reciprocal[64 + i] = 1.0 / Quantisation[1][i];
        }

        int target = 0;
        for (int blockRow = 0; blockRow < blockRows; blockRow++)
        {
            for (int blockColumn = 0; blockColumn < blockColumns; blockColumn++)
            {
                for (int y = 0; y < 8; y++)
                {
                    int row = Math.Min(blockRow * 8 + y, height - 1) * width;
                    for (int x = 0; x < 8; x++)
                    {
                        int i = (row + Math.Min(blockColumn * 8 + x, width - 1)) * Components;
                        double r = rgb[i], g = rgb[i + 1], b = rgb[i + 2];
                        int o = y * 8 + x;
                        samples[o] = 0.299 * r + 0.587 * g + 0.114 * b - 128;
                        samples[64 + o] = -0.168736 * r - 0.331264 * g + 0.5 * b;
                        samples[128 + o] = 0.5 * r - 0.418688 * g - 0.081312 * b;
                    }
                }

                for (int c = 0; c < Components; c++)
                {
                    ReadOnlySpan<double> block = samples.Slice(c * 64, 64);
                    for (int y = 0; y < 8; y++)
                    {
                        for (int u = 0; u < 8; u++)
                        {
                            double sum = 0;
                            for (int x = 0; x < 8; x++)
                                sum += Basis[u * 8 + x] * block[y * 8 + x];
                            rows[y * 8 + u] = sum;
                        }
                    }

                    ReadOnlySpan<double> scale = reciprocal.Slice(c == 0 ? 0 : 64, 64);
                    for (int k = 0; k < 64; k++)
                    {
                        int position = ZigZag[k], v = position >> 3, u = position & 7;
                        double sum = 0;
                        for (int y = 0; y < 8; y++)
                            sum += Basis[v * 8 + y] * rows[y * 8 + u];
                        coefficients[target + k] = (short)Math.Round(sum * scale[position]);
                    }
                    target += 64;
                }
            }
        }
        return coefficients;
    }

    private static void WriteHeader(SymbolWriter writer, int width, int height)
    {
        JpegStreamWriter output = writer.Output;
        output.WriteMarker(0xD8); // SOI

        // JFIF APP0 segment: version 1.01, no units, pixel aspect ratio 1:1, no thumbnail.
        output.WriteSegmentStart(0xE0, 14);
        output.WriteBytes("JFIF\0"u8);
        output.WriteBytes([1, 1, 0, 0, 1, 0, 1, 0, 0]);

        for (int t = 0; t < 2; t++)
        {
            output.WriteSegmentStart(0xDB, 65); // DQT, 8-bit values
            output.WriteByte(t);
            for (int k = 0; k < 64; k++)
                output.WriteByte(Quantisation[t][ZigZag[k]]);
        }

        output.WriteSegmentStart(0xC0, 6 + 3 * Components); // SOF0, baseline
        output.WriteByte(8);
        output.WriteUInt16(height);
        output.WriteUInt16(width);
        output.WriteByte(Components);
        for (int c = 0; c < Components; c++)
        {
            output.WriteByte(c + 1);          // Y, Cb, Cr
            output.WriteByte(0x11);           // no subsampling
            output.WriteByte(c == 0 ? 0 : 1); // quantisation table
        }

        for (int t = 0; t < 2; t++)
        {
            writer.Dc[t].WriteSegment(output, 0, t);
            writer.Ac[t].WriteSegment(output, 1, t);
        }

        output.WriteSegmentStart(0xDA, 4 + 2 * Components); // SOS
        output.WriteByte(Components);
        for (int c = 0; c < Components; c++)
        {
            output.WriteByte(c + 1);
            output.WriteByte(c == 0 ? 0x00 : 0x11); // DC and AC table
        }
        output.WriteByte(0);  // first coefficient
        output.WriteByte(63); // last coefficient
        output.WriteByte(0);  // no successive approximation
    }

    /// <summary>
    /// Goes through the blocks in the order of the scan and hands every symbol
    /// to the sink (F.1.2): for the DC coefficient the category of its
    /// difference to the previous block of the component, for the AC
    /// coefficients the run of zeros and the category of the next non-zero
    /// coefficient, 0xF0 for sixteen zeros, 0x00 for the end of the block.
    /// </summary>
    private static void CodeBlocks<TSink>(short[] coefficients, ref TSink sink)
        where TSink : struct, ISymbolSink
    {
        Span<int> previous = stackalloc int[Components];
        previous.Clear();
        int component = 0;
        for (int o = 0; o < coefficients.Length; o += 64)
        {
            int table = component == 0 ? 0 : 1;
            sink.BeginBlock();

            int difference = coefficients[o] - previous[component];
            previous[component] = coefficients[o];
            int category = Category(difference);
            sink.Put(table, true, category, Bits(difference, category), category);

            int zeros = 0;
            for (int k = 1; k < 64; k++)
            {
                int value = coefficients[o + k];
                if (value == 0)
                {
                    zeros++;
                    continue;
                }
                for (; zeros > 15; zeros -= 16)
                    sink.Put(table, false, 0xF0, 0, 0);
                category = Category(value);
                sink.Put(table, false, (zeros << 4) | category, Bits(value, category), category);
                zeros = 0;
            }
            if (zeros > 0)
                sink.Put(table, false, 0x00, 0, 0);

            component = component == Components - 1 ? 0 : component + 1;
        }
    }

    private static int Category(int value) => 32 - BitOperations.LeadingZeroCount((uint)Math.Abs(value));

    // A negative value is sent as value - 1 in its category's bits (F.1.2.1.1).
    private static uint Bits(int value, int category) =>
        (uint)(value >= 0 ? value : value - 1) & ((1u << category) - 1);

    private interface ISymbolSink
    {
        void BeginBlock();

        void Put(int table, bool dc, int symbol, uint bits, int bitCount);
    }

    private struct SymbolCounter : ISymbolSink
    {
        public int[][] Dc;
        public int[][] Ac;

        public readonly void BeginBlock()
        {
        }

        public readonly void Put(int table, bool dc, int symbol, uint bits, int bitCount) =>
            (dc ? Dc : Ac)[table][symbol]++;
    }

    private struct SymbolWriter : ISymbolSink
    {
        public HuffmanTable[] Dc;
        public HuffmanTable[] Ac;
        public JpegStreamWriter Output;

        // At most 64 symbols of up to 16 + 11 bits per block, each byte possibly stuffed.
        public readonly void BeginBlock() => Output.EnsureCapacity(64 * 8 + 16);

        public readonly void Put(int table, bool dc, int symbol, uint bits, int bitCount)
        {
            HuffmanTable huffman = (dc ? Dc : Ac)[table];
            Output.WriteBits((huffman.Codes[symbol] << bitCount) | bits, huffman.Lengths[symbol] + bitCount);
        }
    }
}
