// Feasibility prototype - not production code.
//
// Ordinary (baseline) JPEG for the preview image in the DNG: 8 bits, YCbCr
// without colour subsampling, Huffman codes built for the image.
// Own implementation after the standard (ITU-T T.81) and JFIF.

using System.Buffers.Binary;
using System.Numerics;

namespace MerrillProto;

internal static class BaselineJpeg
{
    // Position in the 8x8 block for each step of the zigzag sequence.
    private static readonly byte[] ZigZag =
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21,
        28, 35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61,
        54, 47, 55, 62, 63,
    ];

    // Quantisation tables of the standard (annex K.1) for brightness and colour.
    private static readonly byte[] LumaBase =
    [
        16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55, 14, 13, 16, 24, 40, 57, 69, 56,
        14, 17, 22, 29, 51, 87, 80, 62, 18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92,
        49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
    ];
    private static readonly byte[] ChromaBase =
    [
        17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99, 24, 26, 56, 99, 99, 99, 99, 99,
        47, 66, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
    ];

    // Cosine transform of eight values: Transform[u * 8 + x].
    private static readonly double[] Transform = BuildTransform();

    private static double[] BuildTransform()
    {
        var t = new double[64];
        for (int u = 0; u < 8; u++)
            for (int x = 0; x < 8; x++)
                t[u * 8 + x] = (u == 0 ? Math.Sqrt(0.125) : 0.5) * Math.Cos((2 * x + 1) * u * Math.PI / 16);
        return t;
    }

    /// <summary>Encodes an sRGB image. Quality 1..100 scales the quantisation as usual for JPEG.</summary>
    public static byte[] Encode(RgbImage image, int quality)
    {
        int width = image.Width, height = image.Height;
        int blockColumns = (width + 7) / 8, blockRows = (height + 7) / 8;

        int scale = quality < 50 ? 5000 / quality : 200 - 2 * quality;
        var quantisation = new int[2][];
        for (int t = 0; t < 2; t++)
        {
            byte[] source = t == 0 ? LumaBase : ChromaBase;
            quantisation[t] = new int[64];
            for (int i = 0; i < 64; i++) quantisation[t][i] = Math.Clamp((source[i] * scale + 50) / 100, 1, 255);
        }

        // Step 1: transform and quantise. The coefficients of each block are
        // kept in zigzag order; the blocks follow each other as in the file:
        // brightness, blue difference, red difference for each position.
        var coefficients = new short[blockColumns * blockRows * 3 * 64];
        Parallel.For(0, blockRows, blockRow =>
        {
            Span<double> samples = stackalloc double[3 * 64];
            Span<double> rows = stackalloc double[64];
            for (int blockColumn = 0; blockColumn < blockColumns; blockColumn++)
            {
                for (int y = 0; y < 8; y++)
                    for (int x = 0; x < 8; x++)
                    {
                        // Beyond the edge the last row and column are repeated.
                        int py = Math.Min(blockRow * 8 + y, height - 1), px = Math.Min(blockColumn * 8 + x, width - 1);
                        int i = (py * width + px) * 3;
                        double r = image.Data[i], g = image.Data[i + 1], b = image.Data[i + 2];
                        int o = y * 8 + x;
                        samples[o] = 0.299 * r + 0.587 * g + 0.114 * b - 128;
                        samples[64 + o] = -0.168736 * r - 0.331264 * g + 0.5 * b;
                        samples[128 + o] = 0.5 * r - 0.418688 * g - 0.081312 * b;
                    }

                for (int c = 0; c < 3; c++)
                {
                    var block = samples.Slice(c * 64, 64);
                    for (int y = 0; y < 8; y++)
                        for (int u = 0; u < 8; u++)
                        {
                            double sum = 0;
                            for (int x = 0; x < 8; x++) sum += Transform[u * 8 + x] * block[y * 8 + x];
                            rows[y * 8 + u] = sum;
                        }

                    int[] q = quantisation[c == 0 ? 0 : 1];
                    int target = ((blockRow * blockColumns + blockColumn) * 3 + c) * 64;
                    for (int k = 0; k < 64; k++)
                    {
                        int v = ZigZag[k] / 8, u = ZigZag[k] % 8;
                        double sum = 0;
                        for (int y = 0; y < 8; y++) sum += Transform[v * 8 + y] * rows[y * 8 + u];
                        coefficients[target + k] = (short)Math.Round(sum / q[ZigZag[k]]);
                    }
                }
            }
        });

        // Step 2: count the symbols and build the Huffman codes. Table 0 is
        // for brightness, table 1 for the two colour differences.
        var dcFrequency = new[] { new int[12], new int[12] };
        var acFrequency = new[] { new int[256], new int[256] };
        Walk(coefficients, (table, isDc, symbol, _, _) => (isDc ? dcFrequency : acFrequency)[table][symbol]++);
        var dc = new[] { JpegHuffman.Create(dcFrequency[0]), JpegHuffman.Create(dcFrequency[1]) };
        var ac = new[] { JpegHuffman.Create(acFrequency[0]), JpegHuffman.Create(acFrequency[1]) };

        // Step 3: write the file.
        var output = new List<byte>(width * height / 2);
        Span<byte> segment = stackalloc byte[300];

        output.AddRange([0xff, 0xd8]);                                              // start of image
        output.AddRange([0xff, 0xe0, 0, 16, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0]);

        for (int t = 0; t < 2; t++)
        {
            output.AddRange([0xff, 0xdb, 0, 67, (byte)t]);                          // quantisation table
            for (int k = 0; k < 64; k++) output.Add((byte)quantisation[t][ZigZag[k]]);
        }

        output.AddRange([0xff, 0xc0, 0, 17, 8]);                                    // frame, baseline
        BinaryPrimitives.WriteUInt16BigEndian(segment, (ushort)height);
        BinaryPrimitives.WriteUInt16BigEndian(segment[2..], (ushort)width);
        output.AddRange(segment[..4]);
        output.AddRange([3, 1, 0x11, 0, 2, 0x11, 1, 3, 0x11, 1]);                   // three components, no subsampling

        for (int t = 0; t < 2; t++)
        {
            output.AddRange(segment[..dc[t].WriteSegment(segment, (byte)t)]);
            output.AddRange(segment[..ac[t].WriteSegment(segment, (byte)(16 + t))]);
        }

        output.AddRange([0xff, 0xda, 0, 12, 3, 1, 0x00, 2, 0x11, 3, 0x11, 0, 63, 0]); // scan

        ulong buffer = 0;
        int bits = 0;
        void Put(uint code, int length)
        {
            buffer = (buffer << length) | code;
            bits += length;
            while (bits >= 8)
            {
                byte b = (byte)(buffer >> (bits - 8));
                output.Add(b);
                if (b == 0xff) output.Add(0);
                bits -= 8;
            }
        }

        Walk(coefficients, (table, isDc, symbol, extra, extraBits) =>
        {
            var code = (isDc ? dc : ac)[table];
            Put(code.Code[symbol], code.Length[symbol]);
            if (extraBits > 0) Put(extra, extraBits);
        });
        if (bits > 0) Put((1u << (8 - bits)) - 1, 8 - bits);

        output.AddRange([0xff, 0xd9]);                                              // end of image
        return output.ToArray();
    }

    private delegate void SymbolHandler(int table, bool isDc, int symbol, uint extra, int extraBits);

    // Goes through all blocks and reports each symbol to be coded: for the
    // first coefficient the size of its difference to the previous block,
    // for the others the count of preceding zeros together with the size.
    private static void Walk(short[] coefficients, SymbolHandler handler)
    {
        Span<int> previous = stackalloc int[3];
        for (int block = 0; block * 64 < coefficients.Length; block++)
        {
            int component = block % 3, table = component == 0 ? 0 : 1, o = block * 64;

            int difference = coefficients[o] - previous[component];
            previous[component] = coefficients[o];
            int size = Size(difference);
            handler(table, true, size, Bits(difference, size), size);

            int zeros = 0;
            for (int k = 1; k < 64; k++)
            {
                int value = coefficients[o + k];
                if (value == 0) { zeros++; continue; }
                for (; zeros > 15; zeros -= 16) handler(table, false, 0xf0, 0, 0);    // sixteen zeros
                size = Size(value);
                handler(table, false, (zeros << 4) | size, Bits(value, size), size);
                zeros = 0;
            }
            if (zeros > 0) handler(table, false, 0, 0, 0);                            // rest of the block is zero
        }
    }

    private static int Size(int value) => 32 - BitOperations.LeadingZeroCount((uint)Math.Abs(value));

    private static uint Bits(int value, int size) => (uint)(value >= 0 ? value : value + (1 << size) - 1);
}
