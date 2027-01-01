using System.Buffers.Binary;
using System.Runtime.InteropServices;
using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.Tests.Preview;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// File test of the preview images (WP-2.7): the renderer, given the
/// processed layer values and the values of a reference DNG of the
/// prototype, renders the image that the simple computation of the test
/// project gives (<see cref="PreviewCalculation"/>), which in turn gives the
/// small preview image of that DNG.
/// </summary>
/// <remarks>
/// The reference DNGs (option sets R1 and R2) hold the raw image
/// uncompressed, after all processing steps of the prototype, from which
/// the prototype rendered its previews. Black and white level, active area
/// and the border correction tables (<c>OpcodeList2</c>) are read from the
/// raw image directory; the white balance gains from <c>AsShotNeutral</c>,
/// <c>M</c> from <c>ColorMatrix1</c> and the ISO scaling from
/// <c>BaselineExposure</c> (SRS-COL-006, SRS-COL-007, SRS-COL-011). These
/// tags are stored as rationals with 4 to 6 decimals, which can move a pixel
/// by 1 of 255; this is the tolerance of TC-F-02 for the small preview image.
/// The full comparison of the converted file follows in TC-F-02 (phase P3).
/// </remarks>
public class PreviewFileTests
{
    public static TheoryData<string, string> Files() => new()
    {
        { "R1", "DP1Merrill/_SDI0016.X3F" },
        { "R1", "DP2Merrill/_SDI0007.X3F" },
        { "R1", "DP3Merrill/_P3M9383.X3F" },
        { "R1", "SD1Merrill/SDIM0042.X3F" },
        { "R2", "Acceptance/DP2Merrill/DP2M1726.X3F" },
    };

    [Theory]
    [MemberData(nameof(Files))]
    public void Render_ProcessedImageOfReferenceDng_GivesTheCalculatedPreviewImage(string optionSet, string testFile)
    {
        string path = TestFiles.RequireReferenceDng(optionSet, testFile);
        var dng = new TiffFile(File.ReadAllBytes(path));

        var main = dng.ReadDirectory(dng.FirstDirectory);
        uint[] subDirectories = dng.Integers(main, 330);
        var raw = dng.ReadDirectory(subDirectories[0]);
        var jpeg = dng.ReadDirectory(subDirectories[1]);

        var image = ReadRawImage(dng, raw);
        uint[] area = dng.Integers(raw, 50829);
        var activeArea = new PixelRectangle((int)area[1], (int)area[0], (int)area[3], (int)area[2]);
        var levels = new BlackAndWhiteLevel(dng.Rationals(raw, 50714), [.. dng.Integers(raw, 50717).Select(v => (int)v)]);
        double[] gains = [.. dng.Rationals(main, 50728).Select(neutral => 1 / neutral)];
        double[] cameraToXyz = PreviewTestData.Inverse(dng.Rationals(main, 50721));
        double isoScaling = ToneCurve.CameraWhite * Math.Pow(2, dng.Rationals(main, 50730)[0]) / gains.Min();
        var colors = new ColorValues(gains, [1, 1, 1], cameraToXyz, isoScaling);
        var tables = raw.ContainsKey(51009) ? BorderCorrectionReader.ReadTables(dng.Bytes(raw, 51009), image.Width, image.Height, activeArea) : null;

        var previews = PreviewRenderer.Render(image, activeArea, levels, colors, tables, false, new StepContext(TestContext.Current.CancellationToken));

        int width = (int)dng.Integers(main, 256)[0], height = (int)dng.Integers(main, 257)[0];
        Assert.Equal((width, height), (previews.SmallImage.Width, previews.SmallImage.Height));
        byte[] Calculate(bool perChannel) => PreviewCalculation.Render(image.Data, image.Width, activeArea, levels.BlackLevel,
            [.. levels.WhiteLevel.Select(level => (double)level)], gains, cameraToXyz, isoScaling, tables,
            PreviewRenderer.GetSmallImageFactor(activeArea.Width, activeArea.Height), perChannel);
        // The calculation of the test project gives the image of the prototype with the
        // tone curve of the prototype, and that of the product with the one of SRS-PRV-016.
        PreviewComparison.AssertClose($"{testFile}, prototype", dng.Bytes((int)dng.Integers(main, 273)[0], width * height * 3), Calculate(true));
        PreviewComparison.AssertClose($"{testFile}, product", Calculate(false), previews.SmallImage.Pixels);

        Assert.Equal((dng.Integers(jpeg, 256)[0], dng.Integers(jpeg, 257)[0]),
            ((uint)previews.JpegImage.Width, (uint)previews.JpegImage.Height));
    }

    private static RawImage ReadRawImage(TiffFile dng, Dictionary<ushort, TiffEntry> raw)
    {
        Assert.Equal(1u, dng.Integers(raw, 259)[0]);                 // Compression: none
        Assert.Equal(new uint[] { 16, 16, 16 }, dng.Integers(raw, 258));
        var image = new RawImage((int)dng.Integers(raw, 256)[0], (int)dng.Integers(raw, 257)[0]);
        var target = MemoryMarshal.AsBytes(image.Data.AsSpan());
        uint[] offsets = dng.Integers(raw, 273), counts = dng.Integers(raw, 279);
        int position = 0;
        for (int i = 0; i < offsets.Length; i++)
        {
            dng.Data.AsSpan((int)offsets[i], (int)counts[i]).CopyTo(target[position..]);
            position += (int)counts[i];
        }
        Assert.Equal(target.Length, position);
        if (!BitConverter.IsLittleEndian)
            for (int i = 0; i < image.Data.Length; i++) image.Data[i] = BinaryPrimitives.ReverseEndianness(image.Data[i]);
        return image;
    }

    private sealed record TiffEntry(ushort Type, uint Count, int ValuePosition);

    /// <summary>The few parts of a little-endian TIFF file that this test reads.</summary>
    private sealed class TiffFile(byte[] data)
    {
        public byte[] Data { get; } = data;

        public uint FirstDirectory => BinaryPrimitives.ReadUInt32LittleEndian(Data.AsSpan(4));

        public Dictionary<ushort, TiffEntry> ReadDirectory(uint offset)
        {
            Assert.Equal((byte)'I', Data[0]);
            int count = BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan((int)offset));
            var entries = new Dictionary<ushort, TiffEntry>();
            for (int i = 0; i < count; i++)
            {
                int entry = (int)offset + 2 + 12 * i;
                ushort tag = BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(entry));
                ushort type = BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(entry + 2));
                uint valueCount = BinaryPrimitives.ReadUInt32LittleEndian(Data.AsSpan(entry + 4));
                int size = type switch { 3 => 2, 4 or 11 => 4, 5 or 10 or 12 => 8, _ => 1 } * (int)valueCount;
                int position = size <= 4 ? entry + 8 : (int)BinaryPrimitives.ReadUInt32LittleEndian(Data.AsSpan(entry + 8));
                entries[tag] = new TiffEntry(type, valueCount, position);
            }
            return entries;
        }

        public uint[] Integers(Dictionary<ushort, TiffEntry> directory, ushort tag)
        {
            var entry = directory[tag];
            return [.. Enumerable.Range(0, (int)entry.Count).Select(i => entry.Type == 3
                ? BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(entry.ValuePosition + 2 * i))
                : BinaryPrimitives.ReadUInt32LittleEndian(Data.AsSpan(entry.ValuePosition + 4 * i)))];
        }

        public double[] Rationals(Dictionary<ushort, TiffEntry> directory, ushort tag)
        {
            var entry = directory[tag];
            Assert.Contains(entry.Type, new ushort[] { 5, 10 });
            return [.. Enumerable.Range(0, (int)entry.Count).Select(i =>
            {
                var span = Data.AsSpan(entry.ValuePosition + 8 * i);
                return entry.Type == 5
                    ? (double)BinaryPrimitives.ReadUInt32LittleEndian(span) / BinaryPrimitives.ReadUInt32LittleEndian(span[4..])
                    : (double)BinaryPrimitives.ReadInt32LittleEndian(span) / BinaryPrimitives.ReadInt32LittleEndian(span[4..]);
            })];
        }

        public byte[] Bytes(Dictionary<ushort, TiffEntry> directory, ushort tag) =>
            Bytes(directory[tag].ValuePosition, (int)directory[tag].Count);

        public byte[] Bytes(int position, int length) => Data.AsSpan(position, length).ToArray();
    }
}
