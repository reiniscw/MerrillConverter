using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;
using static MerrillConverter.Core.Tests.Processing.NoiseReductionTestData;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>
/// Colour noise reduction (WP-4.1, SRS-PRC-006 to SRS-PRC-008, appendix B of
/// the SRS) and luminance noise reduction (WP-10.1, SRS-PRC-025 to
/// SRS-PRC-027).
/// </summary>
public class ColorNoiseReductionStepTests
{
    // Layer values of one colour, well inside the range of the 12-bit values.
    private static readonly double[] Colour = [1500, 1200, 900];
    private static readonly double[] OtherColour = [700, 1300, 2200];

    private static StepContext Context => new(TestContext.Current.CancellationToken);

    private static BlackAndWhiteLevel Reduce(RawImage image, ColorValues? values = null, bool on = true, bool luminance = false) =>
        ColorNoiseReductionStep.Apply(image, Levels, Deviation, ActiveArea(image.Width, image.Height),
            values ?? Values(), on, luminance, Context);

    /// <summary>One colour with noise whose strength differs per layer; the same for the same seed.</summary>
    private static Func<int, int, int, double> NoisyColour(int seed)
    {
        double[] sigma = [6, 8, 5];
        var random = new Random(seed);
        var noise = new Dictionary<(int, int, int), double>();
        return (x, y, k) =>
        {
            if (!noise.TryGetValue((x, y, k), out double value))
            {
                // Normal distribution by the method of Box and Muller.
                double normal = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
                noise[(x, y, k)] = value = Colour[k] + sigma[k] * normal;
            }
            return value;
        };
    }

    /// <summary>Asserts that every layer value of the active area is 4 times the value before, apart from rounding.</summary>
    private static void AssertActiveAreaUnchanged(RawImage before, RawImage after)
    {
        var area = ActiveArea(before.Width, before.Height);
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
                for (int k = 0; k < 3; k++)
                {
                    int i = (y * before.Width + x) * 3 + k;
                    Assert.True(Math.Abs(after.Data[i] - 4 * before.Data[i]) <= 1,
                        $"Pixel ({x},{y}) layer {k}: {before.Data[i]} became {after.Data[i]}.");
                }
    }

    private static RawImage Copy(RawImage image)
    {
        var copy = new RawImage(image.Width, image.Height);
        image.Data.CopyTo(copy.Data, 0);
        return copy;
    }

    /// <summary>Standard deviation of the colour differences U and V of appendix B over the active area, from the white-balanced values.</summary>
    private static (double U, double V) ColourScatter(RawImage image, BlackAndWhiteLevel levels)
    {
        var area = ActiveArea(image.Width, image.Height);
        var u = new List<double>();
        var v = new List<double>();
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                double b = Balanced(image, levels, x, y, 0), m = Balanced(image, levels, x, y, 1), t = Balanced(image, levels, x, y, 2);
                u.Add(2 * b - 2 * t);
                v.Add(b - 2 * m + t);
            }
        return (Deviation(u), Deviation(v));

        static double Deviation(List<double> values)
        {
            double mean = values.Average();
            return Math.Sqrt(values.Sum(value => (value - mean) * (value - mean)) / values.Count);
        }
    }

    private static void AssertMeanOfBalancedValuesKept(RawImage before, RawImage after, BlackAndWhiteLevel levelsAfter)
    {
        var area = ActiveArea(before.Width, before.Height);
        double tolerance = MeanTolerance(Levels);
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                double meanBefore = 0, meanAfter = 0;
                for (int k = 0; k < 3; k++)
                {
                    meanBefore += Balanced(before, Levels, x, y, k) / 3;
                    meanAfter += Balanced(after, levelsAfter, x, y, k) / 3;
                }
                Assert.True(Math.Abs(meanAfter - meanBefore) <= tolerance,
                    $"Pixel ({x},{y}): mean {meanBefore:R} became {meanAfter:R}, tolerance {tolerance:R}.");
            }
    }

    [Theory]
    [InlineData(46, 42)]   // active area 40 x 36: with the second pass
    [InlineData(37, 29)]   // active area 31 x 23: without the second pass
    public void TC_U_13_OneColour_StaysUnchanged(int width, int height)
    {
        var before = Image(width, height, (_, _, k) => Colour[k]);
        var after = Copy(before);

        Reduce(after);

        AssertActiveAreaUnchanged(before, after);
    }

    [Theory]
    [InlineData(46, 42)]
    [InlineData(37, 29)]
    public void TC_U_13_NoisyColour_ScatterOfTheColourDifferencesBecomesSmaller(int width, int height)
    {
        var before = Image(width, height, NoisyColour(seed: 13));
        var after = Copy(before);

        var levels = Reduce(after);

        var (uBefore, vBefore) = ColourScatter(before, Levels);
        var (uAfter, vAfter) = ColourScatter(after, levels);
        Assert.True(uAfter < 0.5 * uBefore, $"Scatter of U: {uBefore} before, {uAfter} after.");
        Assert.True(vAfter < 0.5 * vBefore, $"Scatter of V: {vBefore} before, {vAfter} after.");
    }

    [Theory]
    [InlineData(46, 42)]
    [InlineData(37, 29)]
    public void TC_U_13_NoisyColour_MeanOfTheWhiteBalancedValuesOfEachPixelStaysTheSame(int width, int height)
    {
        var before = Image(width, height, NoisyColour(seed: 7));
        var after = Copy(before);

        var levels = Reduce(after);

        AssertMeanOfBalancedValuesKept(before, after, levels);
    }

    [Theory]
    [InlineData(46, 42, 20)]   // edge at a column that is a multiple of 4, with the second pass
    [InlineData(46, 42, 17)]
    [InlineData(37, 29, 13)]   // without the second pass
    public void TC_U_13_SharpEdgeBetweenTwoColours_StaysInPlace(int width, int height, int edge)
    {
        var before = Image(width, height, (x, _, k) => x < edge ? Colour[k] : OtherColour[k]);
        var after = Copy(before);

        var levels = Reduce(after);

        AssertActiveAreaUnchanged(before, after);
        AssertMeanOfBalancedValuesKept(before, after, levels);
    }

    [Fact]
    public void TC_U_13_SizeThatCannotBeDividedBy4_CompletesWithoutTheSecondPass()
    {
        // Active areas of 31 x 24, 28 x 23 and 1 x 1 pixels.
        foreach (var (width, height) in new[] { (37, 30), (34, 29), (7, 7) })
        {
            var before = Image(width, height, (_, _, k) => Colour[k]);
            var after = Copy(before);

            var levels = Reduce(after);

            AssertActiveAreaUnchanged(before, after);
            Assert.Equal(Black.Select(value => value * 4), levels.BlackLevel);
        }
    }

    [Fact]
    public void TC_U_14_ResultDoesNotDependOnTheIsoValue()
    {
        const int Width = 46, Height = 42;
        RawImage? first = null;
        BlackAndWhiteLevel? firstLevels = null;
        var isoScalings = new List<double>();
        foreach (double iso in new[] { 100.0, 400.0, 1600.0, 6400.0 })
        {
            var cameraData = CameraData(Width, Height, captureIso: iso);
            var image = Image(Width, Height, NoisyColour(seed: 5));
            var context = Context;
            var levels = LevelStep.Determine(cameraData, image, context);
            var values = ColorValuesStep.Compute(cameraData, new X3fHeader(3, 0, 0, "Auto", "Vivid"), PropertyList.Empty, colorModeMatrix: false, context);
            var deviation = ColorNoiseReductionStep.MeasureBlackDeviation(image, levels, cameraData, context);
            var activeArea = ActiveAreaStep.Determine(cameraData, image, context);
            isoScalings.Add(values.IsoScaling);

            var result = ColorNoiseReductionStep.Apply(image, levels, deviation, activeArea, values, true, false, context);

            first ??= image;
            firstLevels ??= result;
            Assert.Equal(first.Data, image.Data);
            Assert.Equal(firstLevels.BlackLevel, result.BlackLevel);
            Assert.Equal(firstLevels.WhiteLevel, result.WhiteLevel);
        }
        Assert.Equal(new[] { 1.0, 4.0, 16.0, 64.0 }, isoScalings);
    }

    [Fact]
    public void TC_U_14_SwitchedOn_AllValuesAndTheLevelsAreFourTimesAsLarge()
    {
        // Outside the active area: values whose fourfold exceeds 65535 are limited.
        var before = Image(46, 42, (_, _, k) => Colour[k]);
        before.Data[0] = 20000;          // pixel (0,0), first layer
        before.Data[5] = 16384;          // pixel (1,0), third layer
        before.Data[^1] = 16383;         // last pixel, third layer
        var after = Copy(before);

        var levels = Reduce(after);

        var area = ActiveArea(before.Width, before.Height);
        for (int y = 0; y < before.Height; y++)
            for (int x = 0; x < before.Width; x++)
            {
                if (x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom) continue;
                for (int k = 0; k < 3; k++)
                {
                    int i = (y * before.Width + x) * 3 + k;
                    Assert.Equal(Math.Min(65535, 4 * before.Data[i]), after.Data[i]);
                }
            }
        Assert.Equal(65535, after.Data[0]);
        Assert.Equal(65535, after.Data[5]);
        Assert.Equal(65532, after.Data[^1]);
        AssertActiveAreaUnchanged(before, after);
        Assert.Equal(new[] { 800.0, 840.0, 760.0 }, levels.BlackLevel);
        Assert.Equal(new[] { 16380, 16380, 16380 }, levels.WhiteLevel);
    }

    [Fact]
    public void TC_U_14_SwitchedOff_AllValuesAndTheLevelsAsRead()
    {
        var before = Image(46, 42, NoisyColour(seed: 3));
        var after = Copy(before);
        var levels = Levels;

        var result = ColorNoiseReductionStep.Apply(after, levels, Deviation, ActiveArea(46, 42), Values(), false, false, Context);

        Assert.Equal(before.Data, after.Data);
        Assert.Same(levels, result);
    }

    // ---- TC-U-97: luminance noise reduction ----

    /// <summary>The shares of SRS-PRC-025.</summary>
    private static readonly double[] Shares = [0.15, 0.30, 0.55];

    /// <summary>
    /// Two sets of white balance gains as in the test files: the first layer
    /// is amplified two to three times, the third is attenuated (section 12.2
    /// of the concept). The noise becomes less because of this.
    /// </summary>
    public static TheoryData<double, double, double, double> GainsAndIsoScalings() => new()
    {
        { 2.4, 1.3, 0.8, 1 },
        { 3.0, 1.6, 0.7, 4 },
    };

    [Theory]
    [InlineData(46, 42)]
    [InlineData(37, 29)]
    public void TC_U_97_OneColourAndSharpEdge_StayUnchanged(int width, int height)
    {
        double[] grey = [.. Enumerable.Range(0, 3).Select(k => Black[k] + 600 / Gains[k])];
        foreach (var pixel in new Func<int, int, int, double>[]
                 {
                     (_, _, k) => grey[k],
                     (_, _, k) => Colour[k],
                     (x, _, k) => x < 17 ? Colour[k] : OtherColour[k],
                 })
        {
            var before = Image(width, height, pixel);
            var after = Copy(before);

            var levels = Reduce(after, luminance: true);

            AssertActiveAreaUnchanged(before, after);
            Assert.Equal(Black.Select(value => value * 4), levels.BlackLevel);
            Assert.Equal(White.Select(value => value * 4), levels.WhiteLevel);
        }
    }

    [Theory]
    [MemberData(nameof(GainsAndIsoScalings))]
    public void TC_U_97_DarkNoisyColour_KeepsTheWeightedMeanAndTheColourDifferencesAndHasLessLuminanceNoise(
        double gain0, double gain1, double gain2, double isoScaling)
    {
        const int Width = 134, Height = 102;
        double[] gains = [gain0, gain1, gain2];
        var values = new ColorValues(gains, gains, MerrillConverter.Core.Tests.Colour.ColorValuesStepTests.SrgbToXyz, isoScaling);
        var before = Image(Width, Height, DarkNoise(gains));
        RawImage without = Copy(before), with = Copy(before);

        var levelsWithout = Reduce(without, values);
        var levels = Reduce(with, values, luminance: true);

        Assert.Equal(levelsWithout.BlackLevel, levels.BlackLevel);
        Assert.Equal(levelsWithout.WhiteLevel, levels.WhiteLevel);

        // Half a stored step per layer, white-balanced, plus a margin for the arithmetic in single precision.
        double[] step = [.. Enumerable.Range(0, 3).Select(k => 0.5 * gains[k] / (levels.WhiteLevel[k] - levels.BlackLevel[k]) + 1e-6)];
        double meanTolerance = step.Zip(Shares, (s, share) => s * share).Sum();
        double uTolerance = 2 * (2 * step[0] + 2 * step[2]), vTolerance = 2 * (step[0] + 2 * step[1] + step[2]);
        var area = ActiveArea(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                if (x < area.Left || x >= area.Right || y < area.Top || y >= area.Bottom)
                {
                    int i = (y * Width + x) * 3;
                    Assert.Equal(without.Data.AsSpan(i, 3), with.Data.AsSpan(i, 3));
                    continue;
                }
                double[] original = BalancedPixel(before, Levels, gains, x, y);
                double[] a = BalancedPixel(without, levels, gains, x, y), b = BalancedPixel(with, levels, gains, x, y);
                double meanBefore = original.Zip(Shares, (v, share) => v * share).Sum(), meanAfter = b.Zip(Shares, (v, share) => v * share).Sum();
                Assert.True(Math.Abs(meanAfter - meanBefore) <= meanTolerance, $"Pixel ({x},{y}): weighted mean {meanBefore:R} became {meanAfter:R}.");
                Assert.True(Math.Abs(2 * (a[0] - a[2]) - 2 * (b[0] - b[2])) <= uTolerance, $"Pixel ({x},{y}): U differs.");
                Assert.True(Math.Abs(a[0] - 2 * a[1] + a[2] - (b[0] - 2 * b[1] + b[2])) <= vTolerance, $"Pixel ({x},{y}): V differs.");
            }

        double scatterWithout = LightnessScatter(without, levels, values), scatterWith = LightnessScatter(with, levels, values);
        TestContext.Current.SendDiagnosticMessage($"Scatter of L*: {scatterWithout:0.000} without, {scatterWith:0.000} with the luminance noise reduction.");
        Assert.True(scatterWith < 0.9 * scatterWithout, $"Scatter of L*: {scatterWithout} without, {scatterWith} with.");
    }

    [Fact]
    public void TC_U_97_IsoValue_HasNoInfluence()
    {
        var before = Image(46, 42, DarkNoise(Gains));
        RawImage low = Copy(before), high = Copy(before);

        Reduce(low, Values(isoScaling: 1), luminance: true);
        Reduce(high, Values(isoScaling: 16), luminance: true);

        Assert.Equal(low.Data, high.Data);
    }

    [Fact]
    public void TC_U_97_ColourNoiseReductionOff_TheOptionChangesNothing()
    {
        var before = Image(46, 42, DarkNoise(Gains));
        var after = Copy(before);
        var levels = Levels;

        var result = ColorNoiseReductionStep.Apply(after, levels, Deviation, ActiveArea(46, 42), Values(), false, true, Context);

        Assert.Equal(before.Data, after.Data);
        Assert.Same(levels, result);
    }

    /// <summary>
    /// One dark colour with the noise measured in section 12.2 of the
    /// concept: the variance of a layer value is r^2 + g * (value - black level).
    /// </summary>
    private static Func<int, int, int, double> DarkNoise(double[] gains)
    {
        double[] readNoise = [3.00, 3.31, 1.57], growth = [0.068, 0.093, 0.153], colour = [0.011, 0.010, 0.008];
        var random = new Random(97);
        return (_, _, k) =>
        {
            double signal = colour[k] / gains[k] * (White[k] - Black[k]);
            double normal = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
            return Black[k] + signal + Math.Sqrt(readNoise[k] * readNoise[k] + growth[k] * signal) * normal;
        };
    }

    private static double[] BalancedPixel(RawImage image, BlackAndWhiteLevel levels, double[] gains, int x, int y) =>
        [.. Enumerable.Range(0, 3).Select(k =>
            (image.Data[(y * image.Width + x) * 3 + k] - levels.BlackLevel[k]) / (levels.WhiteLevel[k] - levels.BlackLevel[k]) * gains[k])];

    /// <summary>Standard deviation of L* over the active area; the camera white has L* 100.</summary>
    private static double LightnessScatter(RawImage image, BlackAndWhiteLevel levels, ColorValues values)
    {
        var area = ActiveArea(image.Width, image.Height);
        double[] gains = [.. values.WhiteBalanceGains];
        var lightness = new List<double>();
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                double[] pixel = BalancedPixel(image, levels, gains, x, y);
                double luminance = Enumerable.Range(0, 3).Sum(k => values.CameraToXyz[3 + k] * pixel[k]) / ToneCurve.CameraWhite;
                lightness.Add(luminance > 216.0 / 24389 ? 116 * Math.Cbrt(luminance) - 16 : luminance * 24389 / 27);
            }
        double mean = lightness.Average();
        return Math.Sqrt(lightness.Sum(value => (value - mean) * (value - mean)) / lightness.Count);
    }

    [Fact]
    public async Task Result_DoesNotDependOnTheNumberOfThreads()
    {
        var input = Image(300, 77, NoisyColour(seed: 11));
        var parallel = Copy(input);
        var single = Copy(input);

        Reduce(parallel);
        // Parallel.For uses the scheduler of the calling task: here one that runs one task at a time.
        var scheduler = new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default, maxConcurrencyLevel: 1).ExclusiveScheduler;
        await Task.Factory.StartNew(() => Reduce(single), TestContext.Current.CancellationToken, TaskCreationOptions.None, scheduler);

        Assert.Equal(parallel.Data, single.Data);
    }

    [Fact]
    public void BlackDeviation_IsTheStandardDeviationAroundTheBlackLevelInTheLightShieldedAreas()
    {
        const int Width = 30, Height = 20;
        var image = Image(Width, Height, (_, _, k) => Colour[k]);
        // The dark pixels alternate 2 below and 2 above the black level of the first layer, 1 in the third.
        int n = 0;
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = (y * Width + x) * 3;
                if (image.Data[i] != DarkValue[0] || image.Data[i + 1] != DarkValue[1]) continue;
                int sign = n++ % 2 == 0 ? -1 : 1;
                image.Data[i] = (ushort)(200 + 2 * sign);
                image.Data[i + 2] = (ushort)(190 + sign);
            }

        var deviation = ColorNoiseReductionStep.MeasureBlackDeviation(image, Levels, CameraData(Width, Height), Context);

        // The areas hold an even number of pixels: 2 x 24 in the top and bottom rows, 2 x 20 in the left columns.
        Assert.Equal(0, n % 2);
        Assert.Equal(2, deviation[0], 1e-12);
        Assert.Equal(0, deviation[1], 1e-12);
        Assert.Equal(1, deviation[2], 1e-12);
    }

    [Fact]
    public void BlackDeviation_WithoutAreas_FailsLikeTheBlackLevel()
    {
        var image = Image(30, 20, (_, _, k) => Colour[k]);
        var complete = CameraData(30, 20);

        var withoutAreas = new CameraData
        {
            Matrices = complete.Matrices.Where(m => !m.Key.StartsWith("DarkShield", StringComparison.Ordinal)).ToDictionary(),
        };
        var exception = Assert.Throws<ConversionException>(() =>
            ColorNoiseReductionStep.MeasureBlackDeviation(image, Levels, withoutAreas, Context));
        Assert.Equal(CauseCode.BlackLevelAreasMissing, exception.Cause);

        var withoutKeep = new CameraData { Matrices = complete.Matrices.Where(m => m.Key != "KeepImageArea").ToDictionary() };
        exception = Assert.Throws<ConversionException>(() =>
            ColorNoiseReductionStep.MeasureBlackDeviation(image, Levels, withoutKeep, Context));
        Assert.Equal(CauseCode.ActiveAreaMissing, exception.Cause);
    }

    [Fact]
    public void Apply_WithWrongArguments_Throws()
    {
        var image = Image(30, 20, (_, _, k) => Colour[k]);
        Assert.Throws<ArgumentException>(() =>
            ColorNoiseReductionStep.Apply(image, Levels, [1.0, 2.0], ActiveArea(30, 20), Values(), true, false, Context));
        Assert.Throws<ArgumentException>(() =>
            ColorNoiseReductionStep.Apply(image, Levels, Deviation, new PixelRectangle(0, 0, 31, 20), Values(), true, false, Context));
        Assert.Throws<ArgumentException>(() =>
            ColorNoiseReductionStep.Apply(image, Levels, Deviation, default, Values(), true, false, Context));
    }

    [Fact]
    public void Apply_Cancelled_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var image = Image(46, 42, (_, _, k) => Colour[k]);

        Assert.ThrowsAny<OperationCanceledException>(() => ColorNoiseReductionStep.Apply(image, Levels, Deviation,
            ActiveArea(46, 42), Values(), true, false, new StepContext(cancellation.Token)));
        Assert.ThrowsAny<OperationCanceledException>(() =>
            ColorNoiseReductionStep.MeasureBlackDeviation(image, Levels, CameraData(46, 42), new StepContext(cancellation.Token)));
    }
}
