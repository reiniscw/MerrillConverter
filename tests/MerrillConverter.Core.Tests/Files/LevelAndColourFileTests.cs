using System.Buffers.Binary;
using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// File test of WP-2.2 to WP-2.4: levels, active area, colour values and
/// colour profile of every test file against the fields of its reference DNGs.
/// </summary>
/// <remarks>
/// The prototype writes the fields as fractions with fixed denominators:
/// <c>BlackLevel</c> as RATIONAL with 10000, <c>AsShotNeutral</c> as RATIONAL
/// with 1000000, the matrices and <c>BaselineExposure</c> as SRATIONAL with
/// 1000000. A computed value therefore agrees with the stored one within
/// half a step of its denominator; the tolerance adds 1e-9 for the rounding
/// of the floating-point calculation. <c>WhiteLevel</c> and
/// <c>ActiveArea</c> are whole numbers and agree exactly.
/// </remarks>
public class LevelAndColourFileTests
{
    private const double Margin = 1e-9;
    private const double BlackLevelTolerance = 0.5 / 10000 + Margin;
    private const double MillionthTolerance = 0.5 / 1000000 + Margin;

    // Fields of the DNG (DNG specification 1.4).
    private const ushort NewSubFileType = 254, SubIfds = 330;
    private const ushort BlackLevelTag = 50714, WhiteLevelTag = 50717, ActiveAreaTag = 50829;
    private const ushort ColorMatrix1Tag = 50721, CameraCalibration1Tag = 50723, AsShotNeutralTag = 50728;
    private const ushort BaselineExposureTag = 50730, ForwardMatrix1Tag = 50964;

    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void LevelsActiveAreaAndColourProfile_AgreeWithTheReferenceDngs(string testFile)
    {
        string path = TestFiles.Require(testFile);
        var r1 = TiffFields.Read(TestFiles.RequireReferenceDng("R1", testFile));
        var r2 = TiffFields.Read(TestFiles.RequireReferenceDng("R2", testFile));
        var content = TestFiles.AsReadByThePrototype(X3fReader.Read(path, TestContext.Current.CancellationToken));
        var context = new StepContext(TestContext.Current.CancellationToken);

        var levels = LevelStep.Determine(content.CameraData, content.RawImage, context);
        var activeArea = ActiveAreaStep.Determine(content.CameraData, content.RawImage, context);
        var values = ColorValuesStep.Compute(content.CameraData, content.Header, content.Properties, colorModeMatrix: false, context);
        var profile = ColorProfileStep.Compute(values, false, context);
        Assert.Empty(context.Notes);

        // R1: colour noise reduction off (levels in the steps of the X3F file), colour matrix of the colour mode off.
        AssertClose(r1.Raw[BlackLevelTag], levels.BlackLevel, BlackLevelTolerance);
        Assert.Equal(r1.Raw[WhiteLevelTag], levels.WhiteLevel.Select(value => (double)value));
        Assert.Equal(r1.Raw[ActiveAreaTag], new double[] { activeArea.Top, activeArea.Left, activeArea.Bottom, activeArea.Right });
        AssertProfile(r1, profile);

        // R2: colour matrix of the colour mode on.
        var modeContext = new StepContext(TestContext.Current.CancellationToken);
        var modeValues = ColorValuesStep.Compute(content.CameraData, content.Header, content.Properties, colorModeMatrix: true, modeContext);
        Assert.Empty(modeContext.Notes);
        AssertProfile(r2, ColorProfileStep.Compute(modeValues, false, modeContext));
    }

    private static void AssertProfile(TiffFields reference, ColorProfile profile)
    {
        AssertClose(reference.Main[AsShotNeutralTag], profile.AsShotNeutral, MillionthTolerance);
        AssertClose(reference.Main[ColorMatrix1Tag], profile.Main.ColorMatrix1, MillionthTolerance);
        AssertClose(reference.Main[ForwardMatrix1Tag], profile.Main.ForwardMatrix1, MillionthTolerance);
        AssertClose(reference.Main[CameraCalibration1Tag], profile.CameraCalibration1, MillionthTolerance);
        AssertClose(reference.Main[BaselineExposureTag], [profile.BaselineExposure], MillionthTolerance);
    }

    private static void AssertClose(IReadOnlyList<double> expected, IReadOnlyList<double> actual, double tolerance)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++)
            Assert.True(Math.Abs(expected[i] - actual[i]) <= tolerance,
                $"Value {i}: expected {expected[i]:R}, computed {actual[i]:R}, tolerance {tolerance:R}.");
    }

    /// <summary>
    /// The numeric fields of the first directory and of the directory of the
    /// raw image (the sub-directory with <c>NewSubFileType</c> 0, or the first
    /// directory itself) of a little-endian TIFF file. Only the types BYTE,
    /// SHORT, LONG, RATIONAL and SRATIONAL are read.
    /// </summary>
    private sealed class TiffFields
    {
        public required Dictionary<ushort, double[]> Main { get; init; }

        public required Dictionary<ushort, double[]> Raw { get; init; }

        public static TiffFields Read(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            Assert.True(file[0] == 'I' && file[1] == 'I' && BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(2)) == 42, "Not a little-endian TIFF file.");

            var main = ReadDirectory(file, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4)));
            var raw = main;
            if (main.TryGetValue(SubIfds, out double[]? offsets))
                raw = offsets.Select(offset => ReadDirectory(file, (uint)offset))
                    .Single(directory => directory.TryGetValue(NewSubFileType, out double[]? type) && type[0] == 0);
            return new TiffFields { Main = main, Raw = raw };
        }

        private static Dictionary<ushort, double[]> ReadDirectory(byte[] file, uint offset)
        {
            var fields = new Dictionary<ushort, double[]>();
            int count = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan((int)offset));
            for (int i = 0; i < count; i++)
            {
                var entry = file.AsSpan((int)offset + 2 + 12 * i, 12);
                ushort tag = BinaryPrimitives.ReadUInt16LittleEndian(entry);
                ushort type = BinaryPrimitives.ReadUInt16LittleEndian(entry[2..]);
                int valueCount = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]);
                int size = type switch { 1 => 1, 3 => 2, 4 => 4, 5 or 10 => 8, _ => 0 };
                if (size == 0) continue;

                var data = size * valueCount <= 4
                    ? entry.Slice(8, size * valueCount)
                    : file.AsSpan((int)BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]), size * valueCount);
                var values = new double[valueCount];
                for (int v = 0; v < valueCount; v++)
                {
                    var item = data.Slice(v * size, size);
                    values[v] = type switch
                    {
                        1 => item[0],
                        3 => BinaryPrimitives.ReadUInt16LittleEndian(item),
                        4 => BinaryPrimitives.ReadUInt32LittleEndian(item),
                        5 => BinaryPrimitives.ReadUInt32LittleEndian(item) / (double)BinaryPrimitives.ReadUInt32LittleEndian(item[4..]),
                        _ => BinaryPrimitives.ReadInt32LittleEndian(item) / (double)BinaryPrimitives.ReadInt32LittleEndian(item[4..]),
                    };
                }
                fields[tag] = values;
            }
            return fields;
        }
    }
}
