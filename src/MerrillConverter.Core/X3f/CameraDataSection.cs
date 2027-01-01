using System.Buffers.Binary;
using System.Text;

namespace MerrillConverter.Core.X3f;

/// <summary>
/// Reads the section <c>CAMF</c> with the camera data in the form of type 4.
/// </summary>
/// <remarks>
/// <para>
/// Header of the section, 28 bytes: identifier <c>SECc</c>, version, form at
/// byte 8, then for type 4 the length of the decoded data (byte 12), the start
/// value (byte 16), the number of values per row (byte 20) and the number of
/// rows (byte 24). The compressed data follow: the Huffman table in the first
/// 32 bytes, then the bits. The decoded values have 12 bits each; two of them
/// give three bytes of the decoded data.
/// </para>
/// <para>
/// The decoded data are a sequence of entries. Each starts with an
/// identifier (<c>CMbT</c> text, <c>CMbP</c> property list, <c>CMbM</c>
/// matrix), a version, the length of the entry, the position of its name and
/// the position of its value, both counted from the start of the entry. The
/// entries follow each other without a gap and fill the data exactly.
/// </para>
/// </remarks>
internal static class CameraDataSection
{
    /// <summary>The form of the camera data of the Merrill cameras (SRS-X3F-005).</summary>
    public const uint SupportedType = 4;

    /// <summary>Length of the header of the section.</summary>
    public const int HeaderLength = 28;

    private const int TableLength = 32;
    private const uint IdText = 0x54624d43;     // "CMbT"
    private const uint IdProperty = 0x50624d43; // "CMbP"
    private const uint IdMatrix = 0x4d624d43;   // "CMbM"
    private const int EntryHeaderLength = 20;

    /// <summary>The form of the camera data, from the header of the section.</summary>
    public static uint ReadType(ReadOnlySpan<byte> section) =>
        section.Length >= HeaderLength
            ? BinaryPrimitives.ReadUInt32LittleEndian(section[8..])
            : throw new ConversionException(CauseCode.CameraDataMissing, "The header of the camera data is cut off.");

    /// <summary>Decodes and reads camera data of type 4.</summary>
    /// <exception cref="ConversionException">The camera data cannot be interpreted, with the cause <see cref="CauseCode.CameraDataMissing"/>.</exception>
    public static CameraData Read(byte[] section)
    {
        try
        {
            return Parse(Decode(section));
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException or OverflowException)
        {
            throw new ConversionException(CauseCode.CameraDataMissing, "The camera data cannot be interpreted: " + exception.Message, exception);
        }
    }

    private static byte[] Decode(ReadOnlySpan<byte> section)
    {
        long decodedLength = BinaryPrimitives.ReadUInt32LittleEndian(section[12..]);
        int seed = (int)BinaryPrimitives.ReadUInt32LittleEndian(section[16..]);
        int width = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(section[20..]));
        long rows = BinaryPrimitives.ReadUInt32LittleEndian(section[24..]);
        if (decodedLength > Array.MaxLength)
            throw new InvalidDataException("The decoded camera data are too long.");

        var data = section[HeaderLength..];
        ushort[] lookup = TrueDecoder.BuildLookup(data, out _);

        // Every value takes at least one bit. A damaged length is recognised
        // here, before gigabytes are allocated for it.
        long needed = (2 * decodedLength + 2) / 3;
        if (needed > 8L * (data.Length - TableLength))
            throw new InvalidDataException($"The camera data are too short for {decodedLength} decoded bytes.");

        var sink = new PackingSink(new byte[decodedLength]);
        long count = Math.Min(needed, width * rows);
        TrueDecoder.Decode(data[TableLength..], lookup, seed, width, count, ref sink);
        return sink.Result;
    }

    /// <summary>Packs two values of 12 bits into three bytes.</summary>
    private struct PackingSink(byte[] result) : TrueDecoder.IRowSink
    {
        private int _position;
        private bool _odd;

        public readonly byte[] Result => result;

        public void Write(int y, ReadOnlySpan<int> row)
        {
            foreach (int value in row)
            {
                if (!_odd)
                {
                    result[_position++] = (byte)(value >> 4);
                    if (_position < result.Length) result[_position] = (byte)((value << 4) & 0xf0);
                }
                else
                {
                    result[_position++] |= (byte)((value >> 8) & 0x0f);
                    if (_position < result.Length) result[_position++] = (byte)value;
                }
                _odd = !_odd;
            }
        }
    }

    /// <summary>
    /// Reads the entries, which follow each other without a gap and fill the
    /// camera data exactly. Data whose entries do not are damaged: the entries
    /// behind the damage, for example lists of defective pixels, would
    /// otherwise be missing without a word.
    /// </summary>
    private static CameraData Parse(byte[] data)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        var propertyLists = new Dictionary<string, PropertyList>(StringComparer.Ordinal);
        var matrices = new Dictionary<string, CameraDataMatrix>(StringComparer.Ordinal);
        var span = data.AsSpan();
        var budget = new ContentBudget(data.Length);

        int entry = 0;
        while (entry < data.Length)
        {
            if (data.Length - entry < EntryHeaderLength)
                throw new InvalidDataException("The last entry of the camera data is cut off.");

            uint id = U32(span, entry);
            int length = Offset(span, entry + 8);
            if (id is not (IdText or IdProperty or IdMatrix) || length < EntryHeaderLength || length > data.Length - entry)
                throw new InvalidDataException($"The entry at position {entry} of the camera data is damaged.");

            string name = CString(span, entry + Offset(span, entry + 12), ref budget);
            int value = entry + Offset(span, entry + 16);

            switch (id)
            {
                case IdText:
                    var text = span.Slice(value + 4, Offset(span, value));
                    budget.Take(text.Length);
                    texts[name] = Encoding.ASCII.GetString(text).TrimEnd('\0');
                    break;
                case IdProperty:
                    propertyLists[name] = ReadPropertyList(span, entry, value, ref budget);
                    break;
                case IdMatrix:
                    matrices[name] = ReadMatrix(span, entry, value, ref budget);
                    break;
            }

            entry += length;
        }
        return new CameraData { Texts = texts, PropertyLists = propertyLists, Matrices = matrices };
    }

    /// <summary>
    /// A property list: the number of entries, the position of the texts
    /// from the start of the entry, then per entry the positions of name and
    /// value from there.
    /// </summary>
    private static PropertyList ReadPropertyList(ReadOnlySpan<byte> data, int entry, int value, ref ContentBudget budget)
    {
        int count = Offset(data, value);
        int texts = entry + Offset(data, value + 4);
        budget.Take(8L * count);
        var entries = new List<KeyValuePair<string, string>>();
        for (int i = 0; i < count; i++)
        {
            string name = CString(data, texts + Offset(data, value + 8 + 8 * i), ref budget);
            string text = CString(data, texts + Offset(data, value + 12 + 8 * i), ref budget);
            entries.Add(new(name, text));
        }
        return new PropertyList(entries);
    }

    /// <summary>
    /// A matrix: the type of its elements, the number of dimensions, the
    /// position of the values from the start of the entry, then 12 bytes per
    /// dimension, of which the first 4 hold its size.
    /// </summary>
    private static CameraDataMatrix ReadMatrix(ReadOnlySpan<byte> data, int entry, int value, ref ContentBudget budget)
    {
        uint type = U32(data, value);
        int dimensionCount = Offset(data, value + 4);
        int start = entry + Offset(data, value + 8);
        if (12L * dimensionCount > data.Length - value - 12)
            throw new InvalidDataException("A matrix of the camera data has more dimensions than the camera data hold.");

        budget.Take(12L * dimensionCount);
        var dimensions = new int[dimensionCount];
        long count = 1;
        for (int i = 0; i < dimensionCount; i++)
        {
            dimensions[i] = Offset(data, value + 12 + 12 * i);
            count *= dimensions[i];
            if (count > data.Length) throw new InvalidDataException("A matrix of the camera data is larger than the camera data.");
        }

        int n = (int)count;
        budget.Take(n);
        switch (type)
        {
            case 3: // 32-bit floating-point numbers
            {
                var values = new double[n];
                var bytes = data.Slice(start, 4 * n);
                for (int i = 0; i < n; i++) values[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes[(4 * i)..]);
                return CameraDataMatrix.FromFloats(dimensions, values);
            }
            case 0: // signed 16-bit numbers
            {
                var values = new long[n];
                var bytes = data.Slice(start, 2 * n);
                for (int i = 0; i < n; i++) values[i] = BinaryPrimitives.ReadInt16LittleEndian(bytes[(2 * i)..]);
                return CameraDataMatrix.FromIntegers(dimensions, values);
            }
            case 1 or 2: // 32-bit numbers, read as unsigned
            {
                var values = new long[n];
                var bytes = data.Slice(start, 4 * n);
                for (int i = 0; i < n; i++) values[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(4 * i)..]);
                return CameraDataMatrix.FromIntegers(dimensions, values);
            }
            case 5: // unsigned 8-bit numbers
            {
                var values = new long[n];
                var bytes = data.Slice(start, n);
                for (int i = 0; i < n; i++) values[i] = bytes[i];
                return CameraDataMatrix.FromIntegers(dimensions, values);
            }
            case 6: // unsigned 16-bit numbers
            {
                var values = new long[n];
                var bytes = data.Slice(start, 2 * n);
                for (int i = 0; i < n; i++) values[i] = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(2 * i)..]);
                return CameraDataMatrix.FromIntegers(dimensions, values);
            }
            default:
                throw new InvalidDataException($"Unknown element type {type} of a matrix of the camera data.");
        }
    }

    private static uint U32(ReadOnlySpan<byte> data, int position) =>
        BinaryPrimitives.ReadUInt32LittleEndian(data[position..]);

    /// <summary>A 32-bit number that is used as a position, a length or a count.</summary>
    private static int Offset(ReadOnlySpan<byte> data, int position)
    {
        uint value = U32(data, position);
        return value <= int.MaxValue
            ? (int)value
            : throw new InvalidDataException("A position in the camera data is out of range.");
    }

    /// <summary>An ASCII text that ends with a zero byte or at the end of the data.</summary>
    private static string CString(ReadOnlySpan<byte> data, int position, ref ContentBudget budget)
    {
        var bytes = data[position..];
        int end = bytes.IndexOf((byte)0);
        if (end >= 0) bytes = bytes[..end];
        budget.Take(bytes.Length);
        return Encoding.ASCII.GetString(bytes);
    }

    /// <summary>
    /// Limits how many characters and matrix elements and how many bytes of
    /// the lists of texts and dimensions are read altogether. The entries
    /// name the positions of their texts and values; without a
    /// limit a small file could name the same long part again and again and
    /// use up the memory. Entries may share parts, therefore the limit is a
    /// multiple of the length of the camera data.
    /// </summary>
    private struct ContentBudget(int dataLength)
    {
        private long _left = 4L * dataLength;

        public void Take(long amount)
        {
            _left -= amount;
            if (_left < 0) throw new InvalidDataException("The entries of the camera data name more content than the camera data hold.");
        }
    }
}
