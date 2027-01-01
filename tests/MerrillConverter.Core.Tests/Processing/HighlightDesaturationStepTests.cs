using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;
using static MerrillConverter.Core.Tests.Processing.DesaturationTestData;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>Highlight desaturation (WP-3.6, SRS-PRC-022 to SRS-PRC-024).</summary>
public class HighlightDesaturationStepTests
{
    private const double Margin = 1e-9;

    private static StepContext Context => new(TestContext.Current.CancellationToken);

    private static void AssertUniform(RawImage image, int first, int second, int third)
    {
        for (int i = 0; i < image.Data.Length; i += 3)
            Assert.True(image.Data[i] == first && image.Data[i + 1] == second && image.Data[i + 2] == third,
                $"Pixel {i / 3}: {image.Data[i]} {image.Data[i + 1]} {image.Data[i + 2]}, expected {first} {second} {third}.");
    }

    [Theory]
    // Brightness (0.25 * 1500 + 0.5 * 1200 + 0.25 * 1014) / 4095 = 0.3 = 0.5 of the camera white 0.6: unchanged.
    [InlineData(1500, 1200, 1014, 1.0, 1500, 1200, 1014)]
    // Brightness 1867.25 / 4095 = 0.76 of the camera white: share 0.4999, target 0.6 (2457):
    // 2400 + 0.4999 * 57 = 2428.49, 1800 + 0.4999 * 657 = 2128.43, 1469 + 0.4999 * 988 = 1962.89.
    [InlineData(2400, 1800, 1469, 1.0, 2428, 2128, 1963)]
    // Brightness 2457 / 4095 = 0.6, the camera white: share 1, every layer at the brightness.
    [InlineData(2700, 2400, 2328, 1.0, 2457, 2457, 2457)]
    // Above the camera white: share 1, target the brightness 2800.
    [InlineData(3200, 2700, 2600, 1.0, 2800, 2800, 2800)]
    // ISO scaling 2, camera white 0.3: brightness 1229 / 4095 = 1.0004 of it: at the brightness.
    [InlineData(1500, 1200, 1016, 2.0, 1229, 1229, 1229)]
    // ISO scaling 2: brightness 921.25 / 4095 = 0.7499 of 0.3: share 0.4747, target 0.3 (1228.5):
    // 1100 + 0.4747 * 128.5 = 1161.01, 900 + 0.4747 * 328.5 = 1055.95, 785 + 0.4747 * 443.5 = 995.55.
    [InlineData(1100, 900, 785, 2.0, 1161, 1056, 996)]
    // ISO scaling 2: brightness 0.5 of 0.3: unchanged.
    [InlineData(750, 600, 507, 2.0, 750, 600, 507)]
    public void TC_U_21_ColouredImages_MoveByTheShareOfTheirBrightnessTowardsTheTarget(int first, int second, int third, double iso,
        int expectedFirst, int expectedSecond, int expectedThird)
    {
        var image = Uniform(7, 5, first, second, third);
        var colour = ShotColour(iso);
        double[] byHand = Highlights(image, PlainLevels, colour, Whole(image), null);

        HighlightDesaturationStep.Apply(image, PlainLevels, colour, Whole(image), null, Context);

        AssertUniform(image, expectedFirst, expectedSecond, expectedThird);
        // The hand calculation of the SRS gives the same values.
        for (int k = 0; k < 3; k++)
            if (!double.IsNaN(byHand[k]))
                Assert.True(Math.Abs(byHand[k] * 4095 - image.Data[k]) <= 0.5 + Margin, $"Layer {k}: by hand {byHand[k] * 4095:R}.");
    }

    [Fact]
    public void TC_U_21_ResultAboveTheWhiteLevel_IsLimitedToTheWhiteLevelOfItsLayer()
    {
        // Gain 0.5 of the third layer: brightness (0.25 + 0.5) * 3000 / 4095 + 0.25 * 1500 / 4095 = 0.641 > 0.6;
        // the third layer at the brightness would be 0.641 * 4095 / 0.5 = 5250 > 4095.
        var image = Uniform(6, 4, 3000, 3000, 3000);
        var colour = ShotColour(1.0, [1.0, 1.0, 0.5]);

        HighlightDesaturationStep.Apply(image, PlainLevels, colour, Whole(image), null, Context);

        AssertUniform(image, 2625, 2625, 4095);
    }

    [Fact]
    public void TC_U_21_OnlyTheActiveAreaChanges()
    {
        var image = Uniform(10, 8, 3200, 2700, 2600);
        var area = new PixelRectangle(2, 1, 9, 6);

        HighlightDesaturationStep.Apply(image, PlainLevels, ShotColour(), area, null, Context);

        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                bool inside = x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom;
                int[] expected = inside ? [2800, 2800, 2800] : [3200, 2700, 2600];
                for (int k = 0; k < 3; k++) Assert.Equal(expected[k], image.Data[(y * image.Width + x) * 3 + k]);
            }
    }

    [Fact]
    public void TC_U_22_Highlights_WithStronglyDifferentGainsAndBorderCorrection_StoreWholeNumbersThatGiveTheHandValues()
    {
        var levels = new BlackAndWhiteLevel([100, 120, 90], [4095, 4095, 4000]);
        var colour = ShotColour(1.5, [2.2, 1.0, 0.45]);
        var tables = Tables([1.8, 1.6, 1.4, 1.2], [1.0, 1.05, 1.1, 1.0], [0.6, 0.7, 0.8, 0.9]);
        var image = new RawImage(23, 15);
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                // From below the start of the desaturation (left) to above the camera white (right).
                image.Data[(y * image.Width + x) * 3] = (ushort)(400 + 60 * x + 7 * y);
                image.Data[(y * image.Width + x) * 3 + 1] = (ushort)(900 + 120 * x);
                image.Data[(y * image.Width + x) * 3 + 2] = (ushort)(1200 + 120 * x + 5 * y);
            }
        var area = new PixelRectangle(1, 1, 22, 14);
        var before = (ushort[])image.Data.Clone();

        double[] expected = Highlights(image, levels, colour, area, tables);
        HighlightDesaturationStep.Apply(image, levels, colour, area, tables, Context);

        int changed = 0, unchanged = 0, limited = 0;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                for (int k = 0; k < 3; k++)
                {
                    int index = (y * image.Width + x) * 3 + k;
                    bool inside = x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom;
                    double value = inside ? expected[((y - area.Top) * area.Width + x - area.Left) * 3 + k] : double.NaN;
                    if (double.IsNaN(value))
                    {
                        Assert.Equal(before[index], image.Data[index]);
                        unchanged++;
                        continue;
                    }
                    changed++;
                    int stored = image.Data[index];
                    Assert.True(stored <= levels.WhiteLevel[k], $"Pixel ({x},{y}) layer {k} above the white level.");
                    if (Stored(value, levels, colour, tables, k, x, y, image) >= levels.WhiteLevel[k] + 0.5)
                    {
                        Assert.Equal(levels.WhiteLevel[k], stored);
                        limited++;
                        continue;
                    }
                    // Multiplied by gain and border correction again: the hand value within half a step.
                    double corrected = Corrected(stored, levels, colour, tables, k, x, y, image);
                    Assert.True(Math.Abs(corrected - value) <= Step(levels, colour, tables, k, x, y, image) / 2 + Margin,
                        $"Pixel ({x},{y}) layer {k}: {corrected:R}, by hand {value:R}.");
                }
        Assert.True(changed > 0 && unchanged > 0 && limited > 0, $"changed {changed}, unchanged {unchanged}, limited {limited}.");
    }

    [Fact]
    public void WithoutBorderCorrection_TheStepRunsAsWithACorrectionOf1()
    {
        var image = Uniform(9, 6, 2400, 1800, 1469);
        var withOnes = Uniform(9, 6, 2400, 1800, 1469);
        var ones = Tables([1, 1, 1, 1], [1, 1, 1, 1], [1, 1, 1, 1]);

        HighlightDesaturationStep.Apply(image, PlainLevels, ShotColour(), Whole(image), null, Context);
        HighlightDesaturationStep.Apply(withOnes, PlainLevels, ShotColour(), Whole(withOnes), ones, Context);

        Assert.Equal(withOnes.Data, image.Data);
        AssertUniform(image, 2428, 2128, 1963);
    }

    [Fact]
    public void ActiveAreaOutsideTheImage_IsRejected()
    {
        var image = Uniform(8, 8, 2400, 1800, 1469);

        Assert.Throws<ArgumentException>(() => HighlightDesaturationStep.Apply(
            image, PlainLevels, ShotColour(), new PixelRectangle(0, 0, 8, 9), null, Context));
    }

    [Fact]
    public void Cancelled_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var image = Uniform(8, 8, 2400, 1800, 1469);

        Assert.ThrowsAny<OperationCanceledException>(() => HighlightDesaturationStep.Apply(
            image, PlainLevels, ShotColour(), Whole(image), null, new StepContext(cancellation.Token)));
    }
}
