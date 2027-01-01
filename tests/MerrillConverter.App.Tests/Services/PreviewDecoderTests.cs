using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Services;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.App.Tests.Services;

/// <summary>TC-U-101: the preview is upright, reduced and in sRGB (SRS-UI-026).</summary>
public class PreviewDecoderTests
{
    private static readonly Color Red = Color.FromRgb(200, 30, 30), Green = Color.FromRgb(30, 180, 30),
        Blue = Color.FromRgb(30, 30, 200), Grey = Color.FromRgb(128, 128, 128);

    /// <summary>
    /// The corners of the stored image: red upper left, green upper right,
    /// blue lower left, grey lower right. Turned clockwise by 90 degrees, the
    /// upper left corner becomes the upper right one.
    /// </summary>
    [Theory]
    [InlineData(0, 48, 32, "RGBW")]
    [InlineData(90, 32, 48, "BRWG")]
    [InlineData(180, 48, 32, "WBGR")]
    [InlineData(270, 32, 48, "GWRB")]
    [InlineData(45, 48, 32, "RGBW")]
    public void TC_U_101_Rotation_TurnsThePreviewUpright(uint rotation, int width, int height, string corners)
    {
        byte[] jpeg = Jpeg(48, 32, (x, y) => (x < 24, y < 16) switch
        {
            (true, true) => Red,
            (false, true) => Green,
            (true, false) => Blue,
            _ => Grey,
        });

        BitmapSource preview = PreviewDecoder.Decode(new CameraImage(jpeg, rotation, false));

        Assert.True(preview.IsFrozen);
        Assert.Equal((width, height), (preview.PixelWidth, preview.PixelHeight));
        Color[] found = [Pixel(preview, 4, 4), Pixel(preview, width - 5, 4), Pixel(preview, 4, height - 5), Pixel(preview, width - 5, height - 5)];
        for (int i = 0; i < 4; i++)
        {
            AssertColor(corners[i] switch { 'R' => Red, 'G' => Green, 'B' => Blue, _ => Grey }, found[i], 4);
        }
    }

    /// <summary>
    /// The sRGB values calculated by hand: decoded with the exponent 563/256,
    /// converted with the matrix from linear Adobe RGB (1998) to linear sRGB,
    /// limited to 0 to 1 and encoded with the curve of sRGB.
    /// </summary>
    [Theory]
    [InlineData(128, 128, 128, 129, 129, 129)]
    [InlineData(100, 150, 200, 66, 151, 203)]
    [InlineData(180, 120, 90, 199, 121, 88)]
    [InlineData(50, 200, 60, 0, 201, 37)]
    public void TC_U_101_AdobeRgb_IsConvertedToSrgb(byte red, byte green, byte blue, byte expectedRed, byte expectedGreen, byte expectedBlue)
    {
        byte[] jpeg = Jpeg(16, 16, (_, _) => Color.FromRgb(red, green, blue));

        AssertColor(Color.FromRgb(red, green, blue), Pixel(PreviewDecoder.Decode(new CameraImage(jpeg, 0, false)), 8, 8), 2);
        AssertColor(Color.FromRgb(expectedRed, expectedGreen, expectedBlue), Pixel(PreviewDecoder.Decode(new CameraImage(jpeg, 0, true)), 8, 8), 2);
    }

    [Fact]
    public void LargeImage_IsReduced_WithItsProportions()
    {
        BitmapSource preview = PreviewDecoder.Decode(new CameraImage(Jpeg(2352, 1568, (_, _) => Grey), 90, false));

        Assert.Equal((784, 1176), (preview.PixelWidth, preview.PixelHeight));
    }

    // TC-U-109: the large preview keeps all pixels, upright and in sRGB.
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(90, false)]
    [InlineData(90, true)]
    [InlineData(180, false)]
    [InlineData(180, true)]
    [InlineData(270, false)]
    [InlineData(270, true)]
    public void TC_U_109_LargePreview_KeepsAllPixels(uint rotation, bool isAdobeRgb)
    {
        // The top left corner is black, so that the rotation can be seen.
        byte[] jpeg = Jpeg(2352, 1568, (x, y) => x < 400 && y < 400 ? Colors.Black : Color.FromRgb(100, 150, 200));

        BitmapSource preview = PreviewDecoder.Decode(new CameraImage(jpeg, rotation, isAdobeRgb), int.MaxValue);

        (int width, int height) = rotation is 90 or 270 ? (1568, 2352) : (2352, 1568);
        Assert.Equal((width, height), (preview.PixelWidth, preview.PixelHeight));
        Color expected = isAdobeRgb ? Color.FromRgb(66, 151, 203) : Color.FromRgb(100, 150, 200);
        AssertColor(expected, Pixel(preview, width / 2, height / 2), 2);
        int blackCorner = (int)rotation / 90;
        (int X, int Y)[] corners = [(100, 100), (width - 100, 100), (width - 100, height - 100), (100, height - 100)];
        for (int i = 0; i < corners.Length; i++)
        {
            AssertColor(i == blackCorner ? Colors.Black : expected, Pixel(preview, corners[i].X, corners[i].Y), 2);
        }
    }

    // The reader of the application reports whatever cannot be read or
    // decoded as missing, and does not hide a cancellation (SRS-UI-031).
    [Fact]
    public void TC_U_101_PictureReader_ReturnsNullForFilesThatCannotBeRead()
    {
        using var folder = new TemporaryFolder();
        string notX3f = Path.Combine(folder.Path, "text.x3f"), missing = Path.Combine(folder.Path, "missing.x3f");
        File.WriteAllText(notX3f, "This is not an X3F file.");
        var reader = new PictureReader();

        foreach (string path in new[] { notX3f, missing })
        {
            Assert.Null(reader.ReadPreview(path, TestContext.Current.CancellationToken));
            Assert.Null(reader.ReadLargePreview(path, TestContext.Current.CancellationToken));
            Assert.Null(reader.ComputeHistogram(path, TestContext.Current.CancellationToken));
        }

        Assert.Throws<OperationCanceledException>(() => reader.ReadPreview(notX3f, new CancellationToken(canceled: true)));
    }

    [Fact]
    public void DamagedJpegData_CauseAnException()
    {
        byte[] jpeg = [0xff, 0xd8, 1, 2, 3, 0xff, 0xd9];

        Assert.ThrowsAny<Exception>(() => PreviewDecoder.Decode(new CameraImage(jpeg, 0, false)));
    }

    private static byte[] Jpeg(int width, int height, Func<int, int, Color> color)
    {
        var pixels = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color c = color(x, y);
                int i = (y * width + x) * 3;
                (pixels[i], pixels[i + 1], pixels[i + 2]) = (c.B, c.G, c.R);
            }
        }

        var encoder = new JpegBitmapEncoder { QualityLevel = 100 };
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, pixels, width * 3)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static Color Pixel(BitmapSource image, int x, int y)
    {
        Assert.Equal(PixelFormats.Bgr24, image.Format);
        var pixel = new byte[3];
        image.CopyPixels(new System.Windows.Int32Rect(x, y, 1, 1), pixel, 3, 0);
        return Color.FromRgb(pixel[2], pixel[1], pixel[0]);
    }

    private static void AssertColor(Color expected, Color actual, int tolerance) => Assert.True(
        Math.Abs(expected.R - actual.R) <= tolerance && Math.Abs(expected.G - actual.G) <= tolerance && Math.Abs(expected.B - actual.B) <= tolerance,
        $"Expected {expected}, found {actual}.");
}
