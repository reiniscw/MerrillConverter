// Feasibility prototype - not production code.
//
// Huffman codes for JPEG streams, built for the data at hand as the JPEG
// standard describes it (ITU-T T.81, annex K.2). Own implementation.

using System.Buffers.Binary;

namespace MerrillProto;

internal sealed class JpegHuffman
{
    /// <summary>Number of codes of each length 1..16.</summary>
    public readonly byte[] Counts = new byte[17];
    /// <summary>The symbols in the order of their codes.</summary>
    public byte[] Values = [];
    public readonly uint[] Code;
    public readonly int[] Length;

    private JpegHuffman(int symbols)
    {
        Code = new uint[symbols];
        Length = new int[symbols];
    }

    /// <summary>Builds the shortest code for the given frequencies of at most 256 symbols.</summary>
    public static JpegHuffman Create(int[] frequency)
    {
        int symbols = frequency.Length;
        int reserved = symbols; // keeps the code of all one-bits unused
        var freq = new long[symbols + 1];
        for (int i = 0; i < symbols; i++) freq[i] = frequency[i];
        freq[reserved] = 1;

        var codeSize = new int[symbols + 1];
        var others = new int[symbols + 1];
        Array.Fill(others, -1);

        while (true)
        {
            int c1 = -1, c2 = -1;
            for (int i = 0; i <= symbols; i++)
                if (freq[i] > 0 && (c1 < 0 || freq[i] <= freq[c1])) c1 = i;
            for (int i = 0; i <= symbols; i++)
                if (freq[i] > 0 && i != c1 && (c2 < 0 || freq[i] <= freq[c2])) c2 = i;
            if (c2 < 0) break;

            freq[c1] += freq[c2];
            freq[c2] = 0;
            for (codeSize[c1]++; others[c1] >= 0;) { c1 = others[c1]; codeSize[c1]++; }
            others[c1] = c2;
            for (codeSize[c2]++; others[c2] >= 0;) { c2 = others[c2]; codeSize[c2]++; }
        }

        const int Longest = 63;
        var counts = new int[Longest + 1];
        for (int i = 0; i <= symbols; i++)
            if (codeSize[i] > 0) counts[Math.Min(codeSize[i], Longest)]++;

        // No code may be longer than 16 bits.
        for (int i = Longest; i > 16; i--)
            while (counts[i] > 0)
            {
                int j = i - 2;
                while (counts[j] == 0) j--;
                counts[i] -= 2;
                counts[i - 1]++;
                counts[j + 1] += 2;
                counts[j]--;
            }

        // Take the reserved symbol out again; it has the longest code.
        int last = 16;
        while (counts[last] == 0) last--;
        counts[last]--;

        var table = new JpegHuffman(symbols);
        var values = new List<byte>();
        for (int size = 1; size <= Longest; size++)
            for (int i = 0; i < symbols; i++)
                if (Math.Min(codeSize[i], Longest) == size) values.Add((byte)i);
        table.Values = values.ToArray();

        uint code = 0;
        int next = 0;
        for (int length = 1; length <= 16; length++)
        {
            table.Counts[length] = (byte)counts[length];
            for (int k = 0; k < counts[length]; k++)
            {
                int symbol = table.Values[next++];
                table.Code[symbol] = code++;
                table.Length[symbol] = length;
            }
            code <<= 1;
        }
        return table;
    }

    /// <summary>
    /// Writes the table as a JPEG segment. <paramref name="classAndNumber"/>
    /// is the table number, plus 16 for a table of AC coefficients.
    /// Returns the number of bytes written.
    /// </summary>
    public int WriteSegment(Span<byte> output, byte classAndNumber)
    {
        output[0] = 0xff;
        output[1] = 0xc4;
        BinaryPrimitives.WriteUInt16BigEndian(output[2..], (ushort)(2 + 1 + 16 + Values.Length));
        output[4] = classAndNumber;
        for (int length = 1; length <= 16; length++) output[4 + length] = Counts[length];
        Values.CopyTo(output[21..]);
        return 21 + Values.Length;
    }
}
