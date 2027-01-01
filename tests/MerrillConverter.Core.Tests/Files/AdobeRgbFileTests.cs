using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Colour;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// TC-F-20 (WP-12.1): every test file that was taken in Adobe RGB, converted
/// with and without its colour space.
/// </summary>
/// <remarks>
/// Without the desaturation of dark tones, no processing step depends on the
/// colour matrix, so that the layer values have to be identical. With it they
/// differ slightly, because it computes the brightness of a pixel with the
/// matrix. A dark coloured spot that it made nearly grey can then differ by a
/// few steps more than a true grey.
/// </remarks>
public class AdobeRgbFileTests
{
    /// <summary>From linear Adobe RGB (1998) to CIE XYZ (D65), the values of SRS-COL-014.</summary>
    private static readonly double[] AdobeRgbToXyz =
    [
        0.57667, 0.18556, 0.18823,
        0.29734, 0.62736, 0.07529,
        0.02703, 0.07069, 0.99134,
    ];

    /// <summary>The default options without the desaturation of dark tones.</summary>
    private static readonly ConversionOptions Options = new() { DarkToneDesaturation = false };

    /// <summary>The fields that do not depend on the colour matrix.</summary>
    private static readonly ushort[] SameFields =
        [TiffTag.AsShotNeutral, TiffTag.CameraCalibration1, TiffTag.BaselineExposure, TiffTag.ProfileToneCurve, TiffTag.Orientation];

    private static readonly ushort[] SameRawFields =
        [TiffTag.ActiveArea, TiffTag.BlackLevel, TiffTag.WhiteLevel, TiffTag.OpcodeList2];

    /// <summary>The test files whose property list names Adobe RGB; a single empty entry when there are none, which the test skips.</summary>
    public static TheoryData<string> AdobeRgbFiles()
    {
        var data = new TheoryData<string>();
        var files = TestFiles.All.Where(file => X3fReader.ReadShotData(TestFiles.FullPath(file))["COLORSPACE"] == "AdobeRGB").ToList();
        foreach (string file in files.Count > 0 ? files : [""]) data.Add(file);
        return data;
    }

    [Theory]
    [MemberData(nameof(AdobeRgbFiles))]
    public void TC_F_20_ShotInAdobeRgb_OnlyTheColoursChange(string testFile)
    {
        string path = TestFiles.Require(testFile);
        string referencePath = TestFiles.RequireReferenceDng("R3", testFile);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        using TiffFile withColorSpace = Convert(X3fReader.Read(path, cancellationToken), path);
        using TiffFile without = Convert(TestFiles.WithoutColorSpace(X3fReader.Read(path, cancellationToken)), path);
        using TiffFile reference = TiffFile.Open(referencePath);
        TiffDirectory first = withColorSpace.Directories[0], withoutFirst = without.Directories[0], referenceFirst = reference.Directories[0];

        // ColorMatrix1 is the inverse of M: that of the reference DNG times (sRGB to XYZ) equals the new one times (Adobe RGB to XYZ).
        double[] expected = ColorValuesStepTests.Multiply(referenceFirst[TiffTag.ColorMatrix1].Numbers, ColorValuesStepTests.SrgbToXyz);
        double[] actual = ColorValuesStepTests.Multiply(first[TiffTag.ColorMatrix1].Numbers, AdobeRgbToXyz);
        for (int i = 0; i < 9; i++) Assert.Equal(expected[i], actual[i], 1e-5);

        // ForwardMatrix1: a grey keeps its white point, the colours do not stay the same.
        double[] forward = first[TiffTag.ForwardMatrix1].Numbers, referenceForward = referenceFirst[TiffTag.ForwardMatrix1].Numbers;
        for (int row = 0; row < 3; row++)
            Assert.Equal(referenceForward.Skip(3 * row).Take(3).Sum(), forward.Skip(3 * row).Take(3).Sum(), 2e-4);
        Assert.True(forward.Zip(referenceForward).Max(pair => Math.Abs(pair.First - pair.Second)) > 0.1);

        foreach (ushort tag in SameFields) Assert.Equal(withoutFirst[tag].Data, first[tag].Data);
        foreach (ushort tag in SameRawFields) Assert.Equal(withoutFirst.SubDirectories[0][tag].Data, first.SubDirectories[0][tag].Data);
        foreach (TiffEntry entry in withoutFirst.ExifDirectory!.Entries) Assert.Equal(entry.Data, first.ExifDirectory![entry.Tag].Data);

        Assert.True(
            DngImageReader.ReadSamples16(without, withoutFirst.SubDirectories[0]).AsSpan()
                .SequenceEqual(DngImageReader.ReadSamples16(withColorSpace, first.SubDirectories[0])),
            "The layer values depend on the colour space.");
        AssertMoreColourfulWithTheSameGreys(DngImageReader.ReadSamples8(withoutFirst), DngImageReader.ReadSamples8(first));
    }

    /// <summary>The small preview image: grey pixels stay grey and as bright; over the whole image the colours are stronger.</summary>
    private static void AssertMoreColourfulWithTheSameGreys(byte[] before, byte[] after)
    {
        Assert.Equal(before.Length, after.Length);
        long spreadBefore = 0, spreadAfter = 0;
        for (int i = 0; i < before.Length; i += 3)
        {
            int low = Math.Min(before[i], Math.Min(before[i + 1], before[i + 2])), high = Math.Max(before[i], Math.Max(before[i + 1], before[i + 2]));
            spreadBefore += high - low;
            spreadAfter += Math.Max(after[i], Math.Max(after[i + 1], after[i + 2])) - Math.Min(after[i], Math.Min(after[i + 1], after[i + 2]));
            if (high - low > 1) continue;
            for (int k = 0; k < 3; k++)
                Assert.True(Math.Abs(before[i + k] - after[i + k]) <= 2, $"The grey value {before[i + k]} at pixel {i / 3} became {after[i + k]}.");
        }
        TestContext.Current.SendDiagnosticMessage($"Colour of the small preview image: {(double)spreadAfter / spreadBefore:0.00} times that without the colour space.");
        Assert.True(spreadAfter > spreadBefore, $"The colours are not stronger: {spreadAfter} against {spreadBefore}.");
    }

    private static TiffFile Convert(X3fContent content, string path)
    {
        using var output = new MemoryStream();
        var result = FileConverter.Convert(content, Path.GetFileName(path), output, Options, new StepContext(TestContext.Current.CancellationToken));
        Assert.Equal(ResultStatus.Converted, result.Status);
        return TiffFile.Read(output.ToArray());
    }
}
