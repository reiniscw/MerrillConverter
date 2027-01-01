using MerrillConverter.Core.Conversion;
using Xunit;

namespace MerrillConverter.Core.Tests.Conversion;

/// <summary>The switches of the image processing (WP-2.1; SRS-UI-006, SRS-UI-007).</summary>
public class ConversionOptionsTests
{
    [Fact]
    public void NewOptions_HaveTheValuesOfAFreshInstallation()
    {
        var options = new ConversionOptions();

        Assert.True(options.ColorNoiseReduction);
        Assert.True(options.DarkToneDesaturation);
        Assert.False(options.HighlightDesaturation);
        Assert.True(options.AdditionalBorderCorrection);
        Assert.False(options.ColorModeMatrix);
        Assert.True(options.LuminanceNoiseReduction);
        Assert.True(options.BlueToneAdjustment);
    }

    [Fact]
    public void With_ChangesOnlyTheSwitchNamed()
    {
        var options = new ConversionOptions() with { HighlightDesaturation = true };

        Assert.Equal(new ConversionOptions { HighlightDesaturation = true }, options);
        Assert.NotEqual(new ConversionOptions(), options);
    }
}
