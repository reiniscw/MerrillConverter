using System.Buffers.Binary;
using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.Tests.Processing;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Dng;

/// <summary>The border correction tables in the DNG as gain maps (WP-3.3, WP-3.4; SRS-DNG-007, SRS-PRC-015).</summary>
public class GainMapWriterTests
{
    /// <summary>Stored image 41 x 29 pixels, active area from (3, 2) to (37, 27): 34 x 25 pixels.</summary>
    private const int Width = 41, Height = 29;

    private static readonly PixelRectangle ActiveArea = new(3, 2, 37, 27);

    /// <summary>
    /// Tables of different sizes per layer, with the additional border
    /// correction applied to them.
    /// </summary>
    private static BorderCorrectionTables Tables()
    {
        (int Rows, int Columns)[] sizes = [(4, 5), (3, 3), (6, 4)];
        var tables = new BorderCorrectionTables(
        [.. sizes.Select((size, layer) => new BorderCorrectionTable(size.Rows, size.Columns,
            [.. Enumerable.Range(0, size.Rows * size.Columns).Select(i => 1.0 + 0.07 * layer + 0.013 * i + 0.0001 * i * i)]))]);

        var camera = new CameraData
        {
            PropertyLists = new Dictionary<string, PropertyList> { ["WhiteBalanceColorShadingFactor"] = new([new("Auto", "Shading")]) },
            Matrices = new Dictionary<string, CameraDataMatrix> { ["Shading"] = CameraDataMatrix.FromFloats([2, 2], [0.04, 0.12, -0.03, 0.06]) },
        };
        var context = new StepContext();
        BorderCorrectionTables corrected = AdditionalBorderCorrectionStep.Apply(tables, camera, new X3fHeader(3, 0, 0, "Auto", "Neutral"), true, context);
        Assert.Empty(context.Notes);
        return corrected;
    }

    private static DngContent Content(BorderCorrectionTables? tables, RawImage? image = null, PixelRectangle? activeArea = null)
    {
        DngContent content = DngTestContent.Create(image ?? DngTestContent.RandomImage(Width, Height), activeArea: activeArea ?? ActiveArea);
        return new DngContent
        {
            Image = content.Image,
            ActiveArea = content.ActiveArea,
            Levels = content.Levels,
            Profile = content.Profile,
            Previews = content.Previews,
            Rotation = content.Rotation,
            Properties = content.Properties,
            OriginalFileName = content.OriginalFileName,
            BorderCorrection = tables,
        };
    }

    // ---- TC-U-43 ----------------------------------------------------------

    [Fact]
    public void TC_U_43_OneGainMapPerLayerOverTheWholeActiveArea()
    {
        BorderCorrectionTables tables = Tables();

        using TiffFile file = DngTestContent.WriteAndRead(Content(tables));

        IReadOnlyList<GainMap> maps = GainMapReader.Read(DngTestContent.RawDirectory(file));
        Assert.Equal(3, maps.Count);
        for (int layer = 0; layer < 3; layer++)
        {
            GainMap map = maps[layer];
            Assert.Equal((0u, 0u, (uint)ActiveArea.Height, (uint)ActiveArea.Width), (map.Top, map.Left, map.Bottom, map.Right));
            Assert.Equal(((uint)layer, 1u, 1u, 1u, 1u), (map.Plane, map.Planes, map.RowPitch, map.ColumnPitch, map.MapPlanes));
            Assert.Equal(((uint)tables.Layers[layer].Rows, (uint)tables.Layers[layer].Columns), (map.MapPointsV, map.MapPointsH));
            Assert.Equal(tables.Layers[layer].Factors.Select(factor => (float)factor), map.Gains);
        }
    }

    [Fact]
    public void TC_U_43_AtEveryPixelOfTheActiveArea_TheGainMapsGiveTheBorderCorrection()
    {
        BorderCorrectionTables tables = Tables();

        using TiffFile file = DngTestContent.WriteAndRead(Content(tables));

        IReadOnlyList<GainMap> maps = GainMapReader.Read(DngTestContent.RawDirectory(file));
        double largest = 0;
        for (int row = 0; row < ActiveArea.Height; row++)
            for (int column = 0; column < ActiveArea.Width; column++)
            {
                // The pixel in the stored image and its centre in relative positions of the stored image.
                double relativeX = (column + ActiveArea.Left + 0.5) / Width, relativeY = (row + ActiveArea.Top + 0.5) / Height;
                for (int layer = 0; layer < 3; layer++)
                {
                    GainMap map = Assert.Single(maps, map => map.Applies(row, column, layer));
                    double expected = tables.Layers[layer].Interpolate(relativeX, relativeY);
                    double actual = map.Evaluate(row, column, ActiveArea.Width, ActiveArea.Height);
                    largest = Math.Max(largest, Math.Abs(actual - expected) / expected);
                }
            }

        // The factors are stored as 32-bit floating-point numbers: a relative error of at most 2^-24 per point.
        Assert.True(largest < 1e-7, $"Largest relative difference {largest:E3}.");
    }

    [Fact]
    public void TC_U_43_OpcodeListIsBigEndianWithTheValuesOfThePrototype()
    {
        BorderCorrectionTables tables = Tables();

        using TiffFile file = DngTestContent.WriteAndRead(Content(tables));

        TiffEntry entry = DngTestContent.RawDirectory(file)[TiffTag.OpcodeList2];
        Assert.True(file.IsLittleEndian);
        Assert.Equal(TiffType.Undefined, entry.Type);
        byte[] list = entry.Data;
        Assert.Equal(3u, BinaryPrimitives.ReadUInt32BigEndian(list));

        // First opcode: GainMap (9), version 1.3.0.0, flags 0, 76 bytes of parameters plus 4 per factor.
        Assert.Equal(9u, BinaryPrimitives.ReadUInt32BigEndian(list.AsSpan(4)));
        Assert.Equal(0x01030000u, BinaryPrimitives.ReadUInt32BigEndian(list.AsSpan(8)));
        Assert.Equal(0u, BinaryPrimitives.ReadUInt32BigEndian(list.AsSpan(12)));
        Assert.Equal((uint)(76 + 4 * 20), BinaryPrimitives.ReadUInt32BigEndian(list.AsSpan(16)));
        Assert.Equal(4 + 3 * 16 + 3 * 76 + 4 * (20 + 9 + 24), list.Length);

        IReadOnlyList<GainMap> maps = GainMapReader.Read(list);
        for (int layer = 0; layer < 3; layer++)
        {
            BorderCorrectionTable table = tables.Layers[layer];
            Assert.Equal((0x01030000u, 0u), (maps[layer].Version, maps[layer].Flags));
            Assert.Equal((double)Height / ActiveArea.Height / (table.Rows - 1), maps[layer].MapSpacingV);
            Assert.Equal((double)Width / ActiveArea.Width / (table.Columns - 1), maps[layer].MapSpacingH);
            Assert.Equal(-(double)ActiveArea.Top / ActiveArea.Height, maps[layer].MapOriginV);
            Assert.Equal(-(double)ActiveArea.Left / ActiveArea.Width, maps[layer].MapOriginH);
        }
    }

    [Fact]
    public void Write_ActiveAreaAtTheTopLeftCorner_OriginIsPositiveZero()
    {
        using TiffFile file = DngTestContent.WriteAndRead(Content(Tables(), activeArea: new PixelRectangle(0, 0, 30, 20)));

        foreach (GainMap map in GainMapReader.Read(DngTestContent.RawDirectory(file)))
        {
            Assert.Equal(0L, BitConverter.DoubleToInt64Bits(map.MapOriginV));
            Assert.Equal(0L, BitConverter.DoubleToInt64Bits(map.MapOriginH));
        }
    }

    [Fact]
    public void Write_WithoutTables_HasNoOpcodeList()
    {
        using TiffFile file = DngTestContent.WriteAndRead(Content(null));

        Assert.DoesNotContain(file.AllDirectories, directory => directory.Contains(TiffTag.OpcodeList2));
    }

    [Fact]
    public void Write_WithTables_OpcodeListOnlyInTheRawImageDirectory()
    {
        using TiffFile file = DngTestContent.WriteAndRead(Content(Tables()));

        TiffDirectory raw = DngTestContent.RawDirectory(file);
        Assert.Equal([raw], file.AllDirectories.Where(directory => directory.Contains(TiffTag.OpcodeList2)));
        Assert.Equal(raw.Tags.Order(), raw.Tags);
    }

    // ---- TC-U-18 ----------------------------------------------------------

    /// <summary>
    /// The same synthetic data written with and without border correction
    /// tables computed by the steps of WP-3.3 and WP-3.4: the layer values in
    /// the DNG are the same and equal those that the processing produced.
    /// </summary>
    /// <remarks>
    /// The steps that compute the tables do not take the image data. The
    /// conversion of one file (WP-2.11) passes the same image to the writer
    /// either way; this test covers the steps and the writer.
    /// </remarks>
    [Fact]
    public void TC_U_18_WithAndWithoutBorderCorrectionTables_TheWrittenLayerValuesAreTheSame()
    {
        RawImage image = DngTestContent.RandomImage(Width, Height, seed: 18);
        ushort[] processed = (ushort[])image.Data.Clone();
        CameraData camera = BorderCorrectionTestData.Camera(
            [CalibrationSet.Create("SpatialGainsProps_4_32", 1), CalibrationSet.Create("SpatialGainsProps_8_32", 2)],
            captureAperture: 5.6, change: (lists, matrices) =>
            {
                lists["WhiteBalanceColorShadingFactor"] = new([new("Auto", "Shading")]);
                matrices["Shading"] = CameraDataMatrix.FromFloats([2, 2], [0.04, 0.12, -0.03, 0.06]);
            });
        var context = new StepContext();
        BorderCorrectionTables? tables = BorderCorrectionStep.Compute(camera, BorderCorrectionTestData.Properties(32), context);
        Assert.NotNull(tables);
        tables = AdditionalBorderCorrectionStep.Apply(tables, camera, new X3fHeader(3, 0, 0, "Auto", "Neutral"), true, context);
        Assert.Empty(context.Notes);
        Assert.Equal(processed, image.Data);

        using TiffFile with = DngTestContent.WriteAndRead(Content(tables, image));
        using TiffFile without = DngTestContent.WriteAndRead(Content(null, image));

        Assert.True(DngTestContent.RawDirectory(with).Contains(TiffTag.OpcodeList2));
        Assert.Equal(processed, DngImageReader.ReadSamples16(with, DngTestContent.RawDirectory(with)));
        Assert.Equal(processed, DngImageReader.ReadSamples16(without, DngTestContent.RawDirectory(without)));
        Assert.Equal(processed, image.Data);
    }
}
