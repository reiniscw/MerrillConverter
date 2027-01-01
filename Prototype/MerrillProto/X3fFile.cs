// Feasibility prototype - not production code.
//
// The X3F container layout, the TRUE image decoding and the CAMF decoding
// follow the Kalpanika X3F Tools (https://github.com/Kalpanika/x3f),
// Copyright (c) 2015 Roland Karlsson, Erik Karlsson, Mark Roden,
// BSD-style licence - see Prototype/THIRD-PARTY-NOTICES.txt.

using System.Buffers.Binary;
using System.Text;

namespace MerrillProto;

/// <summary>One entry of the X3F directory.</summary>
internal sealed record X3fSection(uint Offset, uint Size, string Type);

/// <summary>Decoded raw image: three 16-bit values per pixel, interleaved.</summary>
internal sealed class RawImage(int columns, int rows)
{
    public int Columns { get; } = columns;
    public int Rows { get; } = rows;
    public ushort[] Data { get; } = new ushort[columns * rows * 3];
}

/// <summary>Reads the container structure of a Sigma X3F file.</summary>
internal sealed class X3fFile
{
    private const uint ImageRawMerrill = 0x0001001e;
    private const uint ImageRawTrue = 0x0003001e;
    private const uint ImageThumbJpeg = 0x00020012;
    private const int ImageHeaderSize = 28;
    private const int CamfHeaderSize = 28;
    private const int PropertyHeaderSize = 24;

    private readonly byte[] _file;

    public int VersionMajor { get; }
    public int VersionMinor { get; }
    public uint Columns { get; }
    public uint Rows { get; }
    public uint Rotation { get; }
    public string WhiteBalance { get; } = "";
    public string ColorMode { get; } = "";
    public IReadOnlyList<X3fSection> Sections { get; }
    public IReadOnlyDictionary<string, string> Properties { get; }
    public Camf Camf { get; }

    private X3fFile(byte[] file)
    {
        _file = file;
        if (file.Length < 44 || U32(0) != 0x62564f46) // "FOVb"
            throw new InvalidDataException("Not an X3F file.");

        uint version = U32(4);
        VersionMajor = (int)(version >> 16);
        VersionMinor = (int)(version & 0xffff);
        if (VersionMajor >= 4)
            throw new NotSupportedException("X3F version 4 (Quattro) is not supported.");

        Columns = U32(28);
        Rows = U32(32);
        Rotation = U32(36);
        if (version >= 0x00020001) WhiteBalance = Ascii(40, 32);
        if (version >= 0x00020003) ColorMode = Ascii(72, 32);

        Sections = ReadDirectory();
        Properties = ReadProperties();
        Camf = ReadCamf();
    }

    public static X3fFile Load(string path) => new(File.ReadAllBytes(path));

    private uint U32(long offset) => BinaryPrimitives.ReadUInt32LittleEndian(_file.AsSpan((int)offset, 4));
    private ushort U16(long offset) => BinaryPrimitives.ReadUInt16LittleEndian(_file.AsSpan((int)offset, 2));

    private string Ascii(int offset, int maxLength)
    {
        var span = _file.AsSpan(offset, maxLength);
        int end = span.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? span : span[..end]).Trim();
    }

    private List<X3fSection> ReadDirectory()
    {
        uint dir = U32(_file.Length - 4);
        if (U32(dir) != 0x64434553) // "SECd"
            throw new InvalidDataException("X3F directory not found.");

        uint count = U32(dir + 8);
        var list = new List<X3fSection>((int)count);
        for (uint i = 0; i < count; i++)
        {
            long e = dir + 12 + 12 * i;
            list.Add(new X3fSection(U32(e), U32(e + 4), Encoding.ASCII.GetString(_file, (int)e + 8, 4)));
        }
        return list;
    }

    private Dictionary<string, string> ReadProperties()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var section = Sections.FirstOrDefault(s => s.Type == "PROP");
        if (section is null) return result;

        long o = section.Offset;
        uint count = U32(o + 8);
        long table = o + PropertyHeaderSize;
        long chars = table + 8L * count;
        long end = o + section.Size;

        string ReadUtf16(long start)
        {
            long p = start;
            while (p + 1 < end && U16(p) != 0) p += 2;
            return Encoding.Unicode.GetString(_file, (int)start, (int)(p - start));
        }

        for (uint i = 0; i < count; i++)
        {
            string name = ReadUtf16(chars + 2L * U32(table + 8 * i));
            string value = ReadUtf16(chars + 2L * U32(table + 8 * i + 4));
            result[name] = value;
        }
        return result;
    }

    private Camf ReadCamf()
    {
        var section = Sections.FirstOrDefault(s => s.Type == "CAMF")
            ?? throw new InvalidDataException("CAMF section not found.");

        long o = section.Offset;
        uint type = U32(o + 8);
        if (type != 4)
            throw new NotSupportedException($"CAMF type {type} is not supported (Merrill uses type 4).");

        var data = _file.AsSpan((int)o + CamfHeaderSize, (int)section.Size - CamfHeaderSize);
        byte[] decoded = Camf.DecodeType4(data,
            decodedSize: U32(o + 12), seed: U32(o + 16), blockSize: U32(o + 20), blockCount: U32(o + 24));
        return new Camf(decoded);
    }

    /// <summary>Returns the embedded JPEG preview, or null if there is none.</summary>
    public byte[]? GetJpegPreview()
    {
        foreach (var s in Sections.Where(s => s.Type is "IMAG" or "IMA2"))
        {
            uint typeFormat = (U32(s.Offset + 8) << 16) + U32(s.Offset + 12);
            if (typeFormat == ImageThumbJpeg)
                return _file.AsSpan((int)s.Offset + ImageHeaderSize, (int)s.Size - ImageHeaderSize).ToArray();
        }
        return null;
    }

    /// <summary>Decodes the raw image data (TRUE compression, three planes).</summary>
    public RawImage DecodeRaw()
    {
        X3fSection? raw = null;
        foreach (var s in Sections.Where(s => s.Type is "IMAG" or "IMA2"))
        {
            uint typeFormat = (U32(s.Offset + 8) << 16) + U32(s.Offset + 12);
            if (typeFormat is ImageRawMerrill or ImageRawTrue) { raw = s; break; }
        }
        if (raw is null) throw new InvalidDataException("No TRUE/Merrill raw image section found.");

        long o = raw.Offset;
        int columns = (int)U32(o + 16);
        int rows = (int)U32(o + 20);

        long p = o + ImageHeaderSize;
        var seed = new int[] { U16(p), U16(p + 2), U16(p + 4) };
        p += 8; // three seeds and one unknown 16-bit value

        var table = new List<(byte Size, byte Code)>();
        while (true)
        {
            byte size = _file[p], code = _file[p + 1];
            p += 2;
            if (size == 0) break;
            table.Add((size, code));
        }
        var lookup = TrueHuffman.BuildLookup(table);

        var planeSize = new uint[] { U32(p), U32(p + 4), U32(p + 8) };
        p += 12;

        long sectionEnd = o + raw.Size;
        var planeStart = new long[3];
        planeStart[0] = p;
        for (int i = 1; i < 3; i++)
            planeStart[i] = planeStart[i - 1] + (planeSize[i - 1] + 15) / 16 * 16;

        var image = new RawImage(columns, rows);
        Parallel.For(0, 3, color =>
        {
            int start = (int)planeStart[color];
            var bits = new BitReader(_file.AsSpan(start, (int)(sectionEnd - start)));
            DecodePlane(ref bits, lookup, seed[color], image, color);
        });
        return image;
    }

    // The planes are stored like Bayer data: each of the four positions of a
    // 2x2 cell is a separate stream of differences to the previous value.
    private static void DecodePlane(ref BitReader bits, TrueHuffman.Entry[] lookup, int seed, RawImage image, int color)
    {
        Span<int> rowStart = stackalloc int[4] { seed, seed, seed, seed };
        Span<int> acc = stackalloc int[2];
        var data = image.Data;
        int index = color;

        for (int row = 0; row < image.Rows; row++)
        {
            int oddRow = (row & 1) * 2;
            for (int col = 0; col < image.Columns; col++)
            {
                int oddCol = col & 1;
                int diff = TrueHuffman.ReadDiff(ref bits, lookup);
                int value = (col < 2 ? rowStart[oddRow + oddCol] : acc[oddCol]) + diff;

                acc[oddCol] = value;
                if (col < 2) rowStart[oddRow + oddCol] = value;

                data[index] = (ushort)value;
                index += 3;
            }
        }
    }
}

/// <summary>Reads bits from a byte sequence, most significant bit first.</summary>
internal ref struct BitReader(ReadOnlySpan<byte> data)
{
    private readonly ReadOnlySpan<byte> _data = data;
    private int _position;
    private ulong _buffer;
    private int _count;

    private void Fill()
    {
        while (_count <= 56)
        {
            ulong next = _position < _data.Length ? _data[_position] : 0UL;
            _position++;
            _buffer |= next << (56 - _count);
            _count += 8;
        }
    }

    /// <summary>Returns the next <paramref name="n"/> bits (1..32) without consuming them.</summary>
    public uint Peek(int n)
    {
        if (_count < n) Fill();
        return (uint)(_buffer >> (64 - n));
    }

    public void Skip(int n)
    {
        _buffer <<= n;
        _count -= n;
    }

    public uint Read(int n)
    {
        uint value = Peek(n);
        Skip(n);
        return value;
    }
}

/// <summary>Huffman code of the TRUE compression. All codes are at most 8 bits long.</summary>
internal static class TrueHuffman
{
    internal readonly record struct Entry(byte Length, byte Value);

    /// <summary>Builds a table indexed by the next 8 bits of the stream.</summary>
    public static Entry[] BuildLookup(IReadOnlyList<(byte Size, byte Code)> table)
    {
        var lookup = new Entry[256];
        for (int i = 0; i < table.Count; i++)
        {
            int length = table[i].Size;
            if (length is 0 or > 8)
                throw new InvalidDataException($"Unsupported Huffman code length {length}.");

            // The code is stored left-adjusted in one byte.
            int first = table[i].Code & (0xff << (8 - length)) & 0xff;
            int count = 1 << (8 - length);
            for (int k = 0; k < count; k++)
                lookup[first + k] = new Entry((byte)length, (byte)i);
        }
        return lookup;
    }

    /// <summary>Reads one difference value: a Huffman-coded bit count followed by that many bits.</summary>
    public static int ReadDiff(ref BitReader bits, Entry[] lookup)
    {
        var entry = lookup[bits.Peek(8)];
        if (entry.Length == 0)
            throw new InvalidDataException("Invalid Huffman code in compressed data.");
        bits.Skip(entry.Length);

        int n = entry.Value;
        if (n == 0) return 0;

        int diff = (int)bits.Read(n);
        if ((diff >> (n - 1)) == 0) diff -= (1 << n) - 1;
        return diff;
    }
}
