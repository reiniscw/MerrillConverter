using System.Buffers.Binary;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Helpers;

/// <summary>Reads the border correction tables back out of a DNG.</summary>
internal static class BorderCorrectionReader
{
    /// <summary>
    /// The border correction tables from the gain maps (DNG specification,
    /// opcode <c>GainMap</c>); checks that the maps are placed as
    /// <see cref="BorderCorrectionTable"/> describes.
    /// </summary>
    public static BorderCorrectionTables ReadTables(byte[] list, int imageWidth, int imageHeight, PixelRectangle activeArea)
    {
        int position = 0;
        uint U32() { uint v = BinaryPrimitives.ReadUInt32BigEndian(list.AsSpan(position)); position += 4; return v; }
        double F64() { double v = BinaryPrimitives.ReadDoubleBigEndian(list.AsSpan(position)); position += 8; return v; }

        var tables = new BorderCorrectionTable[3];
        uint count = U32();
        Assert.Equal(3u, count);
        for (int i = 0; i < count; i++)
        {
            Assert.Equal(9u, U32());                                 // GainMap
            position += 12;                                          // version, flags, size
            Assert.Equal(new uint[] { 0, 0, (uint)activeArea.Height, (uint)activeArea.Width }, new[] { U32(), U32(), U32(), U32() });
            int plane = (int)U32();
            position += 12;                                          // planes, row pitch, column pitch
            int rows = (int)U32(), columns = (int)U32();
            double spacingV = F64(), spacingH = F64(), originV = F64(), originH = F64();
            Assert.Equal(1u, U32());                                 // map planes

            Assert.Equal((double)imageHeight / activeArea.Height / (rows - 1), spacingV, 12);
            Assert.Equal((double)imageWidth / activeArea.Width / (columns - 1), spacingH, 12);
            Assert.Equal(-(double)activeArea.Top / activeArea.Height, originV, 12);
            Assert.Equal(-(double)activeArea.Left / activeArea.Width, originH, 12);

            var factors = new double[rows * columns];
            for (int j = 0; j < factors.Length; j++)
            {
                factors[j] = BinaryPrimitives.ReadSingleBigEndian(list.AsSpan(position));
                position += 4;
            }
            tables[plane] = new BorderCorrectionTable(rows, columns, factors);
        }
        return new BorderCorrectionTables(tables);
    }
}
