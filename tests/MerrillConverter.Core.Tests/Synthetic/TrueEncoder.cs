namespace MerrillConverter.Core.Tests.Synthetic;

/// <summary>
/// Encoder of the TRUE compression for synthetic test data: each position of
/// a cell of 2 x 2 is predicted from its last value; the difference is stored
/// as a Huffman code for its number of bits, followed by these bits. The code
/// of the number of bits <c>n</c> is <c>n</c> itself, with a fixed length.
/// </summary>
internal static class TrueEncoder
{
    /// <summary>
    /// The Huffman table: pairs of code length and left-adjusted code for the
    /// numbers of bits 0 to <paramref name="maxBits"/>, closed by a pair of 0.
    /// </summary>
    public static byte[] Table(int maxBits)
    {
        int length = CodeLength(maxBits);
        var table = new byte[2 * (maxBits + 1) + 2];
        for (int n = 0; n <= maxBits; n++)
        {
            table[2 * n] = (byte)length;
            table[2 * n + 1] = (byte)(n << (8 - length));
        }
        return table;
    }

    /// <summary>Encodes the values of a grid with rows of <paramref name="width"/> values, row by row.</summary>
    public static byte[] Encode(IReadOnlyList<int> values, int width, int seed, int maxBits)
    {
        int codeLength = CodeLength(maxBits);
        var writer = new BitWriter();
        var rowStart = new[] { seed, seed, seed, seed };
        var last = new int[2];

        for (int i = 0; i < values.Count; i++)
        {
            int x = i % width, y = i / width;
            int position = (y & 1) * 2 + (x & 1);
            int predicted = x < 2 ? rowStart[position] : last[x & 1];
            int value = values[i];
            int difference = value - predicted;
            last[x & 1] = value;
            if (x < 2) rowStart[position] = value;

            int n = 0;
            while (n < 32 && Math.Abs((long)difference) >> n != 0) n++;
            if (n > maxBits) throw new ArgumentException($"Difference {difference} needs more than {maxBits} bits.");
            writer.Write((uint)n, codeLength);
            if (n > 0)
                writer.Write((uint)(difference > 0 ? difference : difference + (1 << n) - 1), n);
        }
        return writer.ToArray();
    }

    private static int CodeLength(int maxBits)
    {
        int length = 1;
        while ((1 << length) <= maxBits) length++;
        return length;
    }

    /// <summary>Writes bits, the most significant first; the last byte is filled with zeros.</summary>
    private sealed class BitWriter
    {
        private readonly List<byte> _bytes = [];
        private int _current;
        private int _count;

        public void Write(uint value, int bits)
        {
            for (int i = bits - 1; i >= 0; i--)
            {
                _current = _current << 1 | (int)((value >> i) & 1);
                if (++_count == 8)
                {
                    _bytes.Add((byte)_current);
                    _current = 0;
                    _count = 0;
                }
            }
        }

        public byte[] ToArray()
        {
            var result = new List<byte>(_bytes);
            if (_count > 0) result.Add((byte)(_current << (8 - _count)));
            return [.. result];
        }
    }
}
