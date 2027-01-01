using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.App.Services;

/// <summary>
/// Decodes the camera image for the preview (SRS-UI-026) and for the large
/// preview (SRS-UI-037): upright according to the rotation in the file header
/// and in sRGB.
/// </summary>
public static class PreviewDecoder
{
    /// <summary>
    /// The largest width of the preview in the main window before it is turned, a quarter
    /// of the camera image. The preview is at most 210 device-independent
    /// pixels wide; that leaves enough for a display scaling of 500 %.
    /// </summary>
    public const int MaxWidth = 1176;

    /// <summary>The decoding exponent of Adobe RGB (1998).</summary>
    private const double AdobeRgbGamma = 563.0 / 256;

    /// <summary>Number of steps of the table from linear values to sRGB.</summary>
    private const int LinearSteps = 1 << 14;

    /// <summary>
    /// Linear Adobe RGB (1998) to linear sRGB. Both have the white point D65
    /// and the same red-blue plane, therefore most coefficients are 0 or 1.
    /// </summary>
    private const double RedFromRed = 1.39836, RedFromGreen = -0.39836, BlueFromGreen = -0.04293, BlueFromBlue = 1.04293;

    private static readonly Lazy<double[]> AdobeRgbToLinear = new(() =>
        [.. Enumerable.Range(0, 256).Select(value => Math.Pow(value / 255.0, AdobeRgbGamma))]);

    private static readonly Lazy<byte[]> LinearToSrgb = new(() =>
        [.. Enumerable.Range(0, LinearSteps + 1).Select(step => EncodeSrgb((double)step / LinearSteps))]);

    /// <summary>Decodes a camera image.</summary>
    /// <param name="cameraImage">The camera image.</param>
    /// <param name="maxWidth">The largest width before the image is turned; a smaller image keeps its size.</param>
    /// <returns>A frozen image that every thread can use.</returns>
    /// <exception cref="Exception">The JPEG data cannot be decoded; the kind of the exception depends on the damage.</exception>
    public static BitmapSource Decode(CameraImage cameraImage, int maxWidth = MaxWidth)
    {
        ArgumentNullException.ThrowIfNull(cameraImage);

        BitmapSource image = new FormatConvertedBitmap(DecodeJpeg(cameraImage.Jpeg, maxWidth), PixelFormats.Bgr24, null, 0);
        if (cameraImage.Rotation is 90 or 180 or 270)
        {
            // Clockwise, as Orientation in the DNG (SRS-DNG-010).
            image = new TransformedBitmap(image, new RotateTransform(cameraImage.Rotation));
        }

        // The pixels are copied, so that all the work is done here and not
        // when the window draws the image.
        int width = image.PixelWidth, height = image.PixelHeight, stride = (width * 3 + 3) / 4 * 4;
        var pixels = new byte[stride * height];
        image.CopyPixels(pixels, stride, 0);
        if (cameraImage.IsAdobeRgb)
        {
            ConvertAdobeRgbToSrgb(pixels, width, height, stride);
        }

        BitmapSource result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, pixels, stride);
        result.Freeze();
        return result;
    }

    private static BitmapSource DecodeJpeg(byte[] jpeg, int maxWidth)
    {
        // The decoder of Windows reduces a JPEG image to a quarter while it
        // decodes, which is much faster. A smaller image keeps its size.
        var header = BitmapDecoder.Create(new MemoryStream(jpeg), BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None);
        int width = header.Frames[0].PixelWidth;

        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        image.DecodePixelWidth = Math.Min(width, maxWidth);
        image.StreamSource = new MemoryStream(jpeg);
        image.EndInit();
        return image;
    }

    private static void ConvertAdobeRgbToSrgb(byte[] pixels, int width, int height, int stride)
    {
        double[] linear = AdobeRgbToLinear.Value;
        byte[] encoded = LinearToSrgb.Value;
        for (int y = 0; y < height; y++)
        {
            for (int i = y * stride, end = i + width * 3; i < end; i += 3)
            {
                // The order of the bytes is blue, green, red. Green does not change in linear light.
                double blue = linear[pixels[i]], green = linear[pixels[i + 1]], red = linear[pixels[i + 2]];
                pixels[i] = Encode(encoded, BlueFromGreen * green + BlueFromBlue * blue);
                pixels[i + 1] = Encode(encoded, green);
                pixels[i + 2] = Encode(encoded, RedFromRed * red + RedFromGreen * green);
            }
        }
    }

    private static byte Encode(byte[] encoded, double value) =>
        encoded[(int)(Math.Clamp(value, 0, 1) * LinearSteps + 0.5)];

    private static byte EncodeSrgb(double value) =>
        (byte)Math.Round(255 * (value <= 0.0031308 ? 12.92 * value : 1.055 * Math.Pow(value, 1 / 2.4) - 0.055));
}
