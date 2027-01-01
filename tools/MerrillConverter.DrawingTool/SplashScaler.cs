using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// Scales the splash image with a separable Lanczos filter (three lobes),
/// widened by the reduction factor so that a reduction does not alias. The
/// image keeps its aspect ratio; nothing is cropped or recoloured.
/// </summary>
internal static class SplashScaler
{
    private const int Lobes = 3;

    public static BitmapSource Scale(BitmapSource source, int width, int height)
    {
        int sourceWidth = source.PixelWidth;
        int sourceHeight = source.PixelHeight;
        if (width < 1 || height < 1 || width > 16384 || height > 16384)
        {
            throw new ToolException($"Size {width} x {height} is out of range.");
        }

        // Keep the aspect ratio: the height must be the source height scaled
        // like the width, to the nearest pixel.
        double expectedHeight = (double)sourceHeight * width / sourceWidth;
        if (Math.Abs(expectedHeight - height) > 0.5)
        {
            throw new ToolException(
                $"{width} x {height} does not keep the aspect ratio of the source image ({sourceWidth} x {sourceHeight}); " +
                $"the height for width {width} would be {expectedHeight:0.##}. Cropping is not part of this command.");
        }

        if (source.Format != PixelFormats.Bgr24 && source.Format != PixelFormats.Rgb24 && source.Format != PixelFormats.Bgr32)
        {
            throw new ToolException($"The pixel format {source.Format} of the splash image is not supported (expected an opaque 8-bit RGB image).");
        }

        var bgr = new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
        var pixels = new byte[sourceWidth * sourceHeight * 3];
        bgr.CopyPixels(pixels, sourceWidth * 3, 0);

        // Horizontal pass into floating-point rows, then the vertical pass.
        Weights[] columns = ComputeWeights(sourceWidth, width);
        Weights[] rows = ComputeWeights(sourceHeight, height);
        var horizontal = new float[width * sourceHeight * 3];
        Parallel.For(0, sourceHeight, y =>
        {
            for (int x = 0; x < width; x++)
            {
                Weights w = columns[x];
                float b = 0, g = 0, r = 0;
                for (int k = 0; k < w.Values.Length; k++)
                {
                    int i = ((y * sourceWidth) + w.Indices[k]) * 3;
                    float value = w.Values[k];
                    b += pixels[i] * value;
                    g += pixels[i + 1] * value;
                    r += pixels[i + 2] * value;
                }

                int o = ((y * width) + x) * 3;
                horizontal[o] = b;
                horizontal[o + 1] = g;
                horizontal[o + 2] = r;
            }
        });

        var result = new byte[width * height * 3];
        Parallel.For(0, height, y =>
        {
            Weights w = rows[y];
            for (int x = 0; x < width; x++)
            {
                float b = 0, g = 0, r = 0;
                for (int k = 0; k < w.Values.Length; k++)
                {
                    int i = ((w.Indices[k] * width) + x) * 3;
                    float value = w.Values[k];
                    b += horizontal[i] * value;
                    g += horizontal[i + 1] * value;
                    r += horizontal[i + 2] * value;
                }

                int o = ((y * width) + x) * 3;
                result[o] = ToByte(b);
                result[o + 1] = ToByte(g);
                result[o + 2] = ToByte(r);
            }
        });

        BitmapSource scaled = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, result, width * 3);
        scaled.Freeze();
        return scaled;
    }

    private static byte ToByte(float value) => (byte)Math.Clamp(MathF.Round(value), 0f, 255f);

    private sealed record Weights(int[] Indices, float[] Values);

    /// <summary>The filter weights of every target position along one axis, normalised to a sum of 1.</summary>
    private static Weights[] ComputeWeights(int sourceLength, int targetLength)
    {
        double scale = (double)sourceLength / targetLength;
        double filterScale = Math.Max(scale, 1.0);
        double support = Lobes * filterScale;
        var weights = new Weights[targetLength];
        for (int t = 0; t < targetLength; t++)
        {
            double centre = ((t + 0.5) * scale) - 0.5;
            int first = (int)Math.Floor(centre - support) + 1;
            int last = (int)Math.Ceiling(centre + support) - 1;
            var indices = new List<int>();
            var values = new List<double>();
            for (int s = first; s <= last; s++)
            {
                double value = Lanczos((s - centre) / filterScale);
                if (value == 0)
                {
                    continue;
                }

                indices.Add(Math.Clamp(s, 0, sourceLength - 1));
                values.Add(value);
            }

            double sum = values.Sum();
            weights[t] = new Weights([.. indices], values.Select(v => (float)(v / sum)).ToArray());
        }

        return weights;
    }

    private static double Lanczos(double x)
    {
        if (x == 0)
        {
            return 1;
        }

        if (Math.Abs(x) >= Lobes)
        {
            return 0;
        }

        double px = Math.PI * x;
        return Lobes * Math.Sin(px) * Math.Sin(px / Lobes) / (px * px);
    }
}
