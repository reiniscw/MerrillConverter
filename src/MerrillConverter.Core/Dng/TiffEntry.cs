using System.Buffers.Binary;
using System.Text;

namespace MerrillConverter.Core.Dng;

/// <summary>The field types of TIFF 6.0 that the DNG writer uses.</summary>
internal enum TiffType : ushort
{
    Byte = 1,
    Ascii = 2,
    Short = 3,
    Long = 4,
    Rational = 5,
    Undefined = 7,
    SRational = 10,
    Float = 11,
}

/// <summary>
/// One field of an image directory: tag, type, number of values and the
/// values as little-endian bytes.
/// </summary>
internal sealed class TiffEntry
{
    private TiffEntry(ushort tag, TiffType type, int count, byte[] value)
    {
        Tag = tag;
        Type = type;
        Count = count;
        Value = value;
    }

    public ushort Tag { get; }

    public TiffType Type { get; }

    /// <summary>Number of values (for ASCII: of bytes, including the closing zero).</summary>
    public int Count { get; }

    /// <summary>The values in little-endian byte order.</summary>
    public byte[] Value { get; }

    public static TiffEntry Bytes(ushort tag, params byte[] values) => new(tag, TiffType.Byte, values.Length, [.. values]);

    public static TiffEntry Undefined(ushort tag, byte[] values) => new(tag, TiffType.Undefined, values.Length, [.. values]);

    /// <summary>A text of ASCII characters with a closing zero; other characters become '?'.</summary>
    public static TiffEntry Ascii(ushort tag, string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text + "\0");
        return new TiffEntry(tag, TiffType.Ascii, bytes.Length, bytes);
    }

    /// <summary>
    /// A text with a closing zero: of type ASCII when it has only ASCII
    /// characters, otherwise its UTF-8 bytes of type BYTE, as DNG 1.4 allows
    /// for text fields such as <c>OriginalRawFileName</c>.
    /// </summary>
    public static TiffEntry AsciiOrUtf8(ushort tag, string text)
    {
        if (System.Text.Ascii.IsValid(text)) return Ascii(tag, text);
        byte[] bytes = Encoding.UTF8.GetBytes(text + "\0");
        return new TiffEntry(tag, TiffType.Byte, bytes.Length, bytes);
    }

    public static TiffEntry Short(ushort tag, params ushort[] values)
    {
        var bytes = new byte[2 * values.Length];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2 * i), values[i]);
        return new TiffEntry(tag, TiffType.Short, values.Length, bytes);
    }

    public static TiffEntry Long(ushort tag, params uint[] values)
    {
        var bytes = new byte[4 * values.Length];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 * i), values[i]);
        return new TiffEntry(tag, TiffType.Long, values.Length, bytes);
    }

    /// <summary>Unsigned rationals with a fixed denominator; each numerator is the value times the denominator, rounded.</summary>
    /// <exception cref="OverflowException">A value does not fit the number format.</exception>
    public static TiffEntry Rational(ushort tag, uint denominator, params double[] values)
    {
        var fractions = new (uint Numerator, uint Denominator)[values.Length];
        for (int i = 0; i < values.Length; i++)
            fractions[i] = (checked((uint)Math.Round(values[i] * denominator)), denominator);
        return Rational(tag, fractions);
    }

    /// <summary>Unsigned rationals given as numerator and denominator; 0/0 stands for an unknown value.</summary>
    public static TiffEntry Rational(ushort tag, params (uint Numerator, uint Denominator)[] values)
    {
        var bytes = new byte[8 * values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 * i), values[i].Numerator);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 * i + 4), values[i].Denominator);
        }
        return new TiffEntry(tag, TiffType.Rational, values.Length, bytes);
    }

    /// <summary>Signed rationals with a fixed denominator; each numerator is the value times the denominator, rounded.</summary>
    /// <exception cref="OverflowException">A value does not fit the number format.</exception>
    public static TiffEntry SRational(ushort tag, int denominator, params IReadOnlyList<double> values)
    {
        var bytes = new byte[8 * values.Count];
        for (int i = 0; i < values.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 * i), checked((int)Math.Round(values[i] * denominator)));
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 * i + 4), denominator);
        }
        return new TiffEntry(tag, TiffType.SRational, values.Count, bytes);
    }

    public static TiffEntry Float(ushort tag, IReadOnlyList<float> values)
    {
        var bytes = new byte[4 * values.Count];
        for (int i = 0; i < values.Count; i++)
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(4 * i), values[i]);
        return new TiffEntry(tag, TiffType.Float, values.Count, bytes);
    }
}
