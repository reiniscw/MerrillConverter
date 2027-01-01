using System.Buffers.Binary;
using MerrillConverter.Core.Processing;

namespace MerrillConverter.Core.Dng;

/// <summary>
/// The value of <c>OpcodeList2</c> (SRS-DNG-007): one <c>GainMap</c> opcode
/// per layer, placed as <see cref="BorderCorrectionTable"/> describes.
/// </summary>
/// <remarks>
/// An opcode list is stored in big-endian byte order whatever the byte order
/// of the file (DNG specification 1.4, chapter 7). The values are those of
/// the prototype (<c>Prototype/MerrillProto/DngWriter.cs</c>): opcode
/// version 1.3.0.0, flags 0, map spacing and origin as 64-bit and the factors
/// as 32-bit floating-point numbers.
/// </remarks>
internal static class GainMapOpcodeList
{
    /// <summary>The tag <c>OpcodeList2</c> (DNG 1.4), of type UNDEFINED.</summary>
    public const ushort Tag = 51009;

    private const uint GainMapId = 9;
    private const uint OpcodeVersion = 0x01030000;
    private const uint Flags = 0;

    /// <summary>Bytes of the parameters of a <c>GainMap</c> before its factors.</summary>
    private const int FixedParameterLength = 76;

    /// <summary>Builds the opcode list.</summary>
    /// <param name="tables">The border correction tables; each spans the stored image.</param>
    /// <param name="imageWidth">Width of the stored image.</param>
    /// <param name="imageHeight">Height of the stored image.</param>
    /// <param name="activeArea">The active area, to which the opcodes of <c>OpcodeList2</c> are applied.</param>
    public static byte[] Build(BorderCorrectionTables tables, int imageWidth, int imageHeight, PixelRectangle activeArea)
    {
        int length = 4;
        foreach (BorderCorrectionTable table in tables.Layers)
            length += 16 + FixedParameterLength + 4 * table.Factors.Count;

        var bytes = new byte[length];
        int position = 0;
        void U32(uint value) { BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(position), value); position += 4; }
        void F64(double value) { BinaryPrimitives.WriteDoubleBigEndian(bytes.AsSpan(position), value); position += 8; }
        void F32(float value) { BinaryPrimitives.WriteSingleBigEndian(bytes.AsSpan(position), value); position += 4; }

        int activeWidth = activeArea.Width, activeHeight = activeArea.Height;
        U32((uint)tables.Layers.Count);
        for (int layer = 0; layer < tables.Layers.Count; layer++)
        {
            BorderCorrectionTable table = tables.Layers[layer];
            U32(GainMapId);
            U32(OpcodeVersion);
            U32(Flags);
            U32((uint)(FixedParameterLength + 4 * table.Factors.Count));

            // The whole active area: top, left, bottom, right.
            U32(0);
            U32(0);
            U32((uint)activeHeight);
            U32((uint)activeWidth);
            U32((uint)layer);                // plane
            U32(1);                          // planes
            U32(1);                          // row pitch
            U32(1);                          // column pitch
            U32((uint)table.Rows);           // map points, vertical
            U32((uint)table.Columns);        // map points, horizontal
            F64((double)imageHeight / activeHeight / (table.Rows - 1));     // map spacing, vertical
            F64((double)imageWidth / activeWidth / (table.Columns - 1));    // map spacing, horizontal
            // The negation comes first, so that an origin of 0 is +0, as in the prototype.
            F64((double)(-activeArea.Top) / activeHeight);                  // map origin, vertical
            F64((double)(-activeArea.Left) / activeWidth);                  // map origin, horizontal
            U32(1);                          // map planes
            foreach (double factor in table.Factors) F32((float)factor);
        }
        return bytes;
    }
}
