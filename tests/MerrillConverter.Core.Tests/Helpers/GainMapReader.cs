using System.Buffers.Binary;

namespace MerrillConverter.Core.Tests.Helpers;

/// <summary>
/// One <c>GainMap</c> opcode (DNG specification 1.4, chapter 7) with all its
/// parameters as stored, and its evaluation at a pixel as a DNG reader does it.
/// </summary>
/// <remarks>
/// The opcodes of <c>OpcodeList2</c> are applied to the image after it has
/// been cropped to the active area, so a pixel position is counted from the
/// top-left pixel of the active area, and the image of <see cref="Evaluate"/>
/// has the size of the active area.
/// </remarks>
internal sealed record GainMap(
    uint Version, uint Flags,
    uint Top, uint Left, uint Bottom, uint Right,
    uint Plane, uint Planes, uint RowPitch, uint ColumnPitch,
    uint MapPointsV, uint MapPointsH,
    double MapSpacingV, double MapSpacingH, double MapOriginV, double MapOriginH,
    uint MapPlanes, float[] Gains)
{
    /// <summary>
    /// Whether the opcode changes the value of <paramref name="plane"/> at the
    /// pixel in <paramref name="row"/> and <paramref name="column"/>: inside
    /// the area, on its row and column pitch, and among its planes.
    /// </summary>
    public bool Applies(long row, long column, long plane) =>
        row >= Top && row < Bottom && column >= Left && column < Right &&
        (row - Top) % RowPitch == 0 && (column - Left) % ColumnPitch == 0 &&
        plane >= Plane && plane < Plane + Planes;

    /// <summary>
    /// The gain at the centre of a pixel of an image of
    /// <paramref name="imageWidth"/> x <paramref name="imageHeight"/> pixels.
    /// </summary>
    /// <remarks>
    /// The image spans the relative positions 0 to 1 in both directions; the
    /// centre of the pixel in <paramref name="row"/> lies at
    /// <c>(row + 0.5) / imageHeight</c>. Map point <c>i</c> lies at
    /// <c>MapOriginV + i * MapSpacingV</c> (horizontally alike). Between the
    /// points the gain is interpolated linearly in both directions; outside
    /// the points the nearest edge point applies. With several map planes the
    /// plane <paramref name="mapPlane"/> is used.
    /// </remarks>
    public double Evaluate(long row, long column, int imageWidth, int imageHeight, int mapPlane = 0)
    {
        double rowIndex = ((row + 0.5) / imageHeight - MapOriginV) / MapSpacingV;
        double columnIndex = ((column + 0.5) / imageWidth - MapOriginH) / MapSpacingH;
        var (row1, row2, rowFraction) = Neighbours(rowIndex, MapPointsV);
        var (column1, column2, columnFraction) = Neighbours(columnIndex, MapPointsH);

        double Gain(uint r, uint c) => Gains[(r * MapPointsH + c) * MapPlanes + mapPlane];
        double upper = Gain(row1, column1) + columnFraction * (Gain(row1, column2) - Gain(row1, column1));
        double lower = Gain(row2, column1) + columnFraction * (Gain(row2, column2) - Gain(row2, column1));
        return upper + rowFraction * (lower - upper);
    }

    private static (uint First, uint Second, double Fraction) Neighbours(double index, uint points)
    {
        uint last = points - 1;
        if (index <= 0) return (0, 0, 0);
        if (index >= last) return (last, last, 0);
        uint first = (uint)Math.Floor(index);
        return (first, first + 1, index - first);
    }
}

/// <summary>
/// Test helper (section 8 of the test concept): reads an opcode list
/// (<c>OpcodeList1</c> to <c>OpcodeList3</c> of DNG 1.4) whose opcodes are all
/// <c>GainMap</c>, written after the DNG specification independently of the
/// DNG writer of the library. An opcode list is big-endian whatever the byte
/// order of the file.
/// </summary>
internal static class GainMapReader
{
    /// <summary>The identifier of the opcode <c>GainMap</c>.</summary>
    public const uint GainMapId = 9;

    /// <summary>The gain maps of <c>OpcodeList2</c> of an image directory.</summary>
    /// <exception cref="KeyNotFoundException">The directory has no <c>OpcodeList2</c>.</exception>
    public static IReadOnlyList<GainMap> Read(TiffDirectory directory)
    {
        TiffEntry entry = directory[TiffTag.OpcodeList2];
        if (entry.Type != TiffType.Undefined) throw new InvalidDataException($"OpcodeList2 has the type {entry.Type}, not UNDEFINED.");
        return Read(entry.Data);
    }

    /// <summary>The gain maps of an opcode list.</summary>
    /// <exception cref="InvalidDataException">An opcode is not a <c>GainMap</c>, or the list is not consistent.</exception>
    public static IReadOnlyList<GainMap> Read(byte[] list)
    {
        int position = 0;
        uint U32()
        {
            uint value = BinaryPrimitives.ReadUInt32BigEndian(list.AsSpan(position, 4));
            position += 4;
            return value;
        }
        double F64()
        {
            double value = BinaryPrimitives.ReadDoubleBigEndian(list.AsSpan(position, 8));
            position += 8;
            return value;
        }

        uint count = U32();
        var maps = new List<GainMap>((int)count);
        for (int i = 0; i < count; i++)
        {
            uint id = U32(), version = U32(), flags = U32(), size = U32();
            if (id != GainMapId) throw new InvalidDataException($"Opcode {i} has the identifier {id}, not {GainMapId} (GainMap).");
            int end = checked(position + (int)size);

            uint top = U32(), left = U32(), bottom = U32(), right = U32();
            uint plane = U32(), planes = U32(), rowPitch = U32(), columnPitch = U32();
            uint pointsV = U32(), pointsH = U32();
            double spacingV = F64(), spacingH = F64(), originV = F64(), originH = F64();
            uint mapPlanes = U32();
            var gains = new float[checked(pointsV * pointsH * mapPlanes)];
            for (int j = 0; j < gains.Length; j++)
            {
                gains[j] = BinaryPrimitives.ReadSingleBigEndian(list.AsSpan(position, 4));
                position += 4;
            }
            if (position != end)
                throw new InvalidDataException($"Opcode {i} states {size} bytes of parameters, but its parameters take {size - (end - position)}.");

            maps.Add(new GainMap(version, flags, top, left, bottom, right, plane, planes, rowPitch, columnPitch,
                pointsV, pointsH, spacingV, spacingH, originV, originH, mapPlanes, gains));
        }
        if (position != list.Length)
            throw new InvalidDataException($"The opcode list has {list.Length - position} bytes after its last opcode.");
        return maps;
    }
}
