using System.Buffers.Binary;
using System.Globalization;
using System.Windows.Media.Imaging;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// The checks of the <c>--verify</c> mode: the icon file and, if given, logo
/// PNG files are checked against a direct rendering of the SVG.
/// </summary>
internal sealed class Verifier
{
    private int failures;

    public static int Run(string svgPath, string iconPath, IReadOnlyList<string> logoPaths)
    {
        var verifier = new Verifier();
        SvgLogo logo = SvgLogo.Load(svgPath);
        verifier.VerifyIcon(logo, iconPath);
        foreach (string logoPath in logoPaths)
        {
            verifier.VerifyLogoPng(logo, logoPath);
        }

        Console.WriteLine(verifier.failures == 0 ? "RESULT  all checks passed" : $"RESULT  {verifier.failures} check(s) failed");
        return verifier.failures == 0 ? 0 : 1;
    }

    private void Check(bool passed, string text)
    {
        Console.WriteLine((passed ? "PASS  " : "FAIL  ") + text);
        if (!passed)
        {
            failures++;
        }
    }

    private static void Info(string text) => Console.WriteLine("INFO  " + text);

    private void VerifyIcon(SvgLogo logo, string iconPath)
    {
        Console.WriteLine($"Icon file {iconPath} ({new FileInfo(iconPath).Length:N0} bytes)");

        // Directory and headers of the frames.
        List<IconFile.Entry> entries = IconFile.ReadEntries(iconPath);
        Check(
            entries.Select(e => e.Width).SequenceEqual(IconFile.Sizes),
            $"directory holds exactly the sizes {string.Join(", ", IconFile.Sizes)} (found: {string.Join(", ", entries.Select(e => $"{e.Width}x{e.Height}"))})");
        foreach (IconFile.Entry entry in entries)
        {
            Check(entry.Width == entry.Height && entry.Planes == 1 && entry.BitCount == 32, $"entry {entry.Width}: {entry.Width} x {entry.Height}, planes {entry.Planes}, {entry.BitCount} bit");
            if (entry.IsPng)
            {
                (int width, int height, int depth, int colourType) = ReadPngHeader(entry.Data);
                Check(
                    entry.Width >= IconFile.PngFrameSize && width == entry.Width && height == entry.Height && depth == 8 && colourType == 6,
                    $"entry {entry.Width}: PNG frame, {width} x {height}, 8 bit per channel RGBA = 32 bit with alpha (bit depth {depth}, colour type {colourType}), {entry.Data.Length:N0} bytes");
            }
            else
            {
                ReadOnlySpan<byte> header = entry.Data;
                int headerSize = BinaryPrimitives.ReadInt32LittleEndian(header);
                int width = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
                int height = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
                int bitCount = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
                int compression = BinaryPrimitives.ReadInt32LittleEndian(header[16..]);
                int expectedLength = 40 + (width * width * 4) + ((width + 31) / 32 * 4 * width);
                Check(
                    entry.Width < IconFile.PngFrameSize && headerSize == 40 && width == entry.Width && height == 2 * entry.Height && bitCount == 32 && compression == 0 && entry.Data.Length == expectedLength,
                    $"entry {entry.Width}: BMP frame, {width} x {height / 2}, {bitCount} bit BGRA uncompressed with AND mask, {entry.Data.Length:N0} bytes");
            }
        }

        // Decoding by the Windows Imaging Component and comparison with the direct rendering.
        List<BitmapSource> frames;
        try
        {
            frames = IconFile.DecodeFrames(iconPath);
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException)
        {
            Check(false, $"icon decoder of the Windows Imaging Component: {ex.Message}");
            return;
        }

        Check(frames.Count == IconFile.Sizes.Length, $"icon decoder of the Windows Imaging Component reads {frames.Count} frames");
        foreach (BitmapSource frame in frames)
        {
            int size = frame.PixelWidth;
            byte[] decoded = Images.GetBgraPixels(frame);
            byte[] direct = Images.GetBgraPixels(logo.Render(size));
            Check(frame.PixelHeight == size, $"frame {size}: decodes to {frame.PixelWidth} x {frame.PixelHeight} pixels");
            int differing = CountDifferingPixels(decoded, direct);
            Check(differing == 0, $"frame {size}: equals the direct rendering of the SVG at {size} pixels ({differing} of {size * size} pixels differ)");
            CheckTile(logo, decoded, size, $"frame {size}");
        }

        // An independent rendering: the SVG drawn at 2048 pixels and reduced by averaging 8 x 8 pixels.
        BitmapSource? large = frames.FirstOrDefault(f => f.PixelWidth == 256);
        if (large is not null)
        {
            byte[] reference = BoxReduce(Images.GetBgraPixels(logo.Render(2048)), 2048, 8);
            (double mean, int max) = PremultipliedDifference(Images.GetBgraPixels(large), reference);
            Check(
                mean <= 1.0,
                string.Create(CultureInfo.InvariantCulture, $"frame 256: agrees with the SVG drawn at 2048 pixels and reduced 8 x 8 by averaging: mean difference {mean:0.000} of 255 (limit 1.0), largest {max}"));
        }

        // Loading by user32, as Windows loads the icons of windows and of the taskbar.
        foreach (int size in IconFile.Sizes)
        {
            (int Width, int Height, int BitsPerPixel)? loaded = NativeIcon.Load(iconPath, size);
            Check(
                loaded is { } l && l.Width == size && l.Height == size && l.BitsPerPixel == 32,
                loaded is { } m
                    ? $"user32 LoadImage at {size} pixels: icon of {m.Width} x {m.Height}, colour bitmap {m.BitsPerPixel} bit"
                    : $"user32 LoadImage at {size} pixels: failed");
        }
    }

    private void VerifyLogoPng(SvgLogo logo, string path)
    {
        Console.WriteLine($"Logo file {path} ({new FileInfo(path).Length:N0} bytes)");
        (int width, int height, int depth, int colourType) = ReadPngHeader(File.ReadAllBytes(path));
        Check(width == height && depth == 8 && colourType == 6, $"{width} x {height}, RGBA 8 bit per channel (bit depth {depth}, colour type {colourType})");
        BitmapSource image = Images.LoadPng(path);
        byte[] pixels = Images.GetBgraPixels(image);
        int differing = CountDifferingPixels(pixels, Images.GetBgraPixels(logo.Render(width)));
        Check(differing == 0, $"equals the direct rendering of the SVG at {width} pixels ({differing} of {width * height} pixels differ)");
        CheckTile(logo, pixels, width, "logo");
    }

    /// <summary>
    /// Checks the tile: every pixel that lies wholly outside the rounded
    /// tile is fully transparent, every pixel wholly inside it fully opaque.
    /// </summary>
    private void CheckTile(SvgLogo logo, byte[] pixels, int size, string label)
    {
        RoundedRect tile = logo.Tile;
        if (tile.RadiusX != tile.RadiusY)
        {
            Check(false, $"{label}: the tile check supports circular corners only");
            return;
        }

        double scale = size / logo.ViewBoxSize;
        double radius = tile.RadiusX * scale;
        double innerLeft = (tile.Bounds.Left * scale) + radius;
        double innerTop = (tile.Bounds.Top * scale) + radius;
        double innerRight = (tile.Bounds.Right * scale) - radius;
        double innerBottom = (tile.Bounds.Bottom * scale) - radius;

        int outside = 0, outsideWrong = 0, inside = 0, insideWrong = 0, edge = 0;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Nearest and farthest distance of the pixel square from the inner rectangle;
                // the tile is the set of points within the radius of the inner rectangle.
                double dx = Math.Max(0, Math.Max(innerLeft - (x + 1), x - innerRight));
                double dy = Math.Max(0, Math.Max(innerTop - (y + 1), y - innerBottom));
                double nearest = Math.Sqrt((dx * dx) + (dy * dy));
                double fx = Math.Max(0, Math.Max(innerLeft - x, (x + 1) - innerRight));
                double fy = Math.Max(0, Math.Max(innerTop - y, (y + 1) - innerBottom));
                double farthest = Math.Sqrt((fx * fx) + (fy * fy));
                byte alpha = pixels[(((y * size) + x) * 4) + 3];
                if (nearest > radius)
                {
                    outside++;
                    outsideWrong += alpha != 0 ? 1 : 0;
                }
                else if (farthest <= radius)
                {
                    inside++;
                    insideWrong += alpha != 255 ? 1 : 0;
                }
                else
                {
                    edge++;
                }
            }
        }

        Check(outsideWrong == 0, $"{label}: corners outside the tile transparent ({outside - outsideWrong} of {outside} pixels wholly outside the tile have alpha 0)");
        Check(insideWrong == 0, $"{label}: tile opaque ({inside - insideWrong} of {inside} pixels wholly inside the tile have alpha 255; {edge} pixels on the edge)");
    }

    private static int CountDifferingPixels(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            return Math.Max(a.Length, b.Length) / 4;
        }

        int count = 0;
        for (int i = 0; i < a.Length; i += 4)
        {
            bool bothTransparent = a[i + 3] == 0 && b[i + 3] == 0;
            if (!bothTransparent && (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2] || a[i + 3] != b[i + 3]))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Reduces a square BGRA image by averaging blocks of factor x factor pixels in premultiplied form.</summary>
    private static byte[] BoxReduce(byte[] pixels, int size, int factor)
    {
        int small = size / factor;
        var result = new byte[small * small * 4];
        for (int y = 0; y < small; y++)
        {
            for (int x = 0; x < small; x++)
            {
                double b = 0, g = 0, r = 0, a = 0;
                for (int j = 0; j < factor; j++)
                {
                    for (int i = 0; i < factor; i++)
                    {
                        int p = ((((y * factor) + j) * size) + (x * factor) + i) * 4;
                        double alpha = pixels[p + 3] / 255.0;
                        b += pixels[p] * alpha;
                        g += pixels[p + 1] * alpha;
                        r += pixels[p + 2] * alpha;
                        a += pixels[p + 3];
                    }
                }

                int n = factor * factor;
                int o = ((y * small) + x) * 4;
                double meanAlpha = a / n;
                result[o + 3] = (byte)Math.Round(meanAlpha);
                if (meanAlpha > 0)
                {
                    // Back to straight alpha.
                    result[o] = (byte)Math.Clamp(Math.Round(b / n * 255 / meanAlpha), 0, 255);
                    result[o + 1] = (byte)Math.Clamp(Math.Round(g / n * 255 / meanAlpha), 0, 255);
                    result[o + 2] = (byte)Math.Clamp(Math.Round(r / n * 255 / meanAlpha), 0, 255);
                }
            }
        }

        return result;
    }

    /// <summary>Mean and largest difference of all channels of two BGRA images, compared in premultiplied form.</summary>
    private static (double Mean, int Max) PremultipliedDifference(byte[] a, byte[] b)
    {
        double sum = 0;
        int max = 0;
        for (int i = 0; i < a.Length; i += 4)
        {
            for (int c = 0; c < 4; c++)
            {
                double va = c == 3 ? a[i + 3] : a[i + c] * a[i + 3] / 255.0;
                double vb = c == 3 ? b[i + 3] : b[i + c] * b[i + 3] / 255.0;
                int difference = (int)Math.Round(Math.Abs(va - vb));
                sum += Math.Abs(va - vb);
                max = Math.Max(max, difference);
            }
        }

        return (sum / a.Length, max);
    }

    private static (int Width, int Height, int BitDepth, int ColourType) ReadPngHeader(byte[] data)
    {
        // Signature (8 bytes), chunk length (4), "IHDR" (4), width (4), height (4), bit depth (1), colour type (1).
        if (data.Length < 26 || data[12] != 'I' || data[13] != 'H' || data[14] != 'D' || data[15] != 'R')
        {
            return (0, 0, 0, 0);
        }

        return (BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20)), data[24], data[25]);
    }
}
