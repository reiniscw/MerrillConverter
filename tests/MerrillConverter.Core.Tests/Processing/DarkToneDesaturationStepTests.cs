using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;
using static MerrillConverter.Core.Tests.Processing.DesaturationTestData;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>Desaturation of dark tones (WP-3.5, SRS-PRC-019 to SRS-PRC-021, SRS-PRC-024).</summary>
public class DarkToneDesaturationStepTests
{
    private const double Margin = 1e-9;

    private static StepContext Context => new(TestContext.Current.CancellationToken);

    private static void AssertUniform(RawImage image, int first, int second, int third)
    {
        for (int i = 0; i < image.Data.Length; i += 3)
            Assert.True(image.Data[i] == first && image.Data[i + 1] == second && image.Data[i + 2] == third,
                $"Pixel {i / 3}: {image.Data[i]} {image.Data[i + 1]} {image.Data[i + 2]}, expected {first} {second} {third}.");
    }

    /// <summary>
    /// Asserts that the pixels outside the area and those that the hand
    /// calculation leaves unchanged keep their values, and that every other
    /// value is the hand-calculated value, stored and rounded.
    /// </summary>
    private static void AssertDesaturated(ushort[] before, RawImage after, BlackAndWhiteLevel levels, ColorValues colour,
        PixelRectangle area, BorderCorrectionTables? tables, double[] expected)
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
                    double stored = Math.Clamp(Stored(value, levels, colour, tables, k, x, y, after), 0, ushort.MaxValue);
                    Assert.True(Math.Abs(after.Data[index] - stored) <= 0.5 + Margin,
                        $"Pixel ({x},{y}) layer {k}: {after.Data[index]}, calculated {stored:R}.");
                }
    }

    [Fact]
    public void TC_U_20_BrightColouredImage_IsUnchanged()
    {
        // Brightness (0.25 * 2000 + 0.5 * 1000 + 0.25 * 500) / 4095 = 0.27 > 0.115: share 1.
        var image = Uniform(9, 7, 2000, 1000, 500);

        DarkToneDesaturationStep.Apply(image, PlainLevels, ShotColour(), Whole(image), null, Context);

        AssertUniform(image, 2000, 1000, 500);
    }

    [Theory]
    // Brightness 225 / 4095 = 0.0549: share 1 + 0.16 * log2(0.0549 / 0.115) = 0.8295;
    // 225 + 0.8295 * (400 - 225) = 370.16, 225 + 0.8295 * (200 - 225) = 204.26, 225 + 0.8295 * (100 - 225) = 121.31.
    [InlineData(400, 200, 100, 1.0, 370, 204, 121)]
    // ISO scaling 2: level 0.1099, share 0.9895: 398.16, 200.26, 101.31.
    [InlineData(400, 200, 100, 2.0, 398, 200, 101)]
    // Brightness 462.5 / 4095 = 0.1129: share 0.9958: 898.18, 400.26, 151.30.
    [InlineData(900, 400, 150, 1.0, 898, 400, 151)]
    // Brightness 22.5 / 4095 = 0.0055: 1 + 0.16 * log2(0.0478) = 0.298, limited to 0.35: 28.625, 21.625, 18.125.
    [InlineData(40, 20, 10, 1.0, 29, 22, 18)]
    // Brightness 467.5 / 4095: share 0.99832 < 0.999: 1867.64, 0.79, 0.79.
    [InlineData(1870, 0, 0, 1.0, 1868, 1, 1)]
    // Brightness 470 / 4095: share 0.99955 >= 0.999: unchanged (moved it would be 1879.36).
    [InlineData(1880, 0, 0, 1.0, 1880, 0, 0)]
    public void TC_U_20_DarkColouredImage_KeepsTheShareOfItsColour(int first, int second, int third, double iso,
        int expectedFirst, int expectedSecond, int expectedThird)
    {
        var image = Uniform(10, 6, first, second, third);

        DarkToneDesaturationStep.Apply(image, PlainLevels, ShotColour(iso), Whole(image), null, Context);

        AssertUniform(image, expectedFirst, expectedSecond, expectedThird);
    }

    [Fact]
    public void TC_U_20_ImageAtOrBelowTheBlackLevel_KeepsTheSmallestShare()
    {
        var levels = new BlackAndWhiteLevel([100, 100, 100], [4095, 4095, 4095]);

        // Below black: brightness (0.25 * -5 + 0.5 * 0 + 0.25 * -10) / 3995 < 0, share 0.35, in steps of the stored values:
        // -3.75 + 0.35 * (-5 + 3.75) = -4.1875, -3.75 + 0.35 * 3.75 = -2.4375, -3.75 + 0.35 * (-10 + 3.75) = -5.9375.
        var below = Uniform(8, 8, 95, 100, 90);
        DarkToneDesaturationStep.Apply(below, levels, ShotColour(), Whole(below), null, Context);
        AssertUniform(below, 96, 98, 94);

        // At black: brightness 0, every value stays at black.
        var atBlack = Uniform(8, 8, 100, 100, 100);
        DarkToneDesaturationStep.Apply(atBlack, levels, ShotColour(), Whole(atBlack), null, Context);
        AssertUniform(atBlack, 100, 100, 100);
    }

    [Fact]
    public void TC_U_20_ImageDarkOnTheLeftAndBrightOnTheRight_ChangesTheShareSteadilyBetweenBlockCentres()
    {
        // Active area of 30 x 7 pixels (not divisible by 4) inside a stored image of 38 x 10 pixels.
        var image = new RawImage(38, 10);
        var area = new PixelRectangle(3, 1, 33, 8);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                int[] value = x - area.Left < 15 ? [300, 150, 80] : [3000, 2000, 1500];
                for (int k = 0; k < 3; k++) image.Data[(y * image.Width + x) * 3 + k] = (ushort)(value[k] + x % 3);
            }
        var before = (ushort[])image.Data.Clone();
        var colour = ShotColour();

        double[] expected = DarkTones(image, PlainLevels, colour, area, null, out double[] shares);
        DarkToneDesaturationStep.Apply(image, PlainLevels, colour, area, null, Context);

        AssertDesaturated(before, image, PlainLevels, colour, area, null, expected);
        for (int row = 0; row < area.Height; row++)
        {
            // In every row the share rises steadily from the dark to the bright side ...
            for (int column = 1; column < area.Width; column++)
                Assert.True(shares[row * area.Width + column] >= shares[row * area.Width + column - 1] - 1e-12,
                    $"Row {row}, column {column}: share falls.");
            // ... linearly between the centres of the blocks 2 and 3 (pixels 9.5 and 13.5) ...
            double step = shares[row * area.Width + 11] - shares[row * area.Width + 10];
            Assert.True(step > 0);
            Assert.Equal(step, shares[row * area.Width + 12] - shares[row * area.Width + 11], 12);
            Assert.Equal(step, shares[row * area.Width + 13] - shares[row * area.Width + 12], 12);
            // ... from a changed pixel at the left to an unchanged one at the right.
            Assert.False(double.IsNaN(expected[row * area.Width * 3]), "The leftmost pixel is not changed.");
            Assert.True(double.IsNaN(expected[(row * area.Width + area.Width - 1) * 3]), "The rightmost pixel is changed.");
        }
    }

    [Fact]
    public void TC_U_22_DarkTones_WithStronglyDifferentGainsAndBorderCorrection_StoreWholeNumbersThatGiveTheHandValues()
    {
        var levels = new BlackAndWhiteLevel([100, 120, 90], [4095, 4095, 4000]);
        var colour = ShotColour(1.5, [2.2, 1.0, 0.45]);
        var tables = Tables([1.8, 1.6, 1.4, 1.2], [1.0, 1.05, 1.1, 1.0], [0.6, 0.7, 0.8, 0.9]);
        var image = new RawImage(21, 14);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                image.Data[(y * image.Width + x) * 3] = (ushort)(130 + 3 * x + y);
                image.Data[(y * image.Width + x) * 3 + 1] = (ushort)(200 + 2 * y);
                image.Data[(y * image.Width + x) * 3 + 2] = (ushort)(400 + 5 * x);
            }
        var area = new PixelRectangle(1, 2, 20, 13);
        var before = (ushort[])image.Data.Clone();

        double[] expected = DarkTones(image, levels, colour, area, tables);
        DarkToneDesaturationStep.Apply(image, levels, colour, area, tables, Context);

        int changed = 0;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
                for (int k = 0; k < 3; k++)
                {
                    double value = expected[((y - area.Top) * area.Width + x - area.Left) * 3 + k];
                    int stored = image.Data[(y * image.Width + x) * 3 + k];
                    if (double.IsNaN(value)) continue;
                    changed++;
                    // Multiplied by gain and border correction again: the hand value within half a step.
                    double corrected = Corrected(stored, levels, colour, tables, k, x, y, image);
                    Assert.True(Math.Abs(corrected - value) <= Step(levels, colour, tables, k, x, y, image) / 2 + Margin,
                        $"Pixel ({x},{y}) layer {k}: {corrected:R}, by hand {value:R}.");
                }
        Assert.True(changed > 0, "No pixel was desaturated.");
        AssertDesaturated(before, image, levels, colour, area, tables, expected);
    }

    [Fact]
    public void WithoutBorderCorrection_TheStepRunsAsWithACorrectionOf1()
    {
        var image = Uniform(12, 8, 400, 200, 100);
        var withOnes = Uniform(12, 8, 400, 200, 100);
        var ones = Tables([1, 1, 1, 1], [1, 1, 1, 1], [1, 1, 1, 1]);

        DarkToneDesaturationStep.Apply(image, PlainLevels, ShotColour(), Whole(image), null, Context);
        DarkToneDesaturationStep.Apply(withOnes, PlainLevels, ShotColour(), Whole(withOnes), ones, Context);

        Assert.Equal(withOnes.Data, image.Data);
        AssertUniform(image, 370, 204, 121);
    }

    [Fact]
    public void ActiveAreaOutsideTheImage_IsRejected()
    {
        var image = Uniform(8, 8, 400, 200, 100);

        Assert.Throws<ArgumentException>(() => DarkToneDesaturationStep.Apply(
            image, PlainLevels, ShotColour(), new PixelRectangle(0, 0, 9, 8), null, Context));
    }

    [Fact]
    public void Cancelled_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var image = Uniform(8, 8, 400, 200, 100);

        Assert.ThrowsAny<OperationCanceledException>(() => DarkToneDesaturationStep.Apply(
            image, PlainLevels, ShotColour(), Whole(image), null, new StepContext(cancellation.Token)));
    }
}
