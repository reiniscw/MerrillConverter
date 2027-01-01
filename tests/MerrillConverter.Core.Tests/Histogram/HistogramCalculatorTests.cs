using MerrillConverter.Core.Histogram;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Histogram;

/// <summary>TC-U-100: the histogram of the raw data (WP-11.2, SRS-HIS-001 to SRS-HIS-005).</summary>
public class HistogramCalculatorTests
{
    // An image of 40 x 30 pixels: rows 0 and 1 are light-shielded, the active area is 30 x 20 pixels at (5, 5).
    private const int Width = 40, Height = 30, Left = 5, Top = 5, ActiveWidth = 30, ActiveHeight = 20;
    private const int Pixels = ActiveWidth * ActiveHeight;
    private const int Black = 100, White = 65535;

    private static readonly double[] Identity = [1, 0, 0, 0, 1, 0, 0, 0, 1];

    /// <summary>
    /// The content of a file whose white balance gains are 1; the active area
    /// holds the layer values of <paramref name="pixel"/> (column and row in
    /// the active area), everything around it the value 40000.
    /// </summary>
    private static X3fContent Content(Func<int, int, (int, int, int)> pixel, double[]? matrix = null, double? captureIso = 100,
        bool gains = true, params (string Name, long[] Values)[] lists)
    {
        var image = new RawImage(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int column = x - Left, row = y - Top, i = (y * Width + x) * 3;
                var (first, second, third) = y < 2 ? (Black, Black, Black)
                    : column >= 0 && column < ActiveWidth && row >= 0 && row < ActiveHeight ? pixel(column, row)
                    : (40000, 40000, 40000);
                (image.Data[i], image.Data[i + 1], image.Data[i + 2]) = (checked((ushort)first), checked((ushort)second), checked((ushort)third));
            }

        var matrices = new Dictionary<string, CameraDataMatrix>
        {
            ["KeepImageArea"] = CameraDataMatrix.FromIntegers([4], [0, 0, Width - 1, Height - 1]),
            ["ActiveImageArea"] = CameraDataMatrix.FromIntegers([4], [Left, Top, Left + ActiveWidth - 1, Top + ActiveHeight - 1]),
            ["DarkShieldTop"] = CameraDataMatrix.FromIntegers([4], [0, 0, Width - 1, 1]),
            ["ImageDepth"] = CameraDataMatrix.FromIntegers([], [16]),
            ["Matrix"] = CameraDataMatrix.FromFloats([3, 3], matrix ?? Identity),
            // Has no influence: the histogram leaves the matrix of the colour mode out.
            ["Mode"] = CameraDataMatrix.FromFloats([3, 3], [0, 1, 0, 1, 0, 0, 0, 0, 3]),
            ["SensorISO"] = CameraDataMatrix.FromFloats([], [100]),
        };
        if (gains) matrices["Gains"] = CameraDataMatrix.FromFloats([3], [1, 1, 1]);
        if (captureIso is { } iso) matrices["CaptureISO"] = CameraDataMatrix.FromFloats([], [iso]);
        foreach (var (name, values) in lists) matrices[name] = CameraDataMatrix.FromIntegers([values.Length], values);

        var cameraData = new CameraData
        {
            PropertyLists = new Dictionary<string, PropertyList>
            {
                ["WhiteBalanceGains"] = new([new("Auto", "Gains"), new("Overcast", "Gains")]),
                ["WhiteBalanceColorCorrections"] = new([new("Auto", "Matrix")]),
                ["ColorModeCompensations"] = new([new("Vivid", "Mode")]),
            },
            Matrices = matrices,
        };
        return new X3fContent(new X3fHeader(3, 0, 0, "Auto", "Vivid"), PropertyList.Empty, cameraData, image);
    }

    private static RawHistogram Compute(X3fContent content) => HistogramCalculator.Compute(content, TestContext.Current.CancellationToken);

    /// <summary>The layer value of a white-balanced value given in multiples of the camera white, at ISO scaling 1.</summary>
    private static int Layer(double value) => Black + (int)Math.Round(value * 0.6 * (White - Black));

    /// <summary>The middle of a class in multiples of the camera white.</summary>
    private static double Middle(int number) => Math.Pow(2, (number + 0.5) / 10 - 8);

    private static void AssertOnlyClass(int number, long pixels, IReadOnlyList<long> curve) =>
        Assert.Equal(Enumerable.Range(0, 110).Select(i => i == number ? pixels : 0), curve);

    private static void AssertGrey(int number, RawHistogram histogram)
    {
        foreach (var curve in new[] { histogram.Brightness, histogram.Red, histogram.Green, histogram.Blue })
            AssertOnlyClass(number, Pixels, curve);
    }

    [Theory]
    [InlineData(5)]     // near the dark end
    [InlineData(40)]
    [InlineData(79)]    // just below the camera white
    [InlineData(80)]    // just above the camera white
    public void TC_U_100_Grey_LiesInItsClassInAllFourCurves(int number)
    {
        int value = Layer(Middle(number));

        RawHistogram histogram = Compute(Content((_, _) => (value, value, value)));

        AssertGrey(number, histogram);
        Assert.Equal(0, histogram.SaturatedShare);
    }

    [Theory]
    [InlineData(108)]   // near the bright end: only reached with an ISO scaling
    [InlineData(80)]
    public void TC_U_100_GreyWithIsoScaling8_LiesThreeStopsHigher(int number)
    {
        int value = Layer(Middle(number) / 8);

        AssertGrey(number, Compute(Content((_, _) => (value, value, value), captureIso: 800)));
    }

    [Fact]
    public void TC_U_100_OneColour_LiesInTheClassesCalculatedByHand()
    {
        // Red 0.25, green 0.5, blue 1.1 times the camera white; brightness
        // 0.2126 * 0.25 + 0.7152 * 0.5 + 0.0722 * 1.1 = 0.49017.
        // Classes: log2 = -2, -1, 0.1375, -1.0287, plus 8, times 10; red and
        // green are raised a little so that they lie inside the classes 60 and 70.
        var histogram = Compute(Content((_, _) => (Layer(0.255), Layer(0.51), Layer(1.1))));

        AssertOnlyClass(60, Pixels, histogram.Red);
        AssertOnlyClass(70, Pixels, histogram.Green);
        AssertOnlyClass(81, Pixels, histogram.Blue);
        // 0.2126 * 0.255 + 0.7152 * 0.51 + 0.0722 * 1.1 = 0.49838: log2 = -1.0047, class 69.
        AssertOnlyClass(69, Pixels, histogram.Brightness);
    }

    [Theory]
    [InlineData(100.0, 0)]
    [InlineData(400.0, 20)]
    public void TC_U_100_ColourMatrixWhoseRowsAddUpTo1_IsApplied(double iso, int higherClasses)
    {
        // Layers 0.2, 0.1, 0.4 times the camera white.
        // Red   1.5 * 0.2 - 0.3 * 0.1 - 0.2 * 0.4 = 0.19:  log2 -2.396, class 56.
        // Green -0.2 * 0.2 + 1.4 * 0.1 - 0.2 * 0.4 = 0.02: log2 -5.644, class 23.
        // Blue  0 * 0.2 - 0.4 * 0.1 + 1.4 * 0.4 = 0.52:    log2 -0.943, class 70.
        // Brightness 0.2126 * 0.19 + 0.7152 * 0.02 + 0.0722 * 0.52 = 0.09224: log2 -3.438, class 45.
        double[] matrix = [1.5, -0.3, -0.2, -0.2, 1.4, -0.2, 0, -0.4, 1.4];

        var histogram = Compute(Content((_, _) => (Layer(0.2), Layer(0.1), Layer(0.4)), matrix, iso));

        AssertOnlyClass(56 + higherClasses, Pixels, histogram.Red);
        AssertOnlyClass(23 + higherClasses, Pixels, histogram.Green);
        AssertOnlyClass(70 + higherClasses, Pixels, histogram.Blue);
        AssertOnlyClass(45 + higherClasses, Pixels, histogram.Brightness);
    }

    [Fact]
    public void TC_U_100_ValuesOutsideTheRange_AreNotCounted()
    {
        int grey = Layer(Middle(40));
        // Row 0: darker than 8 stops below the camera white; row 1: below the black level.
        var histogram = Compute(Content((_, y) => y switch
        {
            0 => (Layer(0.0038), Layer(0.0038), Layer(0.0038)),
            1 => (0, 0, 0),
            _ => (grey, grey, grey),
        }));
        AssertOnlyClass(40, Pixels - 2 * ActiveWidth, histogram.Brightness);
        AssertOnlyClass(40, Pixels - 2 * ActiveWidth, histogram.Green);

        // ISO scaling 16: 0.51 becomes 8.16, more than 3 stops above the camera white.
        histogram = Compute(Content((_, _) => (Layer(0.51), Layer(0.51), Layer(0.51)), captureIso: 1600));
        Assert.All(histogram.Brightness.Concat(histogram.Red).Concat(histogram.Green).Concat(histogram.Blue), count => Assert.Equal(0, count));

        // A colour whose red is negative: only red is missing.
        histogram = Compute(Content((_, _) => (Layer(0.1), Layer(0.5), Layer(0.5)), [0.5, 0.3, 0.2, 0, 1, 0, 0, 0, 1]));
        Assert.Equal(Pixels, histogram.Red.Sum());
        histogram = Compute(Content((_, _) => (Layer(0.1), Layer(0.5), Layer(0.5)), [2, -0.5, -0.5, 0, 1, 0, 0, 0, 1]));
        Assert.Equal(0, histogram.Red.Sum());
        Assert.Equal(Pixels, histogram.Green.Sum());
    }

    [Fact]
    public void TC_U_100_SaturatedPixels_AreThoseAtTheWhiteLevelAndTheListedOnesAboveTheLimit()
    {
        int grey = Layer(0.2), high = 62000, low = 50000;   // 0.9 of the range from black to white: 58991.5
        // Row 0: 7 pixels with the second layer at the white level, one of them with two layers.
        // Row 1: 5 listed pixels above the limit of SRS-PRC-010; row 2: 4 listed pixels below it;
        // row 3: 6 pixels just as bright that are not listed.
        long Position(int row) => (Top + row) * Width + Left;
        var content = Content((x, y) => (x, y) switch
        {
            (0, 0) => (White, White, grey),
            ( < 7, 0) => (grey, White, grey),
            ( < 5, 1) => (high, grey, grey),
            ( < 4, 2) => (low, grey, grey),
            ( < 6, 3) => (high, grey, grey),
            _ => (grey, grey, grey),
        }, lists: ("SatMapR", [Position(1), 5, Position(2) - Position(1) - 5, 4]));

        Assert.Equal(12.0 / Pixels, Compute(content).SaturatedShare, 1e-15);
        Assert.Equal(1, Compute(Content((_, _) => (White, White, White))).SaturatedShare);
    }

    [Fact]
    public void TC_U_100_WithoutIsoValue_TheIsoScalingIs1()
    {
        int value = Layer(Middle(60));

        AssertGrey(60, Compute(Content((_, _) => (value, value, value), captureIso: null)));
    }

    [Fact]
    public void TC_U_100_WithoutWhiteBalanceGains_ThereIsNoHistogramButACause()
    {
        var exception = Assert.Throws<ConversionException>(() => Compute(Content((_, _) => (1000, 1000, 1000), gains: false)));

        Assert.Equal(CauseCode.WhiteBalanceGainsMissing, exception.Cause);
    }

    [Fact]
    public void TC_U_100_FileThatCannotBeRead_HasNoHistogramButACause()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".x3f");

        var exception = Assert.Throws<ConversionException>(() => HistogramCalculator.Compute(path, TestContext.Current.CancellationToken));

        Assert.Equal(CauseCode.SourceFileNotReadable, exception.Cause);
    }

    [Fact]
    public void TC_U_100_Cancelled_Ends()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => HistogramCalculator.Compute(Content((_, _) => (1000, 1000, 1000)), cancellation.Token));
    }
}
