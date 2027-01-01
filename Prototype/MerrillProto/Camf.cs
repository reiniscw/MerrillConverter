// Feasibility prototype - not production code.
//
// The CAMF decoding and the entry layout follow the Kalpanika X3F Tools
// (https://github.com/Kalpanika/x3f), Copyright (c) 2015 Roland Karlsson,
// Erik Karlsson, Mark Roden, BSD-style licence - see
// Prototype/THIRD-PARTY-NOTICES.txt.

using System.Buffers.Binary;
using System.Text;

namespace MerrillProto;

/// <summary>A numeric matrix stored in the CAMF section.</summary>
internal sealed class CamfMatrix
{
    public required int[] Dimensions { get; init; }
    public required bool IsFloat { get; init; }
    /// <summary>Values of a float matrix; empty for integer matrices.</summary>
    public required double[] Floats { get; init; }
    /// <summary>Values of an integer matrix (signed values are sign-extended); empty for float matrices.</summary>
    public required uint[] Integers { get; init; }
    public int Count => IsFloat ? Floats.Length : Integers.Length;
}

/// <summary>The camera metadata block of an X3F file: texts, property lists and matrices.</summary>
internal sealed class Camf
{
    private const uint IdProperty = 0x50624d43; // "CMbP"
    private const uint IdText = 0x54624d43;     // "CMbT"
    private const uint IdMatrix = 0x4d624d43;   // "CMbM"

    public Dictionary<string, string> Texts { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, Dictionary<string, string>> PropertyLists { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, CamfMatrix> Matrices { get; } = new(StringComparer.Ordinal);

    public Camf(byte[] decoded) => Parse(decoded);

    /// <summary>
    /// Decodes a type 4 CAMF block. The metadata is packed with the same
    /// algorithm as the image planes; each decoded value carries 12 bits.
    /// </summary>
    public static byte[] DecodeType4(ReadOnlySpan<byte> data, uint decodedSize, uint seed, uint blockSize, uint blockCount)
    {
        const int DataOffset = 32;

        var table = new List<(byte Size, byte Code)>();
        for (int p = 0; data[p] != 0; p += 2)
            table.Add((data[p], data[p + 1]));
        var lookup = TrueHuffman.BuildLookup(table);

        var result = new byte[decodedSize];
        int dst = 0;
        bool oddDst = false;
        var bits = new BitReader(data[DataOffset..]);

        Span<int> rowStart = stackalloc int[4] { (int)seed, (int)seed, (int)seed, (int)seed };
        Span<int> acc = stackalloc int[2];

        for (uint row = 0; row < blockCount; row++)
        {
            int oddRow = (int)(row & 1) * 2;
            for (uint col = 0; col < blockSize; col++)
            {
                int oddCol = (int)(col & 1);
                int diff = TrueHuffman.ReadDiff(ref bits, lookup);
                int value = (col < 2 ? rowStart[oddRow + oddCol] : acc[oddCol]) + diff;

                acc[oddCol] = value;
                if (col < 2) rowStart[oddRow + oddCol] = value;

                if (!oddDst)
                {
                    result[dst++] = (byte)((value >> 4) & 0xff);
                    if (dst >= result.Length) return result;
                    result[dst] = (byte)((value << 4) & 0xf0);
                }
                else
                {
                    result[dst++] |= (byte)((value >> 8) & 0x0f);
                    if (dst >= result.Length) return result;
                    result[dst++] = (byte)(value & 0xff);
                    if (dst >= result.Length) return result;
                }
                oddDst = !oddDst;
            }
        }
        return result;
    }

    private void Parse(byte[] d)
    {
        uint U32(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(offset, 4));

        string CString(int offset)
        {
            int end = Array.IndexOf(d, (byte)0, offset);
            if (end < 0) end = d.Length;
            return Encoding.ASCII.GetString(d, offset, end - offset);
        }

        int p = 0;
        while (p + 20 <= d.Length)
        {
            uint id = U32(p);
            if (id is not (IdProperty or IdText or IdMatrix)) break;

            int entrySize = (int)U32(p + 8);
            string name = CString(p + (int)U32(p + 12));
            int v = p + (int)U32(p + 16);

            switch (id)
            {
                case IdText:
                    Texts[name] = Encoding.ASCII.GetString(d, v + 4, (int)U32(v)).TrimEnd('\0');
                    break;

                case IdProperty:
                {
                    int count = (int)U32(v);
                    int offset = (int)U32(v + 4);
                    var list = new Dictionary<string, string>(StringComparer.Ordinal);
                    for (int i = 0; i < count; i++)
                    {
                        string key = CString(p + offset + (int)U32(v + 8 + 8 * i));
                        string value = CString(p + offset + (int)U32(v + 8 + 8 * i + 4));
                        list[key] = value;
                    }
                    PropertyLists[name] = list;
                    break;
                }

                case IdMatrix:
                    Matrices[name] = ReadMatrix(d, p, v);
                    break;
            }

            if (entrySize <= 0) break;
            p += entrySize;
        }
    }

    private static CamfMatrix ReadMatrix(byte[] d, int entry, int v)
    {
        uint U32(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(offset, 4));

        uint type = U32(v);
        int dimCount = (int)U32(v + 4);
        int data = entry + (int)U32(v + 8);

        var dims = new int[dimCount];
        int total = 1;
        for (int i = 0; i < dimCount; i++)
        {
            dims[i] = (int)U32(v + 12 + 12 * i);
            total *= dims[i];
        }

        var floats = Array.Empty<double>();
        var integers = Array.Empty<uint>();
        var span = d.AsSpan();

        switch (type)
        {
            case 3: // 32-bit float
                floats = new double[total];
                for (int i = 0; i < total; i++)
                    floats[i] = BinaryPrimitives.ReadSingleLittleEndian(span.Slice(data + 4 * i, 4));
                break;
            case 0: // signed 16-bit
                integers = new uint[total];
                for (int i = 0; i < total; i++)
                    integers[i] = (uint)BinaryPrimitives.ReadInt16LittleEndian(span.Slice(data + 2 * i, 2));
                break;
            case 1 or 2: // 32-bit
                integers = new uint[total];
                for (int i = 0; i < total; i++)
                    integers[i] = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(data + 4 * i, 4));
                break;
            case 5: // 8-bit
                integers = new uint[total];
                for (int i = 0; i < total; i++)
                    integers[i] = d[data + i];
                break;
            case 6: // unsigned 16-bit
                integers = new uint[total];
                for (int i = 0; i < total; i++)
                    integers[i] = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(data + 2 * i, 2));
                break;
            default:
                throw new InvalidDataException($"Unknown CAMF matrix element type {type}.");
        }

        return new CamfMatrix { Dimensions = dims, IsFloat = type == 3, Floats = floats, Integers = integers };
    }

    public double[]? GetFloats(string name, int count) =>
        Matrices.TryGetValue(name, out var m) && m.IsFloat && m.Count == count ? m.Floats : null;

    public uint[]? GetIntegers(string name, int count) =>
        Matrices.TryGetValue(name, out var m) && !m.IsFloat && m.Count == count ? m.Integers : null;

    public double? GetFloat(string name) => GetFloats(name, 1)?[0];

    public uint? GetUnsigned(string name) => GetIntegers(name, 1)?[0];

    /// <summary>
    /// Looks up the matrix that a property list assigns to a white balance
    /// preset, for example the gains for "Sunlight".
    /// </summary>
    public double[]? GetFloatsForWhiteBalance(string list, string whiteBalance, int count)
    {
        if (!PropertyLists.TryGetValue(list, out var properties)) return null;
        if (!properties.TryGetValue(whiteBalance, out var matrixName))
        {
            // The SD1 writes "Daylight" where the tables say "Sunlight".
            if (whiteBalance != "Daylight" || !properties.TryGetValue("Sunlight", out matrixName)) return null;
        }
        return GetFloats(matrixName, count);
    }
}
