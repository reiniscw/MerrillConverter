using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Dng;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// File test of WP-3.3 and WP-3.4: the border correction tables of every test
/// file, computed from its camera data, against the gain maps of its
/// reference DNGs, and the opcode list that the DNG writer makes of them.
/// </summary>
/// <remarks>
/// The option set R1 has the additional border correction switched on, R2
/// switched off (section 5.4 of the test concept). The prototype stores the
/// factors as 32-bit floating-point numbers and the map spacing and origin as
/// 64-bit numbers; the computed tables must give the same numbers exactly,
/// and the opcode list of a DNG written with them must be byte for byte that
/// of the reference DNG.
/// </remarks>
public class BorderCorrectionFileTests
{
    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void BorderCorrectionTables_EqualTheGainMapsOfTheReferenceDngs(string testFile)
    {
        string path = TestFiles.Require(testFile);
        string r1Path = TestFiles.RequireReferenceDng("R1", testFile);
        string r2Path = TestFiles.RequireReferenceDng("R2", testFile);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        X3fContent x3f = X3fReader.Read(path, cancellationToken);
        var context = new StepContext(cancellationToken);
        PixelRectangle activeArea = ActiveAreaStep.Determine(x3f.CameraData, x3f.RawImage, context);

        BorderCorrectionTables? tables = BorderCorrectionStep.Compute(x3f.CameraData, x3f.Properties, context);
        Assert.NotNull(tables);
        Assert.Empty(context.Notes);

        // The SD1 Merrill has no value for the additional border correction: the
        // product gives the note of SRS-PRC-018, the prototype leaves the correction out silently.
        var r1Context = new StepContext(cancellationToken);
        BorderCorrectionTables r1 = AdditionalBorderCorrectionStep.Apply(tables, x3f.CameraData, x3f.Header, true, r1Context);
        bool hasValue = x3f.CameraData.GetFloatsForWhiteBalance("WhiteBalanceColorShadingFactor", x3f.Header.WhiteBalance, 4) is not null;
        NoteCode[] expectedNotes = hasValue ? [] : [NoteCode.AdditionalBorderCorrectionNotAvailable];
        Assert.Equal(expectedNotes, r1Context.Notes);
        TestContext.Current.SendDiagnosticMessage($"{testFile}: value of the additional border correction {(hasValue ? "present" : "missing")}.");

        BorderCorrectionTables r2 = AdditionalBorderCorrectionStep.Apply(tables, x3f.CameraData, x3f.Header, false, context);
        Assert.Empty(context.Notes);

        AssertSameGainMaps("R1", r1Path, r1, x3f.RawImage, activeArea, x3f);
        AssertSameGainMaps("R2", r2Path, r2, x3f.RawImage, activeArea, x3f);
    }

    private static void AssertSameGainMaps(string optionSet, string referencePath, BorderCorrectionTables tables, RawImage image, PixelRectangle activeArea, X3fContent x3f)
    {
        byte[] referenceList;
        using (TiffFile reference = TiffFile.Open(referencePath))
            referenceList = DngTestContent.RawDirectory(reference)[TiffTag.OpcodeList2].Data;
        IReadOnlyList<GainMap> maps = GainMapReader.Read(referenceList);

        // The map parameters exactly, the factors as 32-bit numbers exactly.
        Assert.Equal(3, maps.Count);
        int differing = 0;
        double largest = 0;
        for (int layer = 0; layer < 3; layer++)
        {
            BorderCorrectionTable table = tables.Layers[layer];
            GainMap map = maps[layer];
            Assert.Equal((0u, 0u, (uint)activeArea.Height, (uint)activeArea.Width), (map.Top, map.Left, map.Bottom, map.Right));
            Assert.Equal(((uint)layer, 1u, 1u, 1u, 1u), (map.Plane, map.Planes, map.RowPitch, map.ColumnPitch, map.MapPlanes));
            Assert.Equal(((uint)table.Rows, (uint)table.Columns), (map.MapPointsV, map.MapPointsH));
            Assert.Equal((double)image.Height / activeArea.Height / (table.Rows - 1), map.MapSpacingV);
            Assert.Equal((double)image.Width / activeArea.Width / (table.Columns - 1), map.MapSpacingH);
            Assert.Equal((double)(-activeArea.Top) / activeArea.Height, map.MapOriginV);
            Assert.Equal((double)(-activeArea.Left) / activeArea.Width, map.MapOriginH);
            for (int j = 0; j < table.Factors.Count; j++)
            {
                if ((float)table.Factors[j] == map.Gains[j]) continue;
                differing++;
                largest = Math.Max(largest, Math.Abs(table.Factors[j] - map.Gains[j]));
            }
        }
        TestContext.Current.SendDiagnosticMessage(
            $"{optionSet}: tables {string.Join(", ", tables.Layers.Select(t => $"{t.Rows}x{t.Columns}"))}; {differing} factors differ, by at most {largest:E3}.");
        Assert.True(differing == 0, $"{optionSet}: {differing} factors differ from the reference DNG, by at most {largest:E3}.");

        // The opcode list that the writer makes of the tables: byte for byte that of the reference DNG.
        var content = new DngContent
        {
            Image = image,
            ActiveArea = activeArea,
            Levels = DngTestContent.Levels,
            Profile = DngTestContent.Profile,
            Previews = DngTestContent.Previews(),
            Rotation = x3f.Header.Rotation,
            Properties = x3f.Properties,
            OriginalFileName = "test.X3F",
            BorderCorrection = tables,
        };
        using TiffFile written = DngTestContent.WriteAndRead(content);
        TiffEntry entry = DngTestContent.RawDirectory(written)[TiffTag.OpcodeList2];
        Assert.Equal(TiffType.Undefined, entry.Type);
        Assert.True(referenceList.AsSpan().SequenceEqual(entry.Data), $"{optionSet}: the written OpcodeList2 differs from that of the reference DNG.");
    }
}
