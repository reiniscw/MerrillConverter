// Feasibility prototype - not production code.
//
// Lossless JPEG (ITU-T T.81, process 14 with Huffman coding), the lossless
// compression that the DNG specification names for integer raw data.
// Own implementation after the standard.

using System.Buffers.Binary;
using System.Numerics;

namespace MerrillProto;

internal static class LosslessJpeg
{
    private const int Samples = 3;
    private const int Symbols = 17; // bit counts 0..16 of a difference

    /// <summary>
    /// Predictor of the standard: 1 = left neighbour, 2 = neighbour above,
    /// 4 = left + above - above left, 7 = mean of left and above.
    /// </summary>
    public static int Predictor { get; set; } = 1;

    /// <summary>
    /// Encodes some rows of an image with three 16-bit values per pixel as
    /// one JPEG stream with one Huffman table per layer.
    /// </summary>
    public static byte[] Encode(ushort[] data, int columns, int firstRow, int rows)
    {
        int stride = columns * Samples;
        int start = firstRow * stride;
        int predictor = Predictor;

        // Pass 1: differences to the predicted values, and how often each bit count occurs.
        var differences = new short[rows * stride];
        var frequency = new int[Samples][];
        for (int s = 0; s < Samples; s++) frequency[s] = new int[Symbols];

        for (int r = 0; r < rows; r++)
        {
            int row = start + r * stride, o = r * stride;
            for (int i = 0; i < stride; i++)
            {
                int predicted;
                if (i < Samples)
                    predicted = r == 0 ? 32768 : data[row + i - stride];   // first pixel of a row
                else if (r == 0)
                    predicted = data[row + i - Samples];                    // first row: left neighbour
                else
                {
                    int left = data[row + i - Samples], above = data[row + i - stride];
                    predicted = predictor switch
                    {
                        2 => above,
                        4 => left + above - data[row + i - stride - Samples],
                        7 => (left + above) >> 1,
                        _ => left,
                    };
                }
                // Differences are taken modulo 65536.
                short d = (short)(data[row + i] - predicted);
                differences[o + i] = d;
                frequency[i % Samples][BitCount(d)]++;
            }
        }

        var tables = new JpegHuffman[Samples];
        for (int s = 0; s < Samples; s++) tables[s] = JpegHuffman.Create(frequency[s]);

        var output = new byte[rows * stride + 4096];
        int position = 0;

        void Marker(byte marker, int length)
        {
            output[position++] = 0xff;
            output[position++] = marker;
            BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(position), (ushort)length);
            position += 2;
        }

        output[position++] = 0xff; output[position++] = 0xd8;             // start of image

        Marker(0xc3, 8 + 3 * Samples);                                    // frame, lossless
        output[position++] = 16;                                          // bits per value
        BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(position), (ushort)rows);
        BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(position + 2), (ushort)columns);
        position += 4;
        output[position++] = Samples;
        for (int s = 0; s < Samples; s++)
        {
            output[position++] = (byte)(s + 1);                           // component number
            output[position++] = 0x11;                                    // no subsampling
            output[position++] = 0;
        }

        for (int s = 0; s < Samples; s++)
            position += tables[s].WriteSegment(output.AsSpan(position), (byte)s); // Huffman table

        Marker(0xda, 6 + 2 * Samples);                                    // scan
        output[position++] = Samples;
        for (int s = 0; s < Samples; s++)
        {
            output[position++] = (byte)(s + 1);
            output[position++] = (byte)(s << 4);
        }
        output[position++] = (byte)predictor;
        output[position++] = 0;
        output[position++] = 0;

        // Pass 2: each difference as the Huffman code of its bit count, followed by that many bits.
        ulong buffer = 0;
        int bits = 0;
        for (int r = 0; r < rows; r++)
        {
            // At most four bytes per value, each of which may need a stuffing byte.
            if (output.Length - position < stride * 8 + 16)
                Array.Resize(ref output, output.Length * 2 + stride * 8);

            int o = r * stride;
            for (int i = 0; i < stride; i += Samples)
            {
                for (int s = 0; s < Samples; s++)
                {
                    int d = differences[o + i + s];
                    int n = BitCount(d);
                    var t = tables[s];
                    uint code = t.Code[n];
                    int length = t.Length[n];
                    if (n is > 0 and < 16)
                    {
                        int extra = d >= 0 ? d : d + (1 << n) - 1;
                        code = (code << n) | (uint)extra;
                        length += n;
                    }
                    buffer = (buffer << length) | code;
                    bits += length;
                    while (bits >= 8)
                    {
                        byte b = (byte)(buffer >> (bits - 8));
                        output[position++] = b;
                        if (b == 0xff) output[position++] = 0;
                        bits -= 8;
                    }
                }
            }
        }
        if (bits > 0)
        {
            byte b = (byte)((buffer << (8 - bits)) | ((1u << (8 - bits)) - 1));
            output[position++] = b;
            if (b == 0xff) output[position++] = 0;
        }

        output[position++] = 0xff; output[position++] = 0xd9;             // end of image
        return output.AsSpan(0, position).ToArray();
    }

    // Number of bits of a difference; -32768 stands for 32768 and has 16.
    private static int BitCount(int difference) =>
        32 - BitOperations.LeadingZeroCount((uint)Math.Abs(difference));
}
