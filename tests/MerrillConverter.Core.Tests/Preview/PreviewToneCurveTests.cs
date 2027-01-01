using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Preview;
using Xunit;

namespace MerrillConverter.Core.Tests.Preview;

/// <summary>Tone curve and sRGB encoding of the preview images (WP-2.7; SRS-PRV-007, SRS-PRV-009).</summary>
public class PreviewToneCurveTests
{
    [Fact]
    public void TC_U_53_AtItsPoints_GivesThePointValues()
    {
        foreach (var point in ToneCurve.Points)
            Assert.Equal((double)point.Output, PreviewToneCurve.Evaluate(point.Input));
    }

    [Fact]
    public void TC_U_53_HalfwayBetweenTwoPoints_GivesTheMeanOfTheirValues()
    {
        var points = ToneCurve.Points;
        for (int i = 1; i < points.Count; i++)
        {
            double input = ((double)points[i - 1].Input + points[i].Input) / 2;
            double expected = ((double)points[i - 1].Output + points[i].Output) / 2;
            Assert.Equal(expected, PreviewToneCurve.Evaluate(input), 12);
        }
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1e-9)]
    [InlineData(-0.5)]
    [InlineData(double.NegativeInfinity)]
    public void TC_U_53_AtOrBelow0_Gives0(double input)
    {
        Assert.Equal(0.0, PreviewToneCurve.Evaluate(input));
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.000001)]
    [InlineData(2.5)]
    [InlineData(double.PositiveInfinity)]
    public void TC_U_53_AtOrAbove1_Gives1(double input)
    {
        Assert.Equal(1.0, PreviewToneCurve.Evaluate(input));
    }

    [Fact]
    public void EncodeSrgb_GivesTheValuesOfTheSrgbCurve()
    {
        Assert.Equal(0, PreviewToneCurve.EncodeSrgb(-0.1));
        Assert.Equal(0, PreviewToneCurve.EncodeSrgb(0));
        Assert.Equal(255, PreviewToneCurve.EncodeSrgb(1));
        Assert.Equal(255, PreviewToneCurve.EncodeSrgb(7));

        // Linear part: 0.003 * 12.92 * 255 = 9.88 -> 10.
        Assert.Equal(10, PreviewToneCurve.EncodeSrgb(0.003));

        // 0.18: 1.055 * 0.18^(1/2.4) - 0.055 = 0.46135 -> 117.64 -> 118.
        Assert.Equal(118, PreviewToneCurve.EncodeSrgb(0.18));

        // 0.5: 0.73536 -> 187.52 -> 188.
        Assert.Equal(188, PreviewToneCurve.EncodeSrgb(0.5));
    }

    /// <summary>The hue of the HSV model in degrees.</summary>
    private static double Hue(double r, double g, double b)
    {
        double largest = Math.Max(r, Math.Max(g, b)), chroma = largest - Math.Min(r, Math.Min(g, b));
        double sector = largest == r ? (g - b) / chroma : largest == g ? 2 + (b - r) / chroma : 4 + (r - g) / chroma;
        return 60 * (sector < 0 ? sector + 6 : sector);
    }

    [Fact]
    public void TC_U_115_Apply_KeepsTheHueAndGivesTheCurveAtTheLargestAndTheSmallestValue()
    {
        var random = new Random(9);
        for (int i = 0; i < 20_000; i++)
        {
            double r = random.NextDouble(), g = random.NextDouble(), b = random.NextDouble();
            double red = r, green = g, blue = b;

            PreviewToneCurve.Apply(ref red, ref green, ref blue);

            Assert.Equal(PreviewToneCurve.Evaluate(Math.Max(r, Math.Max(g, b))), Math.Max(red, Math.Max(green, blue)), 1e-12);
            Assert.Equal(PreviewToneCurve.Evaluate(Math.Min(r, Math.Min(g, b))), Math.Min(red, Math.Min(green, blue)), 1e-12);
            Assert.Equal(Hue(r, g, b), Hue(red, green, blue), 1e-6);
        }
    }

    [Theory]
    [InlineData(0.0, 0.0, 0.0)]
    [InlineData(0.3, 0.3, 0.3)]
    [InlineData(1.0, 1.0, 1.0)]
    [InlineData(0.6, 0.2, 0.2)]     // two equal values stay equal
    [InlineData(0.6, 0.6, 0.2)]
    [InlineData(-0.1, 0.4, 0.4)]    // below 0 counts as 0
    [InlineData(1.7, 1.2, 1.0)]     // above 1 counts as 1
    public void TC_U_115_Apply_ValuesThatAreTheLargestOrTheSmallest_GoThroughTheCurve(double red, double green, double blue)
    {
        double[] expected = [PreviewToneCurve.Evaluate(red), PreviewToneCurve.Evaluate(green), PreviewToneCurve.Evaluate(blue)];

        PreviewToneCurve.Apply(ref red, ref green, ref blue);

        Assert.Equal(expected[0], red, 1e-12);
        Assert.Equal(expected[1], green, 1e-12);
        Assert.Equal(expected[2], blue, 1e-12);
    }
}
