using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MerrillConverter.Core.Jpeg;
using Xunit;

namespace MerrillConverter.App.Tests.Jpeg;

/// <summary>
/// The part of TC-U-54 that decodes the JPEG preview image with the JPEG
/// decoder of Windows; the structure of the stream is checked in the test
/// project of the library.
/// </summary>
public class BaselineJpegWindowsDecoderTests
{
    // Difference that the integer arithmetic of a decoder may add to the loss
    // of the quantisation: one level of Y, Cb and Cr from the approximation of
    // the inverse cosine transform, carried through the conversion to RGB
    // (up to 1 + 1.772), and the rounding of the RGB values.
    private const int DecoderTolerance = 4;

    // Tables K.1 and K.2 of ITU-T T.81, row by row.
    private static readonly int[] AnnexKLuminance =
    [
        16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55,
        14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62,
        18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92,
        49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
    ];

    private static readonly int[] AnnexKChrominance =
    [
        17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99,
        24, 26, 56, 99, 99, 99, 99, 99, 47, 66, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
    ];

    // TC-U-54, part decoding with the JPEG decoder of Windows: the decoded
    // image differs from the input at no pixel by more than the loss that the
    // quantisation with these tables causes there.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(37, 29)]
    [InlineData(64, 48)]
    [InlineData(1176, 784)]
    public void TC_U_54_WindowsDecoder_DecodedImageDiffersByNoMoreThanExpectedLoss(int width, int height)
    {
        byte[] input = CreateImage(width, height);

        byte[] decoded = DecodeWithWindows(BaselineJpegEncoder.Encode(input, width, height), width, height);

        double[] expected = ExpectedDecodedImage(input, width, height);
        for (int i = 0; i < input.Length; i++)
        {
            double loss = Math.Abs(expected[i] - input[i]);
            int difference = Math.Abs(decoded[i] - input[i]);
            Assert.True(
                difference <= loss + DecoderTolerance,
                $"Pixel {i / 3 % width}, {i / 3 / width}, channel {i % 3}: input {input[i]}, decoded {decoded[i]}, expected {expected[i]:F1}.");
        }
    }

    private static byte[] DecodeWithWindows(byte[] jpeg, int width, int height)
    {
        using var stream = new MemoryStream(jpeg);
        var decoder = new JpegBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapFrame frame = Assert.Single(decoder.Frames);
        Assert.Equal(width, frame.PixelWidth);
        Assert.Equal(height, frame.PixelHeight);
        Assert.Equal(24, frame.Format.BitsPerPixel); // three 8-bit channels

        var rgb = new FormatConvertedBitmap(frame, PixelFormats.Rgb24, null, 0);
        var pixels = new byte[width * height * 3];
        rgb.CopyPixels(pixels, width * 3, 0);
        return pixels;
    }

    /// <summary>
    /// The image an exact decoder yields: each 8 x 8 block of Y, Cb and Cr
    /// (JFIF) transformed, quantised with the tables of annex K multiplied by
    /// 0.2, dequantised, transformed back and converted to RGB. Beyond the right
    /// and bottom edge the blocks are filled with the last column and row.
    /// </summary>
    private static double[] ExpectedDecodedImage(byte[] rgb, int width, int height)
    {
        int[][] quantisation =
        [
            AnnexKLuminance.Select(v => (int)Math.Round(v * 0.2)).ToArray(),
            AnnexKChrominance.Select(v => (int)Math.Round(v * 0.2)).ToArray(),
        ];
        var basis = new double[8, 8];
        for (int u = 0; u < 8; u++)
            for (int x = 0; x < 8; x++)
                basis[u, x] = (u == 0 ? 1 / Math.Sqrt(2) : 1) / 2 * Math.Cos((2 * x + 1) * u * Math.PI / 16);

        var result = new double[rgb.Length];
        var block = new double[3, 8, 8];
        var restored = new double[3, 8, 8];
        for (int by = 0; by < height; by += 8)
        {
            for (int bx = 0; bx < width; bx += 8)
            {
                for (int y = 0; y < 8; y++)
                {
                    for (int x = 0; x < 8; x++)
                    {
                        int i = (Math.Min(by + y, height - 1) * width + Math.Min(bx + x, width - 1)) * 3;
                        double r = rgb[i], g = rgb[i + 1], b = rgb[i + 2];
                        block[0, y, x] = 0.299 * r + 0.587 * g + 0.114 * b - 128;
                        block[1, y, x] = -0.168736 * r - 0.331264 * g + 0.5 * b;
                        block[2, y, x] = 0.5 * r - 0.418688 * g - 0.081312 * b;
                    }
                }

                for (int c = 0; c < 3; c++)
                {
                    int[] q = quantisation[c == 0 ? 0 : 1];
                    var dequantised = new double[8, 8];
                    for (int v = 0; v < 8; v++)
                    {
                        for (int u = 0; u < 8; u++)
                        {
                            double sum = 0;
                            for (int y = 0; y < 8; y++)
                                for (int x = 0; x < 8; x++)
                                    sum += basis[v, y] * basis[u, x] * block[c, y, x];
                            dequantised[v, u] = Math.Round(sum / q[v * 8 + u]) * q[v * 8 + u];
                        }
                    }
                    for (int y = 0; y < 8; y++)
                    {
                        for (int x = 0; x < 8; x++)
                        {
                            double sum = 0;
                            for (int v = 0; v < 8; v++)
                                for (int u = 0; u < 8; u++)
                                    sum += basis[v, y] * basis[u, x] * dequantised[v, u];
                            restored[c, y, x] = sum;
                        }
                    }
                }

                for (int y = 0; y < 8 && by + y < height; y++)
                {
                    for (int x = 0; x < 8 && bx + x < width; x++)
                    {
                        // The decoded samples are whole numbers from 0 to 255 (A.3.1).
                        double luma = Sample(restored[0, y, x]);
                        double cb = Sample(restored[1, y, x]) - 128, cr = Sample(restored[2, y, x]) - 128;
                        int i = ((by + y) * width + bx + x) * 3;
                        result[i] = Math.Clamp(luma + 1.402 * cr, 0, 255);
                        result[i + 1] = Math.Clamp(luma - 0.344136 * cb - 0.714136 * cr, 0, 255);
                        result[i + 2] = Math.Clamp(luma + 1.772 * cb, 0, 255);
                    }
                }
            }
        }
        return result;
    }

    private static double Sample(double levelShifted) => Math.Clamp(Math.Round(levelShifted + 128), 0, 255);

    private static byte[] CreateImage(int width, int height)
    {
        // Smooth colour gradients, a sharp-edged pattern and saturated colours.
        var rgb = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 3;
                if ((x / 16 + y / 16) % 5 == 0)
                {
                    rgb[i] = (byte)(x % 3 == 0 ? 255 : 0);
                    rgb[i + 1] = (byte)(y % 3 == 0 ? 255 : 0);
                    rgb[i + 2] = (byte)((x + y) % 2 == 0 ? 255 : 0);
                }
                else
                {
                    rgb[i] = (byte)(255 * x / Math.Max(1, width - 1));
                    rgb[i + 1] = (byte)(255 * y / Math.Max(1, height - 1));
                    rgb[i + 2] = (byte)(128 + 127 * Math.Sin(x * 0.05 + y * 0.03));
                }
            }
        }
        return rgb;
    }
}
