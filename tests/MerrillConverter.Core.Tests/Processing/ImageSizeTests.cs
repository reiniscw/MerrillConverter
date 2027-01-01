using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;
using static MerrillConverter.Core.Tests.Processing.NoiseReductionTestData;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>
/// TC-U-06: the processing steps on images of other sizes than the full
/// resolution (WP-4.2, SRS-X3F-008), among them sizes that cannot be divided
/// by 4.
/// </summary>
/// <remarks>
/// The first test runs every step of section 2 of the SRS from step 2 to
/// step 10 in the order of the conversion on one image of each size and
/// checks the expectation of the test case of each step that a size can
/// affect; the other tests check the colour noise reduction and both
/// desaturations against their values calculated by hand on every size.
/// </remarks>
public class ImageSizeTests
{
    private static readonly double[] Colour = [1500, 1200, 900];

    /// <summary>Marks a defective pixel before the steps, far from any value around it.</summary>
    private const ushort Marker = 60000;

    /// <summary>Value of the pixel listed as saturated: above 90 % of the range from black to white (SRS-PRC-010).</summary>
    private const ushort Bright = 3900;

    private static readonly X3fHeader Header = new(3, 0, 0, "Auto", "Vivid");

    /// <summary>
    /// Width and height of the stored image and the ratio of the sensor to the
    /// image; the active area is 6 pixels narrower and lower.
    /// </summary>
    public static TheoryData<int, int, int> Sizes() => new()
    {
        { 7, 7, 1 },        // active area 1 x 1
        { 9, 8, 1 },        // 3 x 2
        { 10, 10, 2 },      // 4 x 4: the second pass on a single pixel
        { 13, 11, 1 },      // 7 x 5
        { 34, 30, 2 },      // 28 x 24
        { 45, 30, 4 },      // 39 x 24
        { 101, 67, 1 },     // 95 x 61
        { 102, 70, 4 },     // 96 x 64
        { 622, 414, 4 },    // 616 x 408, a raw resolution below Low
    };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void TC_U_06_EveryStep_CompletesOnImagesOfOtherSizes(int width, int height, int scale)
    {
        var cameraData = WithDataOfTheSteps(CameraData(width, height, scale), width, height);
        var image = Image(width, height, (_, _, k) => Colour[k]);
        // Outside the light-shielded areas the image has the colour of the active area as well,
        // so that every defective pixel has this colour around it.
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (image.Data[(y * width + x) * 3] == 1000)
                    for (int k = 0; k < 3; k++) image.Data[(y * width + x) * 3 + k] = (ushort)Colour[k];
        var expected = (ushort[])image.Data.Clone();
        foreach (var (x, y) in DefectivePixels(width, height)) Set(image, x, y, Marker);
        Set(image, width - 1, 0, Bright);
        expected[(width - 1) * 3] = expected[(width - 1) * 3 + 1] = expected[(width - 1) * 3 + 2] = Bright;
        var context = new StepContext(TestContext.Current.CancellationToken);

        // Step 2: black and white level, active area (TC-U-10, TC-U-11): the areas scaled from the sensor to the image.
        var levels = LevelStep.Determine(cameraData, image, context);
        Assert.Equal(Black, levels.BlackLevel);
        Assert.Equal(White, levels.WhiteLevel);
        var activeArea = ActiveAreaStep.Determine(cameraData, image, context);
        Assert.Equal(ActiveArea(width, height), activeArea);
        var values = ColorValuesStep.Compute(cameraData, Header, PropertyList.Empty, colorModeMatrix: false, context);
        var deviation = ColorNoiseReductionStep.MeasureBlackDeviation(image, levels, cameraData, context);
        Assert.Equal(new[] { 0.0, 0.0, 0.0 }, deviation);

        // Step 3 (TC-U-12): the pixel in the middle of the active area and the corner pixel, which has
        // only two neighbours, get the mean of their neighbours, here the colour around them.
        DefectivePixelStep.Apply(cameraData, image, context);
        Assert.Equal(expected, image.Data);

        // Step 4 (TC-U-13, TC-U-14): one colour stays, everything else is 4 times as large.
        var before = (ushort[])image.Data.Clone();
        levels = ColorNoiseReductionStep.Apply(image, levels, deviation, activeArea, values, true, true, context);
        Assert.Equal(Black.Select(value => value * 4), levels.BlackLevel);
        Assert.Equal(White.Select(value => value * 4), levels.WhiteLevel);
        for (int i = 0; i < before.Length; i++)
            Assert.True(Math.Abs(image.Data[i] - 4 * before[i]) <= 1, $"Value {i}: {before[i]} became {image.Data[i]}.");

        // Step 5 (TC-U-15): the listed pixel, the last of the first row, is at the white level, the others unchanged.
        before = (ushort[])image.Data.Clone();
        SaturatedPixelStep.Apply(cameraData, image, levels, context);
        for (int k = 0; k < 3; k++) before[(width - 1) * 3 + k] = (ushort)levels.WhiteLevel[k];
        Assert.Equal(before, image.Data);

        // Step 6 (TC-U-16, TC-U-19): the tables span the whole stored image of any size.
        var tables = BorderCorrectionStep.Compute(cameraData, BorderCorrectionTestData.Properties(32), context);
        Assert.NotNull(tables);
        tables = AdditionalBorderCorrectionStep.Apply(tables, cameraData, Header, additionalBorderCorrection: true, context);

        // Steps 7 and 8 complete; their values on images of these sizes are checked in the test below.
        DarkToneDesaturationStep.Apply(image, levels, values, activeArea, tables, context);
        HighlightDesaturationStep.Apply(image, levels, values, activeArea, tables, context);

        // Step 9: the colour profile does not depend on the size.
        var profile = ColorProfileStep.Compute(values, true, context);
        Assert.All(profile.AsShotNeutral, value => Assert.True(double.IsFinite(value) && value > 0));

        // Step 10 (TC-U-50, TC-U-51): the preview images in the sizes of SRS-PRV-003 to SRS-PRV-005.
        var previews = PreviewRenderer.Render(image, activeArea, levels, values, tables, true, context);
        int small = PreviewRenderer.GetSmallImageFactor(activeArea.Width, activeArea.Height);
        int large = PreviewRenderer.GetJpegImageFactor(activeArea.Width, activeArea.Height);
        Assert.Equal((activeArea.Width / small, activeArea.Height / small), (previews.SmallImage.Width, previews.SmallImage.Height));
        Assert.Equal((activeArea.Width / large, activeArea.Height / large), (previews.JpegImage.Width, previews.JpegImage.Height));

        Assert.Empty(context.Notes);
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void TC_U_06_ColorNoiseReduction_OnANoisyImageOfOtherSize_KeepsTheMeanOfTheBalancedValues(int width, int height, int scale)
    {
        _ = scale;
        var random = new Random(width * 1000 + height);
        var image = Image(width, height, (_, _, k) => Colour[k] + 6 * (random.NextDouble() - 0.5) * (k + 1));
        var before = (ushort[])image.Data.Clone();
        var area = ActiveArea(width, height);

        var levels = ColorNoiseReductionStep.Apply(image, Levels, Deviation, area, Values(),
            true, false, new StepContext(TestContext.Current.CancellationToken));

        var original = new RawImage(width, height);
        before.CopyTo(original.Data, 0);
        double tolerance = MeanTolerance(Levels);
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                double meanBefore = 0, meanAfter = 0;
                for (int k = 0; k < 3; k++)
                {
                    meanBefore += Balanced(original, Levels, x, y, k) / 3;
                    meanAfter += Balanced(image, levels, x, y, k) / 3;
                }
                Assert.True(Math.Abs(meanAfter - meanBefore) <= tolerance, $"Pixel ({x},{y}): {meanBefore:R} became {meanAfter:R}.");
            }
    }

    /// <summary>
    /// Both desaturations (TC-U-20, TC-U-21, TC-U-22) on an image that runs
    /// from deep shadows on the left to above the camera white on the right,
    /// with a border correction: every value is the value calculated by hand,
    /// whatever the size of the blocks of 4 x 4 pixels at the edges.
    /// </summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void TC_U_06_Desaturations_OnImagesOfOtherSizes_GiveTheValuesCalculatedByHand(int width, int height, int scale)
    {
        _ = scale;
        var colour = DesaturationTestData.ShotColour(1.0, Gains);
        var tables = DesaturationTestData.Tables([1.3, 1.2, 1.1, 1.0], [1.0, 1.05, 1.1, 1.0], [1.4, 1.2, 1.2, 1.0]);
        var image = new RawImage(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                double t = (x + 0.5) / width;
                image.Data[(y * width + x) * 3] = (ushort)Math.Round(Black[0] + t * 3000 + 5 * (y % 7));
                image.Data[(y * width + x) * 3 + 1] = (ushort)Math.Round(Black[1] + t * 2600);
                image.Data[(y * width + x) * 3 + 2] = (ushort)Math.Round(Black[2] + t * 2000 + 3 * (y % 5));
            }
        var area = ActiveArea(width, height);
        var context = new StepContext(TestContext.Current.CancellationToken);

        var before = (ushort[])image.Data.Clone();
        double[] darkTones = DesaturationTestData.DarkTones(image, Levels, colour, area, tables);
        DarkToneDesaturationStep.Apply(image, Levels, colour, area, tables, context);
        AssertDesaturated(before, image, colour, area, tables, darkTones);

        before = (ushort[])image.Data.Clone();
        double[] highlights = DesaturationTestData.Highlights(image, Levels, colour, area, tables);
        HighlightDesaturationStep.Apply(image, Levels, colour, area, tables, context);
        AssertDesaturated(before, image, colour, area, tables, highlights);
    }

    /// <summary>
    /// Pixels outside the area and those that the hand calculation leaves
    /// unchanged keep their values; every other value is the value calculated
    /// by hand, stored and rounded, and at most the white level.
    /// </summary>
    private static void AssertDesaturated(ushort[] before, RawImage after, ColorValues colour, PixelRectangle area,
        BorderCorrectionTables tables, double[] expected)
    {
        for (int y = 0; y < after.Height; y++)
            for (int x = 0; x < after.Width; x++)
                for (int k = 0; k < 3; k++)
                {
                    int index = (y * after.Width + x) * 3 + k;
                    bool inside = x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom;
                    double value = inside ? expected[((y - area.Top) * area.Width + x - area.Left) * 3 + k] : double.NaN;
                    if (double.IsNaN(value))
                    {
                        Assert.True(before[index] == after.Data[index], $"Pixel ({x},{y}) layer {k} changed.");
                        continue;
                    }
                    double stored = Math.Clamp(DesaturationTestData.Stored(value, Levels, colour, tables, k, x, y, after),
                        0, Levels.WhiteLevel[k]);
                    Assert.True(Math.Abs(after.Data[index] - stored) <= 0.5 + 1e-9,
                        $"Pixel ({x},{y}) layer {k}: {after.Data[index]}, calculated {stored:R}.");
                }
    }

    /// <summary>
    /// The pixels listed as defective: the one in the middle of the active
    /// area and the bottom right corner of the stored image.
    /// </summary>
    private static (int X, int Y)[] DefectivePixels(int width, int height) =>
        [(3 + (width - 6) / 2, 3 + (height - 6) / 2), (width - 1, height - 1)];

    /// <summary>
    /// The camera data of the image sizes with the data of the steps 3 to 6:
    /// the defective pixels of <see cref="DefectivePixels"/> (<c>BadPixelsF20</c>,
    /// in positions of the stored image), the last pixel of the first row as
    /// saturated in every layer, one calibration set of the border correction
    /// at aperture 4 and 32 mm, and the value of the additional border
    /// correction for the white balance "Auto".
    /// </summary>
    private static CameraData WithDataOfTheSteps(CameraData cameraData, int width, int height)
    {
        var set = CalibrationSet.Create("SpatialGainsProps_4_32", 1);
        var border = BorderCorrectionTestData.Camera([set], captureAperture: 4.0);
        var matrices = new Dictionary<string, CameraDataMatrix>(cameraData.Matrices);
        foreach (var (name, matrix) in border.Matrices) matrices[name] = matrix;
        var (first, second) = (DefectivePixels(width, height)[0], DefectivePixels(width, height)[1]);
        matrices["BadPixelsF20"] = CameraDataMatrix.FromIntegers([3, 2], [first.Y, first.X, 0, second.Y, second.X, 0]);
        foreach (string list in new[] { "SatMapR", "SatMapG", "SatMapB" })
            matrices[list] = CameraDataMatrix.FromIntegers([2], [width - 1, 1]);
        matrices["ShadingOfAuto"] = CameraDataMatrix.FromFloats([2, 2], [0.05, 0.11, -0.02, 0.07]);

        var lists = new Dictionary<string, PropertyList>(cameraData.PropertyLists);
        foreach (var (name, list) in border.PropertyLists) lists[name] = list;
        lists["WhiteBalanceColorShadingFactor"] = new([new("Auto", "ShadingOfAuto")]);
        return new CameraData { PropertyLists = lists, Matrices = matrices, Texts = cameraData.Texts };
    }

    private static void Set(RawImage image, int x, int y, ushort value)
    {
        for (int k = 0; k < 3; k++) image.Data[(y * image.Width + x) * 3 + k] = value;
    }
}
