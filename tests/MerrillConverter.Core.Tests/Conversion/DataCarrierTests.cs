using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using Xunit;

namespace MerrillConverter.Core.Tests.Conversion;

/// <summary>The data that one step of the conversion hands to a later one (WP-2.1).</summary>
public class DataCarrierTests
{
    private static readonly double[] Three = [1, 2, 3];
    private static readonly double[] Nine = [1, 2, 3, 4, 5, 6, 7, 8, 9];

    [Fact]
    public void PixelRectangle_GivesWidthAndHeight()
    {
        var area = new PixelRectangle(left: 112, top: 64, right: 4816, bottom: 3200);

        Assert.Equal(4704, area.Width);
        Assert.Equal(3136, area.Height);
    }

    [Theory]
    [InlineData(-1, 0, 5, 5)]
    [InlineData(0, -1, 5, 5)]
    [InlineData(5, 0, 5, 5)]
    [InlineData(0, 5, 5, 5)]
    public void PixelRectangle_NegativeOrEmpty_IsRefused(int left, int top, int right, int bottom)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PixelRectangle(left, top, right, bottom));
    }

    [Fact]
    public void BlackAndWhiteLevel_KeepsACopyOfItsValues()
    {
        double[] black = [200.25, 210.5, 190.75];
        int[] white = [4095, 4095, 4095];
        var levels = new BlackAndWhiteLevel(black, white);
        black[0] = 0;
        white[0] = 0;

        Assert.Equal(new[] { 200.25, 210.5, 190.75 }, levels.BlackLevel);
        Assert.Equal(new[] { 4095, 4095, 4095 }, levels.WhiteLevel);
    }

    [Fact]
    public void BlackAndWhiteLevel_NotThreeValues_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => new BlackAndWhiteLevel([1, 2], [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => new BlackAndWhiteLevel([1, 2, 3], [1, 2, 3, 4]));
    }

    [Fact]
    public void ColorValues_WrongNumberOfValues_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => new ColorValues([1, 2], Three, Nine, 1));
        Assert.Throws<ArgumentException>(() => new ColorValues(Three, [1, 2, 3, 4], Nine, 1));
        Assert.Throws<ArgumentException>(() => new ColorValues(Three, Three, Three, 1));
        Assert.Throws<ArgumentException>(() => new ColorValues(Three, Three, Nine, 1, false, Three));
        var values = new ColorValues(Three, Three, Nine, 4);
        Assert.Equal(Nine, values.CameraToXyz);
        Assert.Equal(4, values.IsoScaling);
    }

    [Fact]
    public void ColorProfile_WrongNumberOfValues_IsRefused()
    {
        var variant = new ProfileVariant(Nine, Nine, true, false);
        Assert.Throws<ArgumentException>(() => new ProfileVariant(Three, Nine, true, false));
        Assert.Throws<ArgumentException>(() => new ProfileVariant(Nine, Three, true, false));
        Assert.Throws<ArgumentException>(() => new ColorProfile(Nine, Nine, 0, variant));
        Assert.Throws<ArgumentException>(() => new ColorProfile(Three, Three, 0, variant));
        var profile = new ColorProfile(Three, Nine, 0.5, variant);
        Assert.Empty(profile.Additional);
        Assert.Equal(0.5, profile.BaselineExposure);
    }

    [Fact]
    public void RgbImage_BytesNotMatchingTheSize_AreRefused()
    {
        Assert.Throws<ArgumentException>(() => new RgbImage(2, 2, new byte[11]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RgbImage(0, 2, []));
        Assert.Equal(12, new RgbImage(2, 2, new byte[12]).Pixels.Length);
    }

    [Fact]
    public void JpegImage_EmptyData_AreRefused()
    {
        Assert.Throws<ArgumentException>(() => new JpegImage(2, 2, []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new JpegImage(2, 0, [0xff]));
    }

    [Fact]
    public void ToneCurve_Has50PointsFrom0To1WithRisingInput()
    {
        var points = ToneCurve.Points;

        Assert.Equal(50, points.Count);
        Assert.Equal(new ToneCurvePoint(0, 0), points[0]);
        Assert.Equal(new ToneCurvePoint(1, 1), points[^1]);
        for (int i = 1; i < points.Count; i++)
        {
            Assert.True(points[i].Input > points[i - 1].Input);
            Assert.True(points[i].Output > points[i - 1].Output);
        }
    }
}
