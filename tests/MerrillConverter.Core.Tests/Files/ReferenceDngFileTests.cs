using System.Diagnostics;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.Tests.Preview;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// TC-F-02 and TC-F-04 (WP-3.8): every test file converted with the option
/// sets R1 and R2 (section 5.4 of the test concept) and compared with the
/// reference DNGs of the prototype; the raw image of every DNG written is
/// decoded again. TC-F-03 (WP-4.5): every test file converted with the
/// option set R3, the default options of version 0.1.0 with the colour noise reduction, and
/// compared in the same way, the layer values within the tolerance of
/// TC-OPEN-01.
/// </summary>
/// <remarks>
/// <para>
/// One theory row per test file converts it twice, once per option set, and
/// checks both test cases on the same DNG, so that no file is converted twice
/// for the same options. The X3F file is read once; R2 works on a copy of
/// its raw image, because the steps change the layer values in place. TC-F-03
/// is a theory of its own, one conversion per test file; its DNG is decoded
/// again as well.
/// </para>
/// <para>
/// Required agreement (TC-F-02): identical layer values of the whole stored
/// image, <c>BlackLevel</c>, <c>WhiteLevel</c>, <c>ActiveArea</c>,
/// <c>Orientation</c> and all shot data fields (the fields of the EXIF
/// directory and of the first image directory); the gain maps
/// (<c>OpcodeList2</c>) byte for byte, which is stricter than the accuracy of
/// their number format; the colour profile fields within the accuracy of
/// their number format, that is at most one step of the denominator of a
/// rational and exactly for a 32-bit floating-point number; the small preview
/// image, whose tone curve is not that of the prototype (OP-167), by way of a
/// computation of the test project, no value more than 1 of 255 away; the JPEG
/// preview image of the same size.
/// </para>
/// <para>
/// The SD1 Merrill has no value of the additional border correction: the
/// product converts it with R1 and R3 with the note of SRS-PRC-018, the prototype
/// left the correction out silently. Both write the same gain maps.
/// </para>
/// <para>
/// The prototype treats the colour matrix of every shot as a matrix to sRGB and
/// takes the colour mode from the file header. The product is therefore compared
/// without the colour space and the colour mode of the shot data
/// (<see cref="TestFiles.AsReadByThePrototype"/>, section 5.4 of the test
/// concept); <see cref="AdobeRgbFileTests"/> and <see cref="ProfileFileTests"/>
/// check the conversion with them. The reference DNGs hold one colour profile;
/// it is compared with the main profile.
/// </para>
/// </remarks>
public class ReferenceDngFileTests
{
    /// <summary>Option set R1: noise reduction off, dark tones on, highlights off, additional border correction on, colour mode matrix off.</summary>
    private static readonly ConversionOptions R1 = new()
    {
        ColorNoiseReduction = false,
        DarkToneDesaturation = true,
        HighlightDesaturation = false,
        AdditionalBorderCorrection = true,
        ColorModeMatrix = false,
        BlueToneAdjustment = false,
    };

    /// <summary>Option set R2: noise reduction off, dark tones off, highlights on, additional border correction off, colour mode matrix on.</summary>
    private static readonly ConversionOptions R2 = new()
    {
        ColorNoiseReduction = false,
        DarkToneDesaturation = false,
        HighlightDesaturation = true,
        AdditionalBorderCorrection = false,
        ColorModeMatrix = true,
        BlueToneAdjustment = false,
    };

    /// <summary>
    /// Option set R3, the default options of version 0.1.0: noise reduction on,
    /// dark tones on, highlights off, additional border correction on, colour
    /// mode matrix off; as in R1 and R2 without the blue tone adjustment, and
    /// without the luminance noise reduction, which the prototype does not have.
    /// </summary>
    private static readonly ConversionOptions R3 = new()
    {
        ColorNoiseReduction = true,
        LuminanceNoiseReduction = false,
        DarkToneDesaturation = true,
        HighlightDesaturation = false,
        AdditionalBorderCorrection = true,
        ColorModeMatrix = false,
        BlueToneAdjustment = false,
    };

    /// <summary>
    /// Tolerance of TC-OPEN-01 for the layer values of TC-F-03: the largest
    /// difference of a layer value from the reference DNG of R3, in steps of
    /// the stored values. Decided by the project owner (A-17, TC-OPEN-01
    /// closed): 0, the layer values must be identical to those of the
    /// reference DNGs of R3, as measured in WP-4.5 for all 27 test files.
    /// </summary>
    private const int R3LayerValueTolerance = 0;

    /// <summary>Fields whose values depend on the layout of the file.</summary>
    private static readonly HashSet<ushort> LayoutTags =
    [
        TiffTag.StripOffsets, TiffTag.StripByteCounts, TiffTag.RowsPerStrip, TiffTag.SubIfds, TiffTag.ExifIfd,
    ];

    /// <summary>Fields of the first image directory that name the program that wrote the file.</summary>
    private static readonly HashSet<ushort> ProgramTags = [TiffTag.Software, TiffTag.ProfileName];

    /// <summary>
    /// Fields that the prototype wrote with a wrong value into the reference
    /// DNGs: <c>PreviewColorSpace</c> 1 (Gray Gamma 2.2) instead of 2 (sRGB,
    /// SRS-PRV-010). The value of the product is checked on its own.
    /// </summary>
    private static readonly HashSet<ushort> WrongInReferenceTags = [TiffTag.PreviewColorSpace];

    /// <summary>The fields of the colour profile that agree within the accuracy of their number format.</summary>
    private static readonly HashSet<ushort> ProfileTags =
    [
        TiffTag.AsShotNeutral, TiffTag.ColorMatrix1, TiffTag.ForwardMatrix1, TiffTag.CameraCalibration1,
        TiffTag.BaselineExposure, TiffTag.ProfileToneCurve,
    ];

    /// <summary>The fields of the raw image directory that must be identical; the compression differs (reference uncompressed).</summary>
    private static readonly ushort[] RawTags =
    [
        TiffTag.NewSubFileType, TiffTag.ImageWidth, TiffTag.ImageLength, TiffTag.BitsPerSample,
        TiffTag.PhotometricInterpretation, TiffTag.SamplesPerPixel, TiffTag.PlanarConfiguration,
        TiffTag.BlackLevel, TiffTag.WhiteLevel, TiffTag.ChromaBlurRadius, TiffTag.ActiveArea, TiffTag.OpcodeList2,
    ];

    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_02_TC_F_04_ConvertedWithR1AndR2_EqualsTheReferenceDngsAndDecodesToTheProcessedLayerValues(string testFile)
    {
        string path = TestFiles.Require(testFile);
        string r1Reference = TestFiles.RequireReferenceDng("R1", testFile);
        string r2Reference = TestFiles.RequireReferenceDng("R2", testFile);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        X3fContent r1Content = TestFiles.AsReadByThePrototype(X3fReader.Read(path, cancellationToken));
        var r2Image = new RawImage(r1Content.RawImage.Width, r1Content.RawImage.Height);
        r1Content.RawImage.Data.CopyTo(r2Image.Data, 0);
        X3fContent r2Content = r1Content with { RawImage = r2Image };

        // Only the SD1 Merrill lacks the value of the additional border correction (SRS-PRC-018).
        bool hasShadingFactor = r1Content.CameraData.GetFloatsForWhiteBalance(
            "WhiteBalanceColorShadingFactor", r1Content.Header.WhiteBalance, 4) is not null;
        NoteCode[] r1Notes = hasShadingFactor ? [] : [NoteCode.AdditionalBorderCorrectionNotAvailable];

        ConvertAndCompare("R1", r1Content, Path.GetFileName(path), R1, r1Notes, r1Reference);
        r1Content = null!;   // frees the R1 image before the R2 conversion
        ConvertAndCompare("R2", r2Content, Path.GetFileName(path), R2, [], r2Reference);
    }

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_03_ConvertedWithR3_EqualsTheReferenceDngWithinTheTolerance(string testFile)
    {
        string path = TestFiles.Require(testFile);
        string reference = TestFiles.RequireReferenceDng("R3", testFile);

        X3fContent content = TestFiles.AsReadByThePrototype(X3fReader.Read(path, TestContext.Current.CancellationToken));
        bool hasShadingFactor = content.CameraData.GetFloatsForWhiteBalance(
            "WhiteBalanceColorShadingFactor", content.Header.WhiteBalance, 4) is not null;
        NoteCode[] notes = hasShadingFactor ? [] : [NoteCode.AdditionalBorderCorrectionNotAvailable];

        ConvertAndCompare("R3", content, Path.GetFileName(path), R3, notes, reference, R3LayerValueTolerance);
    }

    private static void ConvertAndCompare(string optionSet, X3fContent content, string fileName, ConversionOptions options,
        NoteCode[] expectedNotes, string referencePath, int layerValueTolerance = 0)
    {
        var watch = Stopwatch.StartNew();
        byte[] dng;
        using (var output = new MemoryStream())
        {
            var result = FileConverter.Convert(content, fileName, output, options, new StepContext(TestContext.Current.CancellationToken));
            Assert.True(result.Status == ResultStatus.Converted, $"{optionSet}: {result.Status}, cause {result.Cause} {result.CauseMessage}");
            Assert.Equal(expectedNotes, result.Notes);
            dng = output.ToArray();
        }
        TimeSpan conversionTime = watch.Elapsed;

        // The layer values that the processing produced: the steps changed the raw image in place.
        RawImage processed = content.RawImage;
        using TiffFile written = TiffFile.Read(dng);
        using TiffFile reference = TiffFile.Open(referencePath);
        TiffDirectory first = written.Directories[0], referenceFirst = reference.Directories[0];
        TiffDirectory raw = first.SubDirectories[0], referenceRaw = referenceFirst.SubDirectories[0];
        PixelRectangle activeArea = ActiveArea(raw);

        // TC-F-04: the lossless JPEG strips decode to exactly the processed values (SRS-DNG-006).
        Assert.Equal(7.0, raw[TiffTag.Compression].Number);
        ushort[] decoded = DngImageReader.ReadSamples16(written, raw);
        AssertSameLayerValues($"{optionSet}, TC-F-04 (decoded DNG against processing)", processed.Data, decoded, processed.Width, activeArea);

        // TC-F-02: the layer values of the whole stored image against the reference DNG, identical;
        // TC-F-03: within the tolerance.
        ushort[] referenceValues = DngImageReader.ReadSamples16(reference, referenceRaw);
        LayerValueDifferences differences = CompareLayerValues(referenceValues, decoded, processed.Width, activeArea);
        Assert.True(differences.Largest <= layerValueTolerance,
            $"{optionSet} (DNG against reference DNG, tolerance {layerValueTolerance}): {differences}.");

        // Levels, active area and gain maps.
        foreach (ushort tag in RawTags)
            AssertSameField(optionSet, referenceRaw[tag], raw[tag]);

        // Orientation, shot data and colour profile.
        // The prototype wrote no metering mode for the value "A" (OP-196); it is checked on its own.
        bool isCentreWeighted = content.Properties["AEMODE"] == "A";
        ushort? missingInReference = isCentreWeighted ? TiffTag.MeteringMode : null;
        AssertFields(optionSet, referenceFirst.ExifDirectory!, first.ExifDirectory!, [], missingInReference);
        if (isCentreWeighted) Assert.Equal(2, first.ExifDirectory![TiffTag.MeteringMode].Number);
        AssertFields(optionSet, referenceFirst, first, [.. LayoutTags, .. ProgramTags, .. WrongInReferenceTags]);

        // Preview images.
        AssertSmallPreview(optionSet, referenceValues, referenceFirst, first);
        TiffDirectory jpeg = first.SubDirectories[1], referenceJpeg = referenceFirst.SubDirectories[1];
        Assert.Equal((referenceJpeg[TiffTag.ImageWidth].Number, referenceJpeg[TiffTag.ImageLength].Number),
            (jpeg[TiffTag.ImageWidth].Number, jpeg[TiffTag.ImageLength].Number));
        Assert.Equal(2, first[TiffTag.PreviewColorSpace].Number);
        Assert.Equal(2, jpeg[TiffTag.PreviewColorSpace].Number);

        TestContext.Current.SendDiagnosticMessage(
            $"{fileName} {optionSet}: converted in {conversionTime.TotalSeconds:0.00} s, notes [{string.Join(", ", expectedNotes)}]; " +
            $"{processed.Width} x {processed.Height} pixels against the reference DNG: {differences}.");
    }

    /// <summary>The active area of a raw image directory (top, left, bottom, right).</summary>
    private static PixelRectangle ActiveArea(TiffDirectory raw)
    {
        long[] area = raw[TiffTag.ActiveArea].Integers;
        return new PixelRectangle((int)area[1], (int)area[0], (int)area[3], (int)area[2]);
    }

    /// <summary>Requires identical layer values; otherwise reports how many differ, where and by how much.</summary>
    private static void AssertSameLayerValues(string what, ushort[] expected, ushort[] actual, int width, PixelRectangle activeArea)
    {
        LayerValueDifferences differences = CompareLayerValues(expected, actual, width, activeArea);
        if (differences.Largest != 0) Assert.Fail($"{what}: {differences}.");
    }

    /// <summary>How many layer values differ, where, and by how much at most.</summary>
    private sealed record LayerValueDifferences(long Total, long Inside, long Outside, int Largest, string? First)
    {
        public override string ToString() =>
            $"{Inside + Outside} of {Total} layer values differ ({Inside} inside, {Outside} outside the active area), " +
            $"by at most {Largest}" + (First is null ? "" : $"; first {First}");
    }

    private static LayerValueDifferences CompareLayerValues(ushort[] expected, ushort[] actual, int width, PixelRectangle activeArea)
    {
        Assert.Equal(expected.Length, actual.Length);
        if (expected.AsSpan().SequenceEqual(actual)) return new(expected.Length, 0, 0, 0, null);

        long inside = 0, outside = 0;
        int largest = 0;
        string? first = null;
        for (int i = 0; i < expected.Length; i++)
        {
            if (expected[i] == actual[i]) continue;
            int pixel = i / 3, x = pixel % width, y = pixel / width;
            first ??= $"({x},{y}) layer {i % 3}: {actual[i]}, expected {expected[i]}";
            if (x >= activeArea.Left && x < activeArea.Right && y >= activeArea.Top && y < activeArea.Bottom) inside++;
            else outside++;
            largest = Math.Max(largest, Math.Abs(expected[i] - actual[i]));
        }
        return new(expected.Length, inside, outside, largest, first);
    }

    /// <summary>
    /// The same tags, apart from one that the reference DNG does not have
    /// (<paramref name="missingInReference"/>); every field identical except
    /// those of <paramref name="notCompared"/>, and the colour profile fields
    /// within the accuracy of their number format.
    /// </summary>
    private static void AssertFields(
        string optionSet, TiffDirectory expected, TiffDirectory actual, HashSet<ushort> notCompared, ushort? missingInReference = null)
    {
        Assert.Equal(expected.Tags, actual.Tags.Where(tag => tag != TiffTag.ExtraCameraProfiles && tag != missingInReference));
        foreach (TiffEntry entry in expected.Entries.Where(entry => !notCompared.Contains(entry.Tag)))
        {
            if (ProfileTags.Contains(entry.Tag)) AssertSameProfileField(optionSet, entry, actual[entry.Tag]);
            else AssertSameField(optionSet, entry, actual[entry.Tag]);
        }
    }

    private static void AssertSameField(string optionSet, TiffEntry expected, TiffEntry actual)
    {
        Assert.Equal((expected.Tag, expected.Type, expected.Count), (actual.Tag, actual.Type, actual.Count));
        Assert.True(expected.Data.AsSpan().SequenceEqual(actual.Data), $"{optionSet}: the values of tag {expected.Tag} differ from the reference DNG.");
    }

    /// <summary>A rational within one step of its denominator; any other number format exactly.</summary>
    private static void AssertSameProfileField(string optionSet, TiffEntry expected, TiffEntry actual)
    {
        Assert.Equal((expected.Tag, expected.Type, expected.Count), (actual.Tag, actual.Type, actual.Count));
        if (expected.Type is not (TiffType.Rational or TiffType.SRational))
        {
            AssertSameField(optionSet, expected, actual);
            return;
        }

        var expectedValues = expected.Rationals;
        var actualValues = actual.Rationals;
        for (int i = 0; i < expectedValues.Length; i++)
        {
            double step = 1.0 / Math.Max(expectedValues[i].Denominator, actualValues[i].Denominator);
            double difference = Math.Abs((double)expectedValues[i].Numerator / expectedValues[i].Denominator -
                                         (double)actualValues[i].Numerator / actualValues[i].Denominator);
            Assert.True(difference <= step * (1 + 1e-9),
                $"{optionSet}: value {i} of tag {expected.Tag} is {actualValues[i].Numerator}/{actualValues[i].Denominator}, " +
                $"reference {expectedValues[i].Numerator}/{expectedValues[i].Denominator}.");
        }
    }

    /// <summary>
    /// The small preview image (first image directory). The prototype applied
    /// the tone curve to each of red, green and blue, the product keeps the hue
    /// (SRS-PRV-016). The simple computation of the test project, from the
    /// values of the reference DNG, therefore stands between them: with the tone
    /// curve of the prototype it gives the image of the reference DNG, with that
    /// of the product the one of the product.
    /// </summary>
    private static void AssertSmallPreview(string optionSet, ushort[] layerValues, TiffDirectory expected, TiffDirectory actual)
    {
        Assert.Equal((expected[TiffTag.ImageWidth].Number, expected[TiffTag.ImageLength].Number),
            (actual[TiffTag.ImageWidth].Number, actual[TiffTag.ImageLength].Number));
        TiffDirectory raw = expected.SubDirectories[0];
        int width = (int)raw[TiffTag.ImageWidth].Number, height = (int)raw[TiffTag.ImageLength].Number;
        PixelRectangle area = ActiveArea(raw);
        double[] gains = [.. expected[TiffTag.AsShotNeutral].Numbers.Select(neutral => 1 / neutral)];
        double isoScaling = 0.6 * Math.Pow(2, expected[TiffTag.BaselineExposure].Number) / gains.Min();
        byte[] Calculate(bool perChannel) => PreviewCalculation.Render(layerValues, width, area,
            raw[TiffTag.BlackLevel].Numbers, raw[TiffTag.WhiteLevel].Numbers, gains, PreviewTestData.Inverse(expected[TiffTag.ColorMatrix1].Numbers),
            isoScaling, BorderCorrectionReader.ReadTables(raw[TiffTag.OpcodeList2].Data, width, height, area),
            PreviewRenderer.GetSmallImageFactor(area.Width, area.Height), perChannel);
        PreviewComparison.AssertClose($"{optionSet}, reference DNG", DngImageReader.ReadSamples8(expected), Calculate(true));
        PreviewComparison.AssertClose($"{optionSet}, product", Calculate(false), DngImageReader.ReadSamples8(actual));
    }
}
