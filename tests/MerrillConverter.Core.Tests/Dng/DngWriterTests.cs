using System.Text.RegularExpressions;
using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Dng;

/// <summary>Tests of the DNG writer (WP-2.9) with small synthetic contents.</summary>
public class DngWriterTests
{
    // DNG 1.4 values.
    private const int PhotometricRgb = 2, PhotometricYCbCr = 6, PhotometricLinearRaw = 34892;
    private const int IlluminantD65 = 21;

    // ---- TC-U-40 ----------------------------------------------------------

    [Fact]
    public void TC_U_40_FileIsLittleEndianWithDngVersion1400AndBackwardVersion1300()
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        Assert.True(file.IsLittleEndian);
        Assert.Equal(42, file.Magic);
        TiffDirectory first = file.Directories[0];
        AssertBytes(first[TiffTag.DngVersion], 1, 4, 0, 0);
        AssertBytes(first[TiffTag.DngBackwardVersion], 1, 3, 0, 0);
    }

    [Fact]
    public void TC_U_40_FirstDirectoryHoldsTheSmallPreviewImageUncompressedRgb8Bits()
    {
        var content = DngTestContent.Create();

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffDirectory first = file.Directories[0];
        Assert.Equal(1, first[TiffTag.NewSubFileType].Number);
        Assert.Equal(content.Previews.SmallImage.Width, first[TiffTag.ImageWidth].Number);
        Assert.Equal(content.Previews.SmallImage.Height, first[TiffTag.ImageLength].Number);
        Assert.Equal(1, first[TiffTag.Compression].Number);
        Assert.Equal(PhotometricRgb, first[TiffTag.PhotometricInterpretation].Number);
        Assert.Equal([8L, 8, 8], first[TiffTag.BitsPerSample].Integers);
        Assert.Equal(3, first[TiffTag.SamplesPerPixel].Number);
        Assert.Equal(1, first[TiffTag.PlanarConfiguration].Number);
        Assert.Equal(content.Previews.SmallImage.Pixels, DngImageReader.ReadSamples8(first));
    }

    [Fact]
    public void TC_U_40_SubDirectoriesHoldTheRawImageFirstAndTheJpegPreviewImageSecond()
    {
        var content = DngTestContent.Create();

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffDirectory first = file.Directories[0];
        Assert.Equal(TiffType.Long, first[TiffTag.SubIfds].Type);
        Assert.Equal(2, first.SubDirectories.Count);

        TiffDirectory raw = first.SubDirectories[0];
        Assert.Equal(0, raw[TiffTag.NewSubFileType].Number);
        Assert.Equal(PhotometricLinearRaw, raw[TiffTag.PhotometricInterpretation].Number);
        Assert.Equal(3, raw[TiffTag.SamplesPerPixel].Number);
        Assert.Equal([16L, 16, 16], raw[TiffTag.BitsPerSample].Integers);
        Assert.Equal(1, raw[TiffTag.PlanarConfiguration].Number);
        Assert.Equal(content.Image.Width, raw[TiffTag.ImageWidth].Number);
        Assert.Equal(content.Image.Height, raw[TiffTag.ImageLength].Number);
        Assert.Equal(content.Image.Data, DngImageReader.ReadSamples16(file, raw));

        TiffDirectory jpeg = first.SubDirectories[1];
        Assert.Equal(1, jpeg[TiffTag.NewSubFileType].Number);
        Assert.Equal(content.Previews.JpegImage.Data, Assert.Single(jpeg.ReadStrips()));
    }

    // SRS-PRV-006, SRS-PRV-014: no further image, also not the camera image of the X3F file.
    [Fact]
    public void TC_U_40_NoFurtherImage()
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        Assert.Single(file.Directories);
        Assert.Equal(0, file.Directories[0].NextPosition);
        TiffDirectory first = file.Directories[0];
        TiffDirectory[] all = [.. file.AllDirectories];
        Assert.Equal([first, first.SubDirectories[0], first.SubDirectories[1], first.ExifDirectory!], all);

        // Only the three images have image data; nothing refers to an embedded JPEG stream.
        Assert.Equal(3, all.Count(directory => directory.Contains(TiffTag.StripOffsets)));
        Assert.All(all, directory => Assert.False(directory.Contains(TiffTag.JpegInterchangeFormat)));
        Assert.All(all, directory => Assert.Equal(0, directory.NextPosition));
        Assert.Empty(first.SubDirectories[0].SubDirectories);
        Assert.Empty(first.SubDirectories[1].SubDirectories);
        Assert.Empty(first.ExifDirectory!.SubDirectories);
        Assert.All(all, directory => Assert.False(directory.Contains(TiffTag.GpsIfd)));
    }

    [Fact]
    public void TC_U_40_RawImageHasActiveAreaUnroundedBlackLevelWhiteLevelAndChromaBlurRadius0()
    {
        var content = DngTestContent.Create(activeArea: new PixelRectangle(left: 4, top: 1, right: 21, bottom: 66));

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffDirectory raw = DngTestContent.RawDirectory(file);
        TiffEntry activeArea = raw[TiffTag.ActiveArea];
        Assert.Equal(TiffType.Long, activeArea.Type);
        Assert.Equal([1L, 4, 66, 21], activeArea.Integers); // top, left, bottom, right

        TiffEntry blackLevel = raw[TiffTag.BlackLevel];
        Assert.Equal(TiffType.Rational, blackLevel.Type);
        Assert.Equal([101.2345, 98.7654, 110.5], blackLevel.Numbers);

        TiffEntry whiteLevel = raw[TiffTag.WhiteLevel];
        Assert.Equal(TiffType.Long, whiteLevel.Type);
        Assert.Equal([4095L, 4094, 4093], whiteLevel.Integers);

        Assert.Equal(0, raw[TiffTag.ChromaBlurRadius].Number);
    }

    [Fact]
    public void TC_U_40_CameraAndSoftwareFields()
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        TiffDirectory first = file.Directories[0];
        Assert.Equal(DngTestContent.Make, first[TiffTag.Make].Text);
        Assert.Equal(DngTestContent.Model, first[TiffTag.Model].Text);
        Assert.Equal(DngTestContent.Model, first[TiffTag.UniqueCameraModel].Text);
        Assert.Equal($"Merrill Converter {DngWriter.ApplicationVersion}", first[TiffTag.Software].Text);
    }

    [Fact]
    public void TC_U_40_SoftwareVersionIsTheProductVersionOfTheBuild()
    {
        // The product version without the source revision that the build
        // appends to the informational version ("0.1.0+<commit>").
        Assert.Matches(new Regex(@"^\d+\.\d+\.\d+$"), DngWriter.ApplicationVersion);
        Assert.Equal(typeof(DngWriter).Assembly.GetName().Version!.ToString(3), DngWriter.ApplicationVersion);
    }

    [Fact]
    public void TC_U_40_BothPreviewImagesAreMarkedAsSrgb()
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        // 2 is sRGB in the DNG specification; 1 is Gray Gamma 2.2.
        Assert.Equal(2, file.Directories[0][TiffTag.PreviewColorSpace].Number);
        Assert.Equal(2, DngTestContent.JpegDirectory(file)[TiffTag.PreviewColorSpace].Number);
        Assert.False(DngTestContent.RawDirectory(file).Contains(TiffTag.PreviewColorSpace));
    }

    [Fact]
    public void Write_EveryDirectoryHasItsTagsInAscendingOrderAndItsValuesOnWordBoundaries()
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        foreach (TiffDirectory directory in file.AllDirectories)
        {
            Assert.Equal(0, directory.Position % 2);
            Assert.Equal(directory.Tags.Order(), directory.Tags);
            Assert.Equal(directory.Tags.Count(), directory.Tags.Distinct().Count());
            Assert.All(directory.Entries, entry => Assert.Equal(0, entry.ValuePosition % 2));
            Assert.All(directory.Entries.Where(entry => entry.Tag == TiffTag.StripOffsets).SelectMany(entry => entry.Integers),
                offset => Assert.Equal(0, offset % 2));
        }
    }

    [Fact]
    public void Write_PropertyListWithoutMakeAndModel_WritesTheValuesOfThePrototype()
    {
        var content = DngTestContent.Create(properties: new PropertyList([new("CAMMANUF", ""), new("ISO", "100")]));

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffDirectory first = file.Directories[0];
        Assert.Equal("SIGMA", first[TiffTag.Make].Text);
        Assert.Equal("SIGMA (unknown model)", first[TiffTag.Model].Text);
        Assert.Equal("SIGMA (unknown model)", first[TiffTag.UniqueCameraModel].Text);
    }

    // ---- TC-U-41 ----------------------------------------------------------

    public static TheoryData<uint, int> RotationsAndOrientations() => new()
    {
        { 0, 1 }, { 90, 6 }, { 180, 3 }, { 270, 8 }, { 45, 1 },
    };

    [Theory]
    [MemberData(nameof(RotationsAndOrientations))]
    public void TC_U_41_OrientationFollowsTheRotation(uint rotation, int orientation)
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create(rotation: rotation));

        TiffEntry entry = file.Directories[0][TiffTag.Orientation];
        Assert.Equal(TiffType.Short, entry.Type);
        Assert.Equal(orientation, entry.Number);
        Assert.All(file.AllDirectories.Skip(1), directory => Assert.False(directory.Contains(TiffTag.Orientation)));
    }

    [Fact]
    public void TC_U_41_ImageDataAndPreviewsAreStoredUnrotatedInTheSamePixelOrder()
    {
        var image = DngTestContent.RandomImage(29, 13);
        var previews = DngTestContent.Previews();

        foreach (uint rotation in new uint[] { 0, 90, 180, 270, 45 })
        {
            using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create(image, rotation, previews: previews));

            TiffDirectory first = file.Directories[0], raw = DngTestContent.RawDirectory(file), jpeg = DngTestContent.JpegDirectory(file);
            Assert.Equal((29.0, 13.0), (raw[TiffTag.ImageWidth].Number, raw[TiffTag.ImageLength].Number));
            Assert.Equal(image.Data, DngImageReader.ReadSamples16(file, raw));
            Assert.Equal((5.0, 3.0), (first[TiffTag.ImageWidth].Number, first[TiffTag.ImageLength].Number));
            Assert.Equal(previews.SmallImage.Pixels, DngImageReader.ReadSamples8(first));
            Assert.Equal((19.0, 11.0), (jpeg[TiffTag.ImageWidth].Number, jpeg[TiffTag.ImageLength].Number));
            Assert.Equal(previews.JpegImage.Data, Assert.Single(jpeg.ReadStrips()));
        }
    }

    // ---- TC-U-42, part DNG ------------------------------------------------

    public static TheoryData<string, int> PatternsAndHeights()
    {
        var data = new TheoryData<string, int>();
        foreach (string pattern in new[] { "zero", "max", "random", "gradient" })
            foreach (int height in new[] { 1, 64, 65, 200 })
                data.Add(pattern, height);
        return data;
    }

    [Theory]
    [MemberData(nameof(PatternsAndHeights))]
    public void TC_U_42_Dng_RawImageDecodesToTheInput(string pattern, int height)
    {
        var image = DngTestContent.PatternImage(pattern, 37, height);

        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create(image, activeArea: new PixelRectangle(0, 0, 37, height)));

        Assert.Equal(image.Data, DngImageReader.ReadSamples16(file, DngTestContent.RawDirectory(file)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(200)]
    public void TC_U_42_Dng_Compression7InStripsOf64RowsEachALosslessStream(int height)
    {
        var image = DngTestContent.PatternImage("gradient", 37, height);

        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create(image, activeArea: new PixelRectangle(0, 0, 37, height)));

        TiffDirectory raw = DngTestContent.RawDirectory(file);
        Assert.Equal(7, raw[TiffTag.Compression].Number);
        Assert.Equal(64, raw[TiffTag.RowsPerStrip].Number);
        byte[][] strips = raw.ReadStrips();
        Assert.Equal((height + 63) / 64, strips.Length);
        Assert.Equal((uint)strips.Length, raw[TiffTag.StripByteCounts].Count);
        for (int i = 0; i < strips.Length; i++)
        {
            LosslessJpegImage strip = LosslessJpegDecoder.Decode(strips[i]);
            Assert.Equal(i < strips.Length - 1 ? 64 : height - 64 * i, strip.Height);
            Assert.Equal(37, strip.Width);
            Assert.Equal(0xC3, strip.FrameMarker);
            Assert.Equal(3, strip.Components);
            Assert.Equal(16, strip.Precision);
            Assert.Equal(1, strip.Predictor);
        }
    }

    // ---- TC-U-54, part image directory ------------------------------------

    [Fact]
    public void TC_U_54_ImageDirectory_HoldsTheValuesOfSrsPrv012AndTheJpegStream()
    {
        var content = DngTestContent.Create();

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffDirectory jpeg = DngTestContent.JpegDirectory(file);
        Assert.Equal(7, jpeg[TiffTag.Compression].Number);
        Assert.Equal(PhotometricYCbCr, jpeg[TiffTag.PhotometricInterpretation].Number);
        Assert.Equal(TiffType.Rational, jpeg[TiffTag.YCbCrCoefficients].Type);
        Assert.Equal([0.299, 0.587, 0.114], jpeg[TiffTag.YCbCrCoefficients].Numbers);
        Assert.Equal([1L, 1], jpeg[TiffTag.YCbCrSubSampling].Integers);
        Assert.Equal(1, jpeg[TiffTag.YCbCrPositioning].Number);
        Assert.Equal(TiffType.Rational, jpeg[TiffTag.ReferenceBlackWhite].Type);
        Assert.Equal([0.0, 255, 128, 255, 128, 255], jpeg[TiffTag.ReferenceBlackWhite].Numbers);

        Assert.Equal([8L, 8, 8], jpeg[TiffTag.BitsPerSample].Integers);
        Assert.Equal(3, jpeg[TiffTag.SamplesPerPixel].Number);
        Assert.Equal(content.Previews.JpegImage.Width, jpeg[TiffTag.ImageWidth].Number);
        Assert.Equal(content.Previews.JpegImage.Height, jpeg[TiffTag.ImageLength].Number);
        Assert.Equal(content.Previews.JpegImage.Height, jpeg[TiffTag.RowsPerStrip].Number);
        Assert.Equal(content.Previews.JpegImage.Data, Assert.Single(jpeg.ReadStrips()));
    }

    // ---- TC-U-34 and TC-U-35, part written fields -------------------------

    [Fact]
    public void TC_U_34_WrittenFields_ColorProfileValues()
    {
        ColorProfile profile = DngTestContent.Profile;

        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        TiffDirectory first = file.Directories[0];
        AssertNumbers(first[TiffTag.AsShotNeutral], TiffType.Rational, profile.AsShotNeutral);
        AssertNumbers(first[TiffTag.ColorMatrix1], TiffType.SRational, profile.Main.ColorMatrix1);
        AssertNumbers(first[TiffTag.ForwardMatrix1], TiffType.SRational, profile.Main.ForwardMatrix1);
        AssertNumbers(first[TiffTag.CameraCalibration1], TiffType.SRational, profile.CameraCalibration1);
        AssertNumbers(first[TiffTag.BaselineExposure], TiffType.SRational, [profile.BaselineExposure]);
    }

    [Fact]
    public void TC_U_34_WrittenFields_FixedValuesOfTheProfile()
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        TiffDirectory first = file.Directories[0];
        Assert.Equal(IlluminantD65, first[TiffTag.CalibrationIlluminant1].Number);
        Assert.Equal(1, first[TiffTag.DefaultBlackRender].Number); // none
        Assert.False(first.Contains(TiffTag.ExtraCameraProfiles)); // the content has a main profile only

        // No second colour matrix (SRS-COL-008).
        foreach (TiffDirectory directory in file.AllDirectories)
        {
            Assert.False(directory.Contains(TiffTag.ColorMatrix2));
            Assert.False(directory.Contains(TiffTag.ForwardMatrix2));
            Assert.False(directory.Contains(TiffTag.CameraCalibration2));
            Assert.False(directory.Contains(TiffTag.CalibrationIlluminant2));
        }
    }

    // The blocks of the additional profiles (SRS-COL-019), here also with an odd length before them and with a single one.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TC_U_114_AdditionalProfiles_AreBlocksWithTheirOwnFields(int count)
    {
        ColorProfile single = DngTestContent.Profile;
        ProfileVariant[] additional = [.. Enumerable.Range(1, count).Select(i => new ProfileVariant(
            [.. single.Main.ColorMatrix1.Select(value => value + i)], [.. single.Main.ForwardMatrix1.Select(value => value - i)], i % 2 == 1, i > 1))];
        var profile = new ColorProfile(single.AsShotNeutral, single.CameraCalibration1, single.BaselineExposure, single.Main, additional);

        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create(profile: profile));

        TiffDirectory first = file.Directories[0];
        Assert.Equal((TiffType.Long, (uint)count), (first[TiffTag.ExtraCameraProfiles].Type, first[TiffTag.ExtraCameraProfiles].Count));
        Assert.All(first[TiffTag.ExtraCameraProfiles].Integers, position => Assert.Equal(0, position % 2));
        Assert.Equal(count, first.ExtraProfiles.Count);
        foreach (var (expected, written) in additional.Zip(first.ExtraProfiles))
        {
            ushort[] table = expected.BlueToneAdjustment ? [TiffTag.ProfileHueSatMapDims, TiffTag.ProfileHueSatMapData1] : [];
            Assert.Equal(new[]
            {
                TiffTag.ColorMatrix1, TiffTag.CalibrationIlluminant1, TiffTag.ProfileName, TiffTag.ProfileToneCurve,
                TiffTag.ForwardMatrix1, TiffTag.DefaultBlackRender,
            }.Concat(table).Order(), written.Tags);
            AssertNumbers(written[TiffTag.ColorMatrix1], TiffType.SRational, expected.ColorMatrix1);
            AssertNumbers(written[TiffTag.ForwardMatrix1], TiffType.SRational, expected.ForwardMatrix1);
            Assert.Equal(expected.Name, written[TiffTag.ProfileName].Text);
            foreach (ushort tag in new[] { TiffTag.CalibrationIlluminant1, TiffTag.ProfileToneCurve, TiffTag.DefaultBlackRender })
                Assert.Equal(first[tag].Data, written[tag].Data);
        }
    }

    [Fact]
    public void TC_U_35_WrittenFields_ProfileToneCurveHoldsThePointsAsPairsInOrder()
    {
        using TiffFile file = DngTestContent.WriteAndRead(DngTestContent.Create());

        TiffEntry curve = file.Directories[0][TiffTag.ProfileToneCurve];
        Assert.Equal(TiffType.Float, curve.Type);
        Assert.Equal(2u * (uint)ToneCurve.Points.Count, curve.Count);
        double[] values = curve.Numbers;
        for (int i = 0; i < ToneCurve.Points.Count; i++)
        {
            Assert.Equal(ToneCurve.Points[i].Input, (float)values[2 * i]);
            Assert.Equal(ToneCurve.Points[i].Output, (float)values[2 * i + 1]);
        }
        Assert.Equal((0.0, 0.0), (values[0], values[1]));
        Assert.Equal((1.0, 1.0), (values[^2], values[^1]));
    }

    // ---- Cancel and arguments ---------------------------------------------

    [Fact]
    public void Write_CancelledBeforeTheStart_ThrowsAndWritesNothing()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var stream = new MemoryStream();

        Assert.ThrowsAny<OperationCanceledException>(() => DngWriter.Write(DngTestContent.Create(), stream, new StepContext(cancellation.Token)));

        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public void Write_CancelledWhileWriting_StopsBeforeTheNextPart()
    {
        using var cancellation = new CancellationTokenSource();
        using var stream = new CancellingStream(cancellation);

        Assert.ThrowsAny<OperationCanceledException>(() => DngWriter.Write(DngTestContent.Create(), stream, new StepContext(cancellation.Token)));

        // The header and the first part, then nothing more.
        Assert.Equal(2, stream.Writes);
    }

    [Fact]
    public void Write_ActiveAreaOutsideTheImage_Throws()
    {
        var content = DngTestContent.Create(DngTestContent.RandomImage(10, 10), activeArea: new PixelRectangle(0, 0, 11, 10));

        Assert.Throws<ArgumentException>(() => DngTestContent.Write(content));
    }

    private static void AssertBytes(TiffEntry entry, params byte[] expected)
    {
        Assert.Equal(TiffType.Byte, entry.Type);
        Assert.Equal(expected, entry.Data);
    }

    // Rationals with the denominator 1000000 hold the value to 0.5e-6.
    private static void AssertNumbers(TiffEntry entry, TiffType type, IReadOnlyList<double> expected)
    {
        Assert.Equal(type, entry.Type);
        Assert.Equal(expected.Count, (int)entry.Count);
        double[] values = entry.Numbers;
        for (int i = 0; i < expected.Count; i++) Assert.Equal(expected[i], values[i], 0.5e-6);
    }

    /// <summary>A stream that cancels a token when it is written to for the second time.</summary>
    private sealed class CancellingStream(CancellationTokenSource cancellation) : MemoryStream
    {
        public int Writes { get; private set; }

        public override void Write(ReadOnlySpan<byte> buffer) => Write(buffer.ToArray(), 0, buffer.Length);

        public override void Write(byte[] buffer, int offset, int count)
        {
            base.Write(buffer, offset, count);
            if (++Writes == 2) cancellation.Cancel();
        }
    }
}
