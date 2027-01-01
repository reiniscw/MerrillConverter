using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Colour;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>
/// Synthetic data for the tests of the colour noise reduction and of the
/// other image sizes: images, levels, colour values and camera data whose
/// areas are given in positions of the image times a scale.
/// </summary>
internal static class NoiseReductionTestData
{
    public static readonly double[] Black = [200, 210, 190];
    public static readonly int[] White = [4095, 4095, 4095];
    public static readonly double[] Gains = [1.6, 1.0, 1.3];
    public static readonly double[] Deviation = [3, 3.5, 1];

    /// <summary>Value of the light-shielded areas of <see cref="Image"/>.</summary>
    public static readonly ushort[] DarkValue = [200, 210, 190];

    public static BlackAndWhiteLevel Levels => new(Black, White);

    /// <summary>Colour values with <see cref="Gains"/> and the given ISO scaling.</summary>
    public static ColorValues Values(double isoScaling = 1) =>
        new(Gains, Gains, ColorValuesStepTests.SrgbToXyz, isoScaling);

    /// <summary>The active area of an image of <paramref name="width"/> x <paramref name="height"/> pixels: 3 pixels inside each edge.</summary>
    public static PixelRectangle ActiveArea(int width, int height) => new(3, 3, width - 3, height - 3);

    /// <summary>
    /// An image whose layer values in the active area of
    /// <see cref="ActiveArea"/> are given by <paramref name="active"/>
    /// (column and row inside the active area, layer); the rows 0 and 1 and
    /// the last two rows between the columns 3 and width-4, and the columns 0
    /// and 1, hold <see cref="DarkValue"/>; all other pixels hold 1000 + layer.
    /// </summary>
    public static RawImage Image(int width, int height, Func<int, int, int, double> active)
    {
        var image = new RawImage(width, height);
        var area = ActiveArea(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                for (int k = 0; k < 3; k++)
                {
                    bool dark = x <= 1 || (x >= 3 && x <= width - 4 && (y <= 1 || y >= height - 2));
                    double value = x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom
                        ? active(x - area.Left, y - area.Top, k)
                        : dark ? DarkValue[k] : 1000 + k;
                    image.Data[(y * width + x) * 3 + k] = (ushort)Math.Clamp(Math.Round(value), 0, 65535);
                }
        return image;
    }

    /// <summary>
    /// Camera data for an image of <paramref name="width"/> x
    /// <paramref name="height"/> pixels taken from a sensor
    /// <paramref name="scale"/> times as large: the areas of
    /// <see cref="Image"/> and <see cref="ActiveArea"/> in coordinates of the
    /// sensor, <c>ImageDepth</c> 12, and the colour data of
    /// <see cref="ColorValuesStepTests.Data"/> with the given ISO value.
    /// </summary>
    public static CameraData CameraData(int width, int height, int scale = 1, double captureIso = 400)
    {
        var colour = ColorValuesStepTests.Data(captureIso: captureIso);
        var matrices = new Dictionary<string, CameraDataMatrix>(colour.Matrices);
        void Area(string name, long left, long top, long right, long bottom) =>
            matrices[name] = CameraDataMatrix.FromIntegers([4], [left * scale, top * scale, right * scale + scale - 1, bottom * scale + scale - 1]);

        Area("KeepImageArea", 0, 0, width - 1, height - 1);
        Area("ActiveImageArea", 3, 3, width - 4, height - 4);
        Area("DarkShieldTop", 3, 0, width - 4, 1);
        Area("DarkShieldBottom", 3, height - 2, width - 4, height - 1);
        // The column range holds the left and the right range: columns 0-1 and width-2 to width-1.
        matrices["DarkShieldColRange"] = CameraDataMatrix.FromIntegers([4],
            [0, 2L * scale - 1, (width - 2L) * scale, width * (long)scale - 1]);
        matrices["ImageDepth"] = CameraDataMatrix.FromIntegers([], [12]);
        return new CameraData { PropertyLists = colour.PropertyLists, Matrices = matrices, Texts = colour.Texts };
    }

    /// <summary>The white-balanced, normalised value of layer <paramref name="k"/> of a pixel.</summary>
    public static double Balanced(RawImage image, BlackAndWhiteLevel levels, int x, int y, int k) =>
        (image.Data[(y * image.Width + x) * 3 + k] - levels.BlackLevel[k]) / (levels.WhiteLevel[k] - levels.BlackLevel[k]) * Gains[k];

    /// <summary>
    /// The largest difference that the storage with steps four times as fine
    /// allows in the mean of the three white-balanced values: half a fine
    /// step per layer, plus a margin for the arithmetic in single precision.
    /// </summary>
    public static double MeanTolerance(BlackAndWhiteLevel levels)
    {
        double tolerance = 0;
        for (int k = 0; k < 3; k++) tolerance += 0.5 / ColorNoiseReductionStep.OutputScale / (levels.WhiteLevel[k] - levels.BlackLevel[k]) * Gains[k];
        return tolerance / 3 + 1e-6;
    }
}
