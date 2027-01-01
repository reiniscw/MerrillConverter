using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;
using static MerrillConverter.Core.Tests.Preview.PreviewTestData;

namespace MerrillConverter.Core.Tests.Preview;

/// <summary>Sizes, reduction and rendering of the preview images (WP-2.7, WP-13.2; SRS-PRV-003 to SRS-PRV-005, SRS-PRV-007, SRS-PRV-008, SRS-PRV-015).</summary>
public class PreviewRendererTests
{
    private static readonly double[] Identity = [1, 0, 0, 0, 1, 0, 0, 0, 1];

    // ---- TC-U-50: sizes ----

    [Theory]
    [InlineData(4704, 3136, 19, 247, 165, 4, 1176, 784)]
    [InlineData(3136, 4704, 19, 165, 247, 4, 784, 1176)]
    [InlineData(2352, 1568, 10, 235, 156, 2, 1176, 784)]
    [InlineData(1024, 683, 4, 256, 170, 1, 1024, 683)]
    [InlineData(800, 600, 4, 200, 150, 1, 800, 600)]
    public void TC_U_50_PreviewSizes(int width, int height,
        int smallFactor, int smallWidth, int smallHeight, int jpegFactor, int jpegWidth, int jpegHeight)
    {
        Assert.Equal(smallFactor, PreviewRenderer.GetSmallImageFactor(width, height));
        Assert.Equal((smallWidth, smallHeight), (width / smallFactor, height / smallFactor));
        Assert.Equal(jpegFactor, PreviewRenderer.GetJpegImageFactor(width, height));
        Assert.Equal((jpegWidth, jpegHeight), (width / jpegFactor, height / jpegFactor));
    }

    [Theory]
    [InlineData(4704, 3136)]
    [InlineData(3136, 4704)]
    [InlineData(2352, 1568)]
    [InlineData(1568, 1045)]
    [InlineData(1024, 683)]
    [InlineData(800, 600)]
    [InlineData(256, 10)]
    [InlineData(257, 10)]
    [InlineData(513, 400)]
    [InlineData(2048, 2048)]
    [InlineData(1, 1)]
    public void TC_U_50_Factors_AreTheSmallestAndTheLargestThatMeetTheLimits(int width, int height)
    {
        int longer = Math.Max(width, height);

        int small = PreviewRenderer.GetSmallImageFactor(width, height);
        Assert.True(longer / small <= 256);
        Assert.True(small == 1 || longer / (small - 1) > 256);

        int jpeg = PreviewRenderer.GetJpegImageFactor(width, height);
        if (longer < 1024) Assert.Equal(1, jpeg);
        else
        {
            Assert.True(longer / jpeg >= 1024);
            Assert.True(longer / (jpeg + 1) < 1024);
        }
    }

    // ---- TC-U-51: reduction ----

    [Fact]
    public void TC_U_51_Reduce_EachPixelIsTheMeanOfItsBlock_RemainingPixelsHaveNoInfluence()
    {
        // Active area of 7 x 5 pixels at (1, 1) in an image of 9 x 7 pixels;
        // factor 2 gives 3 x 2 pixels. Column 7 and row 5 of the image lie in
        // the active area but do not fill a whole block; the border outside
        // the active area does not belong to it.
        var area = new PixelRectangle(1, 1, 8, 6);
        var levels = new BlackAndWhiteLevel([0, 0, 0], [4000, 4000, 4000]);
        var colors = CreateColors([1, 1, 1], 1, Identity);

        // Block (bx, by) has the mean 300 + 400 * bx + 1000 * by + 100 * layer;
        // its four pixels differ from the mean by -150, +50, +250, -150.
        static int Mean(int bx, int by, int layer) => 300 + 400 * bx + 1000 * by + 100 * layer;
        int[] offsets = [-150, 50, 250, -150];
        bool InBlocks(int x, int y) => x - 1 < 6 && y - 1 < 4;

        (int, int, int) Varied(int x, int y, int rest)
        {
            if (x < 1 || y < 1 || x >= 8 || y >= 6 || !InBlocks(x, y)) return (rest, rest, rest);
            int bx = (x - 1) / 2, by = (y - 1) / 2, offset = offsets[(y - 1) % 2 * 2 + (x - 1) % 2];
            return (Mean(bx, by, 0) + offset, Mean(bx, by, 1) + offset, Mean(bx, by, 2) + offset);
        }
        (int, int, int) Uniform(int x, int y)
        {
            if (x < 1 || y < 1 || x >= 8 || y >= 6 || !InBlocks(x, y)) return (0, 0, 0);
            int bx = (x - 1) / 2, by = (y - 1) / 2;
            return (Mean(bx, by, 0), Mean(bx, by, 1), Mean(bx, by, 2));
        }

        var varied = Render(CreateImage(9, 7, (x, y) => Varied(x, y, 65535)), area, levels, colors, null, 2);
        var variedOtherRest = Render(CreateImage(9, 7, (x, y) => Varied(x, y, 0)), area, levels, colors, null, 2);
        var uniform = Render(CreateImage(9, 7, Uniform), area, levels, colors, null, 2);

        Assert.Equal((3, 2), (varied.Width, varied.Height));
        Assert.Equal(uniform.Pixels, varied.Pixels);
        Assert.Equal(uniform.Pixels, variedOtherRest.Pixels);

        // The first pixel: means 300, 400, 500 of 4000 are the linear values
        // 0.075, 0.1, 0.125, calculated on as in TC-U-52.
        Assert.Equal(new byte[] { 123, 145, 164 }, varied.Pixels[..3]);
    }

    // ---- TC-U-52: rendering ----

    // Data of TC-U-52: black level 100 and white level 3100 in all layers
    // (range 3000); white balance gains 3, 1, 1.5; ISO scaling 1, so the
    // limit of SRS-PRV-008 is 1. M is chosen so that the white-balanced
    // layer values become linear sRGB with the matrix below; its rows add up
    // to 1, so equal values stay neutral.
    private static readonly double[] MixingToSrgb =
    [
        1.6, -0.4, -0.2,
        -0.3, 1.5, -0.2,
        -0.1, -0.5, 1.6,
    ];

    private static RgbImage RenderRow((int, int, int)[] row, BorderCorrectionTables? tables)
    {
        // The pixels lie in row 1 of an image with a border of 65535 around the active area.
        var image = CreateImage(row.Length + 2, 3, (x, y) =>
            y == 1 && x >= 1 && x <= row.Length ? row[x - 1] : (65535, 65535, 65535));
        var area = new PixelRectangle(1, 1, row.Length + 1, 2);
        var levels = new BlackAndWhiteLevel([100, 100, 100], [3100, 3100, 3100]);
        var colors = CreateColors([3, 1, 1.5], 1, MixingToSrgb);
        return Render(image, area, levels, colors, tables, 1);
    }

    [Fact]
    public void TC_U_52_RenderPixels_GiveTheValuesCalculatedByHand()
    {
        var result = RenderRow(
        [
            (100, 100, 100),    // black
            (211, 433, 322),    // mid grey
            (700, 1900, 1300),  // camera white
            (1300, 3700, 2500), // twice the camera white
            (3100, 433, 322),   // first layer saturated, the others mid grey
        ], null);

        // For equal values red, green and blue all go through the tone curve,
        // which gives the same in every colour space (SRS-PRV-016).
        // Black: normalised 0 -> 0.
        Assert.Equal(new byte[] { 0, 0, 0 }, Pixel(result, 0));

        // Mid grey: normalised 0.037, 0.111, 0.074; white-balanced 0.111 in
        // every layer; linear sRGB 0.111; divided by the camera white 0.185;
        // tone curve between (0.18285, 0.31524) and (0.20479, 0.36228):
        // 0.31985; sRGB curve 0.60111 * 255 = 153.28 -> 153.
        Assert.Equal(new byte[] { 153, 153, 153 }, Pixel(result, 1));

        // Camera white: white-balanced 0.6 -> 0.6 / 0.6 = 1 -> 1 -> 255.
        Assert.Equal(new byte[] { 255, 255, 255 }, Pixel(result, 2));

        // Twice the camera white: white-balanced 1.2, limited to 1 -> 1.667 -> 255.
        Assert.Equal(new byte[] { 255, 255, 255 }, Pixel(result, 3));

        // First layer saturated: normalised 1, white-balanced 3, limited to 1;
        // the others 0.111. Red 1.6 - 0.0444 - 0.0222 = 1.5334 -> 255.
        // Green -0.3 + 0.1665 - 0.0222 = -0.1557 -> 0. Blue -0.1 - 0.0555 +
        // 0.1776 = 0.0221. This is ProPhoto RGB 0.76332, 0.01532, 0.02665;
        // divided by the camera white 1.27221 -> 1, 0.02553, 0.04441. Tone
        // curve: 1 for the largest and 0.01504 for the smallest value; the middle
        // one keeps its place between them: 0.03412. In linear sRGB 2.01, -0.21 and 0.02881,
        // the last of them with the sRGB curve 0.18565 * 255 = 47.34 -> 47.
        Assert.Equal(new byte[] { 255, 0, 47 }, Pixel(result, 4));
    }

    [Fact]
    public void TC_U_52_AtAndAboveTheLimit_ThePixelIsWhiteWithoutColour()
    {
        var result = RenderRow(
        [
            (1100, 3100, 2100), // normalised 1/3, 1, 2/3: white-balanced 1, 1, 1 = the limit
            (3100, 3100, 3100), // all layers at the white level: white-balanced 3, 1, 1.5
            (1300, 3700, 2500), // white-balanced 1.2 in all layers
        ], null);

        // Without the limit the second pixel would be red 4.1, green 0.3,
        // blue 1.6: green 0.3 / 0.6 = 0.5 would not be white.
        Assert.All(Enumerable.Range(0, 3), i => Assert.Equal(new byte[] { 255, 255, 255 }, Pixel(result, i)));
    }

    [Theory]
    [InlineData(1.0, 245)]
    [InlineData(1.25, 252)]
    public void TC_U_52_LimitBelowTheCameraWhite_SaturatedPixelIsNeutral(double isoScaling, byte grey)
    {
        // With gains 0.5, 0.4, 0.45 the limit is 0.4 * ISO scaling, below the
        // camera white: a saturated pixel becomes a neutral grey.
        // ISO scaling 1: 0.4 / 0.6 = 0.6667 -> tone curve 0.91381 -> 245.08 -> 245.
        // ISO scaling 1.25: 0.5 / 0.6 = 0.8333 -> tone curve 0.97632 -> 252.33 -> 252.
        var image = CreateImage(1, 1, (_, _) => (3100, 3100, 3100));
        var levels = new BlackAndWhiteLevel([100, 100, 100], [3100, 3100, 3100]);
        var colors = CreateColors([0.5, 0.4, 0.45], isoScaling, MixingToSrgb);

        var result = Render(image, new PixelRectangle(0, 0, 1, 1), levels, colors, null, 1);

        Assert.Equal(new[] { grey, grey, grey }, result.Pixels);
    }

    [Fact]
    public void TC_U_52_BorderCorrectionOf2_IsApplied()
    {
        var result = RenderRow(
        [
            (100, 100, 100),    // black stays black
            (211, 433, 322),    // mid grey: white-balanced 0.111 * 2 = 0.222
            (400, 1000, 700),   // white-balanced 0.3 * 2 = 0.6, the camera white
        ], ConstantTables(2));

        Assert.Equal(new byte[] { 0, 0, 0 }, Pixel(result, 0));

        // 0.222 / 0.6 = 0.37; tone curve between (0.36092, 0.595) and
        // (0.40423, 0.65899): 0.60842; sRGB curve 0.80270 * 255 = 204.69 -> 205.
        Assert.Equal(new byte[] { 205, 205, 205 }, Pixel(result, 1));
        Assert.Equal(new byte[] { 255, 255, 255 }, Pixel(result, 2));
    }

    [Fact]
    public void TC_U_52_IsoScaling_MultipliesTheValuesAndTheLimit()
    {
        // ISO scaling 2: the mid grey of 0.111 becomes 0.222 (205, as with the
        // border correction of 2); the saturated pixel, white-balanced 3, 1,
        // 1.5 and multiplied by 2, is limited to 1 * 2 and stays white.
        var image = CreateImage(2, 1, (x, _) => x == 0 ? (211, 433, 322) : (3100, 3100, 3100));
        var levels = new BlackAndWhiteLevel([100, 100, 100], [3100, 3100, 3100]);

        var result = Render(image, new PixelRectangle(0, 0, 2, 1), levels,
            CreateColors([3, 1, 1.5], 2, MixingToSrgb), null, 1);

        Assert.Equal(new byte[] { 205, 205, 205, 255, 255, 255 }, result.Pixels);
    }

    // ---- TC-U-105: blue tone adjustment ----

    /// <summary>
    /// ProPhoto RGB in ten-thousandths; the 8-bit sRGB values without and with
    /// the adjustment, calculated apart from the product according to
    /// section 3.5 and appendix C of the SRS.
    /// </summary>
    public static TheoryData<int[], byte[], byte[]> AdjustedColours() => new()
    {
        { [0, 0, 0], [0, 0, 0], [0, 0, 0] },                       // black
        { [1000, 1000, 1000], [145, 145, 145], [145, 145, 145] },  // grey
        { [10000, 10000, 10000], [255, 255, 255], [255, 255, 255] },
        { [1000, 3000, 3000], [0, 244, 230], [0, 222, 233] },      // hue 180: shift 16.7
        { [1000, 3000, 2500], [0, 244, 210], [0, 243, 230] },      // hue 165: 15.7, between 13.4 and 18.0
        { [900, 2100, 2700], [0, 209, 224], [0, 187, 227] },       // hue 200: 14.3
        { [1000, 3400, 1600], [0, 254, 162], [0, 254, 164] },      // hue 135: 0.85, at the lower end of the table
        { [1000, 3400, 1400], [0, 254, 150], [0, 254, 150] },      // hue 130: none
        { [1200, 1000, 3400], [125, 142, 249], [129, 141, 249] },  // hue 245: 0.75, at the upper end
        { [1400, 1000, 3400], [149, 139, 249], [149, 139, 249] },  // hue 250: none
        { [4000, 1000, 1500], [255, 104, 169], [255, 104, 169] },    // hue 350
        { [4000, 1500, 1000], [255, 141, 140], [255, 141, 140] },  // hue 10
        { [-500, 2500, 3000], [0, 232, 233], [0, 197, 237] },      // red negative, counts as 0: hue 190, shift 15.5
        { [1000, 5000, 30000], [0, 254, 255], [0, 218, 255] },     // third layer limited to 1: hue 213.3, shift 10.8
    };

    [Theory]
    [MemberData(nameof(AdjustedColours))]
    public void TC_U_105_BlueToneAdjustment_GivesTheValuesOfAppendixC(int[] proPhoto, byte[] without, byte[] with)
    {
        // Black level 1000 and white level 11000: one step is a ten-thousandth.
        var image = CreateImage(1, 1, (_, _) => (1000 + proPhoto[0], 1000 + proPhoto[1], 1000 + proPhoto[2]));
        var levels = new BlackAndWhiteLevel([1000, 1000, 1000], [11000, 11000, 11000]);
        var colors = new ColorValues([1, 1, 1], [1, 1, 1], PreviewCalculation.ProPhotoToXyzD65, 1);
        var area = new PixelRectangle(0, 0, 1, 1);

        Assert.Equal(without, Render(image, area, levels, colors, null, 1).Pixels);
        Assert.Equal(with, Render(image, area, levels, colors, null, 1, blueToneAdjustment: true).Pixels);
    }

    [Fact]
    public void TC_U_105_EvenChangeOfTheHue_GivesNoSteps()
    {
        // All hues in steps of a tenth of a degree, with equal value and saturation.
        double previous = double.NaN;
        for (int tenth = 0; tenth < 3600; tenth++)
        {
            double hue = tenth / 10.0;
            double shift = BlueToneAdjustment.ShiftAt(hue);
            if (tenth > 0) Assert.True(Math.Abs(shift - previous) < 0.08, $"Step at hue {hue}: {previous} to {shift}.");
            Assert.Equal(hue is > 130 and < 250, shift > 0);
            previous = shift;
        }
    }

    // ---- the whole rendering ----

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void RenderImage_RandomImage_EqualsTheStepsComputedOneByOne(int factor)
    {
        var random = new Random(7 + factor);
        var image = CreateImage(41, 29, (_, _) => (random.Next(80, 4200), random.Next(80, 4200), random.Next(80, 4200)));
        var area = new PixelRectangle(3, 2, 39, 28);
        var levels = new BlackAndWhiteLevel([110.5, 98.25, 120], [4095, 4000, 4095]);
        double[] gains = [1.9, 1.1, 1.6];
        double[] cameraToXyz = [0.5, 0.3, 0.15, 0.25, 0.6, 0.15, 0.05, 0.15, 0.9];
        var colors = new ColorValues(gains, [1, 1, 1], cameraToXyz, 1.4);
        var tables = new BorderCorrectionTables(
        [
            new BorderCorrectionTable(3, 4, [.. Enumerable.Range(0, 12).Select(i => 1 + 0.07 * i)]),
            new BorderCorrectionTable(2, 2, [1.0, 1.2, 0.9, 1.5]),
            new BorderCorrectionTable(5, 3, [.. Enumerable.Range(0, 15).Select(i => 1.3 - 0.03 * i)]),
        ]);

        var result = Render(image, area, levels, colors, tables, factor);

        Assert.Equal((area.Width / factor, area.Height / factor), (result.Width, result.Height));
        byte[] expected = PreviewCalculation.Render(image.Data, image.Width, area, levels.BlackLevel, [.. levels.WhiteLevel.Select(level => (double)level)],
            gains, cameraToXyz, 1.4, tables, factor, perChannel: false);
        Assert.Equal(expected, result.Pixels);
    }

    [Fact]
    public void RenderImage_WithoutTables_EqualsTablesOfFactor1()
    {
        var random = new Random(3);
        var image = CreateImage(20, 12, (_, _) => (random.Next(0, 4096), random.Next(0, 4096), random.Next(0, 4096)));
        var area = new PixelRectangle(0, 0, 20, 12);
        var levels = new BlackAndWhiteLevel([64, 64, 64], [4095, 4095, 4095]);
        var colors = CreateColors([1.8, 1.2, 1.5], 1, MixingToSrgb);

        var without = Render(image, area, levels, colors, null, 2);
        var withOnes = Render(image, area, levels, colors, ConstantTables(1), 2);

        Assert.Equal(withOnes.Pixels, without.Pixels);
    }

    [Fact]
    public void Render_GivesBothPreviewImages_AndLeavesTheRawImageUnchanged()
    {
        var random = new Random(11);
        var image = CreateImage(2400, 1700, (x, y) => (200 + (x * 7 + y) % 3000, 200 + (x + y * 5) % 3000, random.Next(150, 3300)));
        ushort[] before = [.. image.Data];
        var area = new PixelRectangle(10, 20, 10 + 2352, 20 + 1568);
        var levels = new BlackAndWhiteLevel([150, 150, 150], [4095, 4095, 4095]);
        var colors = CreateColors([1.8, 1.2, 1.5], 1.5, MixingToSrgb);

        var previews = PreviewRenderer.Render(image, area, levels, colors, ConstantTables(1.1), false, new StepContext());

        Assert.Equal((235, 156), (previews.SmallImage.Width, previews.SmallImage.Height));
        Assert.Equal((1176, 784), (previews.JpegImage.Width, previews.JpegImage.Height));
        Assert.Equal(before, image.Data);

        // The JPEG stream holds the image of the same size; the small image is
        // the rendering with its factor.
        var segments = JpegSegmentReader.Read(previews.JpegImage.Data);
        byte[] frame = segments.Single(s => s.Marker == 0xC0).Payload;
        Assert.Equal(784, frame[1] << 8 | frame[2]);
        Assert.Equal(1176, frame[3] << 8 | frame[4]);
        Assert.Equal(Render(image, area, levels, colors, ConstantTables(1.1), 10).Pixels, previews.SmallImage.Pixels);
    }

    [Fact]
    public void Render_Cancelled_ThrowsOperationCanceledException()
    {
        var image = new RawImage(300, 200);
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.Throws<OperationCanceledException>(() => PreviewRenderer.Render(image, new PixelRectangle(0, 0, 300, 200),
            new BlackAndWhiteLevel([0, 0, 0], [4095, 4095, 4095]), CreateColors([1, 1, 1], 1, Identity), null, false,
            new StepContext(source.Token)));
    }

    [Fact]
    public void RenderImage_ActiveAreaOutsideTheImage_OrFactorOutOfRange_Throws()
    {
        var image = new RawImage(10, 8);
        var levels = new BlackAndWhiteLevel([0, 0, 0], [4095, 4095, 4095]);
        var colors = CreateColors([1, 1, 1], 1, Identity);

        Assert.Throws<ArgumentException>(() => Render(image, new PixelRectangle(0, 0, 11, 8), levels, colors, null, 1));
        Assert.Throws<ArgumentException>(() => Render(image, new PixelRectangle(2, 1, 10, 9), levels, colors, null, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Render(image, new PixelRectangle(0, 0, 10, 8), levels, colors, null, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Render(image, new PixelRectangle(0, 0, 10, 8), levels, colors, null, 9));
    }

    private static RgbImage Render(RawImage image, PixelRectangle area, BlackAndWhiteLevel levels, ColorValues colors,
        BorderCorrectionTables? tables, int factor, bool blueToneAdjustment = false) =>
        PreviewRenderer.RenderImage(image, area, levels, colors, tables, factor, blueToneAdjustment, new StepContext());

    private static byte[] Pixel(RgbImage image, int x) => image.Pixels[(x * 3)..(x * 3 + 3)];
}
