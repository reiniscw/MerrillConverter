using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace MerrillConverter.Core.X3f;

/// <summary>
/// The compression of the raw image and of the camera data of type 4, called
/// TRUE in the description of the format. The values form a grid like a Bayer
/// image: each of the four positions of a cell of 2 x 2 is predicted from the
/// last value of the same position. A value is stored as its difference to the
/// prediction: a Huffman code of at most 8 bits gives the number of bits of the
/// difference, these bits follow.
/// </summary>
internal static class TrueDecoder
{
    /// <summary>Longest code of the Huffman table.</summary>
    private const int MaxCodeLength = 8;

    /// <summary>Largest number of bits of a difference that the bit reader can deliver at once.</summary>
    private const int MaxDifferenceBits = 32;

    /// <summary>
    /// Builds the table that is indexed by the next 8 bits of the stream. Each
    /// entry holds the length of the code in the low byte and the number of
    /// bits of the difference in the high byte; 0 marks an invalid code.
    /// </summary>
    /// <param name="table">Pairs of code length and code, the code left-adjusted in its byte, ending with a pair of length 0.</param>
    /// <param name="tableLength">Number of bytes that the table takes, including the closing pair.</param>
    public static ushort[] BuildLookup(ReadOnlySpan<byte> table, out int tableLength)
    {
        var lookup = new ushort[1 << MaxCodeLength];
        int index = 0;
        while (true)
        {
            if (2 * index + 1 >= table.Length)
                throw new InvalidDataException("The Huffman table has no end.");
            int length = table[2 * index];
            if (length == 0) break;
            if (length > MaxCodeLength)
                throw new InvalidDataException($"Huffman code length {length} is not supported.");

            int first = table[2 * index + 1] & (0xff << (MaxCodeLength - length)) & 0xff;
            int count = 1 << (MaxCodeLength - length);
            // A difference of more bits than the bit reader delivers cannot be
            // decoded; its code stays invalid.
            if (index <= MaxDifferenceBits)
                lookup.AsSpan(first, count).Fill((ushort)(index << 8 | length));
            index++;
        }
        tableLength = 2 * index + 2;
        return lookup;
    }

    /// <summary>
    /// Decodes the first <paramref name="count"/> values of a grid of rows of
    /// <paramref name="width"/> values and passes each row to
    /// <paramref name="rows"/>; the last row can be shorter.
    /// </summary>
    /// <returns>The number of bytes of <paramref name="data"/> that the values take.</returns>
    public static long Decode<TRows>(ReadOnlySpan<byte> data, ushort[] lookup, int seed, int width, long count, ref TRows rows)
        where TRows : struct, IRowSink
    {
        if (width <= 0) throw new InvalidDataException("The rows of the compressed data have no values.");
        var bits = new BitReader(data);
        // Not longer than needed: the width comes from the file and can be damaged.
        var buffer = new int[Math.Min(width, count)];
        // The last value of each position of the cell of 2 x 2 at the start of
        // a row; within a row, even and oddValue hold the last value of the
        // even and of the odd columns.
        int start00 = seed, start01 = seed, start10 = seed, start11 = seed;

        for (int y = 0; count > 0; y++)
        {
            int length = (int)Math.Min(width, count);
            count -= length;
            var row = buffer.AsSpan(0, length);
            bool odd = (y & 1) != 0;
            int even = (odd ? start10 : start00) + ReadDifference(ref bits, lookup);
            row[0] = even;
            if (odd) start10 = even; else start00 = even;

            if (length > 1)
            {
                int oddValue = (odd ? start11 : start01) + ReadDifference(ref bits, lookup);
                row[1] = oddValue;
                if (odd) start11 = oddValue; else start01 = oddValue;

                for (int x = 2; x < length; x += 2)
                {
                    even += ReadDifference(ref bits, lookup);
                    row[x] = even;
                    if (x + 1 < length)
                    {
                        oddValue += ReadDifference(ref bits, lookup);
                        row[x + 1] = oddValue;
                    }
                }
            }
            rows.Write(y, row);
        }
        return bits.ConsumedBytes;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ReadDifference(ref BitReader bits, ushort[] lookup)
    {
        int entry = lookup[bits.Peek8()];
        if (entry == 0) throw new InvalidDataException("Invalid Huffman code in the compressed data.");
        bits.Skip(entry & 0xff);

        int n = entry >> 8;
        if (n == 0) return 0;
        int difference = (int)bits.Read(n);
        // A difference whose highest bit is 0 is negative.
        if ((difference >> (n - 1)) == 0) difference -= (int)((1L << n) - 1);
        return difference;
    }

    /// <summary>Takes the decoded rows of a grid.</summary>
    public interface IRowSink
    {
        /// <summary>Takes row <paramref name="y"/>; the span is reused for the next row.</summary>
        void Write(int y, ReadOnlySpan<int> row);
    }

    /// <summary>Reads bits, the most significant first. Behind the end of the data it delivers zeros.</summary>
    private ref struct BitReader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> _data = data;
        private int _position;
        private ulong _buffer;
        private int _count;

        /// <summary>Bytes up to and including the last bit consumed.</summary>
        public readonly long ConsumedBytes => ((long)_position * 8 - _count + 7) / 8;

        /// <summary>Makes sure that at least 32 bits are in the buffer.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void Fill()
        {
            if (_count >= 32) return;
            uint next;
            if (_position + 4 <= _data.Length)
            {
                next = BinaryPrimitives.ReadUInt32BigEndian(_data[_position..]);
            }
            else
            {
                next = 0;
                for (int i = 0; i < 4; i++)
                    next = next << 8 | (_position + i < _data.Length ? _data[_position + i] : 0u);
            }
            _buffer |= (ulong)next << (32 - _count);
            _position += 4;
            _count += 32;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Peek8()
        {
            Fill();
            return (int)(_buffer >> 56);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Skip(int n)
        {
            _buffer <<= n;
            _count -= n;
        }

        /// <summary>Reads 1 to 32 bits.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public uint Read(int n)
        {
            Fill();
            uint value = (uint)(_buffer >> (64 - n));
            _buffer <<= n;
            _count -= n;
            return value;
        }
    }
}
