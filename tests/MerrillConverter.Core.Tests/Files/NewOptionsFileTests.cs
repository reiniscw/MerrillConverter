using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// The options that the prototype does not have, on every test file: TC-F-17
/// (WP-10.1), luminance noise reduction, and TC-F-21 (WP-13.2), blue tone
/// adjustment. There are no reference DNGs for them; the conversion with the
/// option is compared with the one without it.
/// </summary>
public class NewOptionsFileTests
{
    /// <summary>The fields of the first image directory whose values depend on the layout of the file.</summary>
    private static readonly HashSet<ushort> LayoutTags = [TiffTag.StripOffsets, TiffTag.SubIfds, TiffTag.ExifIfd, TiffTag.ExtraCameraProfiles];

    private static readonly HashSet<ushort> HueTableTags = [TiffTag.ProfileHueSatMapDims, TiffTag.ProfileHueSatMapData1];

    /// <summary>Test files with sky, whose small preview image the blue tone adjustment has to change.</summary>
    private static readonly string[] ShotsWithSky = ["DP1Merrill/SDIM0141.X3F", "DP1Merrill/_SDI0016.X3F"];

    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_17_LuminanceNoiseReduction_KeepsTheWeightedMeanAndChangesOnlyTheActiveArea(string testFile)
    {
        string path = TestFiles.Require(testFile);
        X3fContent content = X3fReader.Read(path, TestContext.Current.CancellationToken);
        var (expected, colors) = AfterDefectivePixels(content);

        foreach (bool darkTones in new[] { false, true })
        {
            var options = new ConversionOptions { DarkToneDesaturation = darkTones };
            Assert.True(options is { ColorNoiseReduction: true, LuminanceNoiseReduction: true });
            using TiffFile with = Convert(content, path, options);
            using TiffFile without = Convert(content, path, options with { LuminanceNoiseReduction = false });

            TiffDirectory first = with.Directories[0], raw = first.SubDirectories[0];
            TiffDirectory withoutFirst = without.Directories[0], withoutRaw = withoutFirst.SubDirectories[0];
            AssertSameFields(withoutFirst, first, LayoutTags);
            AssertSameFields(withoutFirst.ExifDirectory!, first.ExifDirectory!, []);
            // The lengths of the strips differ, because the layer values do.
            AssertSameFields(withoutRaw, raw, [TiffTag.StripOffsets, TiffTag.StripByteCounts]);

            ushort[] values = DngImageReader.ReadSamples16(with, raw), withoutValues = DngImageReader.ReadSamples16(without, withoutRaw);
            var area = ActiveArea(raw);
            AssertSameOutside(area, expected.Width, withoutValues, values);
            if (!darkTones) AssertWeightedMean(expected, colors, area, raw, values);
        }
    }

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_21_BlueToneAdjustment_ChangesOnlyTheHueTableAndThePreviewImages(string testFile)
    {
        string path = TestFiles.Require(testFile);
        X3fContent content = X3fReader.Read(path, TestContext.Current.CancellationToken);
        var options = new ConversionOptions();
        Assert.True(options.BlueToneAdjustment);

        using TiffFile without = Convert(content, path, options with { BlueToneAdjustment = false });
        using TiffFile with = Convert(content, path, options);

        // SRS-COL-022: only shots in the colour mode Neutral; the camera data of all test files know the mode of the shot data.
        string colorMode = content.Properties["CM_DESC"] ?? content.Header.ColorMode;
        TiffDirectory first = with.Directories[0], withoutFirst = without.Directories[0];
        if (colorMode != "Neutral")
        {
            TestContext.Current.SendDiagnosticMessage($"{testFile}: colour mode {colorMode}, the option changes nothing.");
            Assert.DoesNotContain(first.Tags, HueTableTags.Contains);
            AssertSameFields(withoutFirst, first, []);
            AssertSameFields(withoutFirst.ExifDirectory!, first.ExifDirectory!, []);
            AssertSameFields(withoutFirst.SubDirectories[0], first.SubDirectories[0], []);
            AssertSameStrips(withoutFirst.SubDirectories[0], first.SubDirectories[0]);
            Assert.Equal(DngImageReader.ReadSamples8(withoutFirst), DngImageReader.ReadSamples8(first));
            return;
        }
        Assert.DoesNotContain(withoutFirst.Tags, HueTableTags.Contains);
        Assert.Equal([36, 2, 1], first[TiffTag.ProfileHueSatMapDims].Integers);
        Assert.Equal(BlueToneAdjustment.HueShifts.SelectMany(shift => new double[] { shift, 1, 1, shift, 1, 1 }),
            first[TiffTag.ProfileHueSatMapData1].Numbers);
        AssertSameFields(withoutFirst, first, [.. LayoutTags, TiffTag.ProfileName], HueTableTags);
        AssertSameFields(withoutFirst.ExifDirectory!, first.ExifDirectory!, []);
        TiffDirectory raw = first.SubDirectories[0], withoutRaw = withoutFirst.SubDirectories[0];
        AssertSameFields(withoutRaw, raw, [TiffTag.StripOffsets]);
        AssertSameStrips(withoutRaw, raw);

        byte[] before = DngImageReader.ReadSamples8(withoutFirst), after = DngImageReader.ReadSamples8(first);
        Assert.Equal(before.Length, after.Length);
        int changed = 0;
        for (int i = 0; i < before.Length; i += 3)
        {
            int difference = Enumerable.Range(i, 3).Max(k => Math.Abs(before[k] - after[k]));
            if (difference > 1) changed++;
            if (before[i] > before[i + 1] && before[i] > before[i + 2])
                Assert.True(difference <= 1, $"The red pixel {i / 3} ({before[i]}, {before[i + 1]}, {before[i + 2]}) became ({after[i]}, {after[i + 1]}, {after[i + 2]}).");
        }
        TestContext.Current.SendDiagnosticMessage($"{testFile}: {300.0 * changed / before.Length:0.0} % of the pixels of the small preview image changed.");
        if (ShotsWithSky.Contains(testFile)) Assert.True(changed > before.Length / 3 / 20, $"Only {changed} pixels of a shot with sky changed.");
    }

    /// <summary>The layer values after steps 2 and 3, and the colour values; <paramref name="content"/> stays as it is.</summary>
    private static (RawImage Image, ColorValues Colors) AfterDefectivePixels(X3fContent content)
    {
        var context = new StepContext(TestContext.Current.CancellationToken);
        RawImage image = Copy(content.RawImage);
        DefectivePixelStep.Apply(content.CameraData, image, context);
        return (image, ColorValuesStep.Compute(content.CameraData, content.Header, content.Properties, false, context));
    }

    /// <summary>
    /// The weighted mean of SRS-PRC-025 of every pixel of the active area is
    /// that of <paramref name="expected"/>, apart from the rounding of the
    /// stored values. Pixels that the camera data mark as saturated, whose
    /// value was set to the white level, and pixels at a limit of the number
    /// format are left out.
    /// </summary>
    private static void AssertWeightedMean(RawImage expected, ColorValues colors, PixelRectangle area, TiffDirectory raw, ushort[] values)
    {
        double[] shares = [0.15, 0.30, 0.55], black = raw[TiffTag.BlackLevel].Numbers, white = raw[TiffTag.WhiteLevel].Numbers;
        // From stored values, four times as fine as those of the file, to the weighted mean.
        double[] weight = [.. Enumerable.Range(0, 3).Select(k => shares[k] * colors.WhiteBalanceGains[k] / (white[k] - black[k]))];
        // Half a step of each stored value; the margin is for the calculation in single precision.
        double tolerance = 0.5 * weight.Sum() + 2e-6 * colors.WhiteBalanceGains.Max();

        long leftOut = 0;
        double largest = 0;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                int i = (y * expected.Width + x) * 3;
                bool limit = false;
                double difference = 0;
                for (int k = 0; k < 3; k++)
                {
                    limit |= values[i + k] == white[k] || values[i + k] is 0 or ushort.MaxValue;
                    difference += weight[k] * (values[i + k] - 4.0 * expected.Data[i + k]);
                }
                if (limit) leftOut++;
                else largest = Math.Max(largest, Math.Abs(difference));
            }
        double share = (double)leftOut / ((long)area.Width * area.Height);
        TestContext.Current.SendDiagnosticMessage($"Largest difference of the weighted mean {largest:0.0e+0}, tolerance {tolerance:0.0e+0}; {share:P2} of the pixels left out.");
        Assert.True(largest <= tolerance, $"The weighted mean differs by {largest}, tolerance {tolerance}.");
        Assert.True(share < 0.05, $"{share:P2} of the pixels are left out.");
    }

    private static void AssertSameOutside(PixelRectangle area, int width, ushort[] expected, ushort[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int row = 0; row < expected.Length / (3 * width); row++)
        {
            int start = row * width * 3, end = start + width * 3;
            bool inside = row >= area.Top && row < area.Bottom;
            int left = inside ? start + area.Left * 3 : end, right = inside ? start + area.Right * 3 : end;
            Assert.True(expected.AsSpan(start..left).SequenceEqual(actual.AsSpan(start..left)) &&
                expected.AsSpan(right..end).SequenceEqual(actual.AsSpan(right..end)), $"Row {row} differs outside the active area.");
        }
    }

    private static void AssertSameFields(TiffDirectory expected, TiffDirectory actual, HashSet<ushort> notCompared, HashSet<ushort>? additional = null)
    {
        Assert.Equal(expected.Tags, actual.Tags.Where(tag => additional is null || !additional.Contains(tag)));
        foreach (TiffEntry entry in expected.Entries.Where(entry => !notCompared.Contains(entry.Tag)))
        {
            TiffEntry other = actual[entry.Tag];
            Assert.Equal((entry.Type, entry.Count), (other.Type, other.Count));
            Assert.True(entry.Data.AsSpan().SequenceEqual(other.Data), $"The values of tag {entry.Tag} differ.");
        }
    }

    /// <summary>The strips are the same, byte for byte. <c>Assert.Equal</c> compares nested arrays one boxed byte at a time, about 0.4 s for each megabyte.</summary>
    private static void AssertSameStrips(TiffDirectory expected, TiffDirectory actual)
    {
        byte[][] expectedStrips = expected.ReadStrips(), actualStrips = actual.ReadStrips();
        Assert.Equal(expectedStrips.Length, actualStrips.Length);
        for (int i = 0; i < expectedStrips.Length; i++)
            Assert.True(expectedStrips[i].AsSpan().SequenceEqual(actualStrips[i]), $"Strip {i} differs.");
    }

    private static PixelRectangle ActiveArea(TiffDirectory raw)
    {
        long[] area = raw[TiffTag.ActiveArea].Integers;
        return new PixelRectangle((int)area[1], (int)area[0], (int)area[3], (int)area[2]);
    }

    /// <summary>Converts a copy of the content, because the steps change the layer values in place.</summary>
    private static TiffFile Convert(X3fContent content, string path, ConversionOptions options)
    {
        using var output = new MemoryStream();
        var result = FileConverter.Convert(content with { RawImage = Copy(content.RawImage) }, Path.GetFileName(path), output, options,
            new StepContext(TestContext.Current.CancellationToken));
        Assert.Equal(ResultStatus.Converted, result.Status);
        return TiffFile.Read(output.ToArray());
    }

    private static RawImage Copy(RawImage image)
    {
        var copy = new RawImage(image.Width, image.Height);
        image.Data.CopyTo(copy.Data, 0);
        return copy;
    }
}
