namespace MerrillConverter.Core.Jpeg;

/// <summary>
/// A Huffman table built for the symbol frequencies of the data at hand, by
/// the procedure of ITU-T T.81, annex K.2: no code longer than 16 bits and no
/// code of only 1-bits. The codes follow from the table as in annex C.
/// </summary>
internal sealed class HuffmanTable
{
    private const int MaxCodeLength = 16;

    // Number of codes of each length 1..16, at index length - 1.
    private readonly byte[] counts = new byte[MaxCodeLength];

    // The symbols in the order of their codes.
    private readonly byte[] symbols;

    private HuffmanTable(int symbolCount, int usedSymbols)
    {
        Codes = new uint[symbolCount];
        Lengths = new int[symbolCount];
        symbols = new byte[usedSymbols];
    }

    /// <summary>Code of each symbol, in the lowest <see cref="Lengths"/> bits.</summary>
    public uint[] Codes { get; }

    /// <summary>Code length of each symbol; 0 for a symbol that does not occur.</summary>
    public int[] Lengths { get; }

    /// <summary>
    /// Builds the table for the frequencies of the symbols 0 to
    /// <c>frequencies.Length - 1</c> (at most 256). At least one symbol must
    /// occur.
    /// </summary>
    public static HuffmanTable Create(ReadOnlySpan<int> frequencies)
    {
        int n = frequencies.Length;
        if (n is < 1 or > 256)
            throw new ArgumentOutOfRangeException(nameof(frequencies), "A Huffman table has 1 to 256 symbols.");

        // Symbol n is reserved with frequency 1, so that no code consists of 1-bits only.
        var frequency = new long[n + 1];
        for (int i = 0; i < n; i++)
            frequency[i] = frequencies[i];
        frequency[n] = 1;

        // Figure K.1: merge the two least frequent entries until one remains.
        var codeSize = new int[n + 1];
        var others = new int[n + 1];
        Array.Fill(others, -1);
        while (true)
        {
            int v1 = -1, v2 = -1;
            for (int i = 0; i <= n; i++)
                if (frequency[i] > 0 && (v1 < 0 || frequency[i] <= frequency[v1]))
                    v1 = i;
            for (int i = 0; i <= n; i++)
                if (frequency[i] > 0 && i != v1 && (v2 < 0 || frequency[i] <= frequency[v2]))
                    v2 = i;
            if (v2 < 0)
                break;

            frequency[v1] += frequency[v2];
            frequency[v2] = 0;
            codeSize[v1]++;
            while (others[v1] >= 0)
            {
                v1 = others[v1];
                codeSize[v1]++;
            }
            others[v1] = v2;
            codeSize[v2]++;
            while (others[v2] >= 0)
            {
                v2 = others[v2];
                codeSize[v2]++;
            }
        }

        // Figure K.2: number of codes of each length. A code is at most n bits long.
        int longest = Math.Max(n, MaxCodeLength);
        var bits = new int[longest + 1];
        int used = 0;
        for (int i = 0; i <= n; i++)
        {
            if (codeSize[i] > 0)
            {
                bits[codeSize[i]]++;
                if (i < n)
                    used++;
            }
        }
        if (used == 0)
            throw new ArgumentException("No symbol occurs.", nameof(frequencies));

        // Figure K.3: move codes longer than 16 bits up to shorter lengths.
        for (int i = longest; i > MaxCodeLength; i--)
        {
            while (bits[i] > 0)
            {
                int j = i - 2;
                while (bits[j] == 0)
                    j--;
                bits[i] -= 2;
                bits[i - 1]++;
                bits[j + 1] += 2;
                bits[j]--;
            }
        }

        // Remove the reserved code, which is one of the longest.
        int last = MaxCodeLength;
        while (bits[last] == 0)
            last--;
        bits[last]--;

        // Figure K.4: the symbols ordered by code size, the reserved one left out.
        var table = new HuffmanTable(n, used);
        int next = 0;
        for (int size = 1; size <= longest; size++)
            for (int i = 0; i < n; i++)
                if (codeSize[i] == size)
                    table.symbols[next++] = (byte)i;

        // Annex C: the codes of each length in increasing order.
        uint code = 0;
        next = 0;
        for (int length = 1; length <= MaxCodeLength; length++)
        {
            table.counts[length - 1] = (byte)bits[length];
            for (int k = 0; k < bits[length]; k++)
            {
                int symbol = table.symbols[next++];
                table.Codes[symbol] = code++;
                table.Lengths[symbol] = length;
            }
            code <<= 1;
        }
        return table;
    }

    /// <summary>
    /// Writes the table as a DHT segment (B.2.4.2). <paramref name="tableClass"/>
    /// is 0 for a DC or lossless table and 1 for an AC table.
    /// </summary>
    public void WriteSegment(JpegStreamWriter output, int tableClass, int tableId)
    {
        output.WriteSegmentStart(0xC4, 1 + MaxCodeLength + symbols.Length);
        output.WriteByte((tableClass << 4) | tableId);
        output.WriteBytes(counts);
        output.WriteBytes(symbols);
    }
}
