using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MerrillConverter.DrawingTool;

/// <summary>Reading, writing and pixel access of bitmaps.</summary>
internal static class Images
{
    public static byte[] EncodePng(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder { Interlace = PngInterlaceOption.Off };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    public static void SavePng(BitmapSource bitmap, string path)
    {
        try
        {
            File.WriteAllBytes(path, EncodePng(bitmap));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot write '{path}': {ex.Message}");
        }
    }

    /// <summary>Writes an opaque 24-bit image as an uncompressed 24-bit BMP file.</summary>
    public static void SaveBmp24(BitmapSource bitmap, string path)
    {
        BitmapSource bgr = bitmap.Format == PixelFormats.Bgr24 ? bitmap : new FormatConvertedBitmap(bitmap, PixelFormats.Bgr24, null, 0);
        var encoder = new BmpBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bgr));
        try
        {
            using var stream = new MemoryStream();
            encoder.Save(stream);
            File.WriteAllBytes(path, stream.ToArray());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Cannot write '{path}': {ex.Message}");
        }
    }

    public static BitmapSource LoadPng(string path)
    {
        try
        {
            using var stream = new MemoryStream(File.ReadAllBytes(path));
            var decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapFrame frame = decoder.Frames[0];
            frame.Freeze();
            return frame;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
        {
            throw new ToolException($"Cannot read the PNG file '{path}': {ex.Message}");
        }
    }

    /// <summary>Returns the pixels as 32-bit BGRA with straight alpha, row by row from the top.</summary>
    public static byte[] GetBgraPixels(BitmapSource bitmap)
    {
        BitmapSource bgra = bitmap.Format == PixelFormats.Bgra32 ? bitmap : new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
        bgra.CopyPixels(pixels, bgra.PixelWidth * 4, 0);
        return pixels;
    }

    public static BitmapSource FromBgraPixels(byte[] pixels, int width, int height)
    {
        BitmapSource bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>Enlarges a bitmap by repeating every pixel (nearest neighbour), for looking at small icon frames.</summary>
    public static BitmapSource EnlargeNearest(BitmapSource bitmap, int factor)
    {
        int width = bitmap.PixelWidth;
        int height = bitmap.PixelHeight;
        byte[] source = GetBgraPixels(bitmap);
        int largeWidth = width * factor;
        var large = new byte[largeWidth * height * factor * 4];
        for (int y = 0; y < height * factor; y++)
        {
            for (int x = 0; x < largeWidth; x++)
            {
                Array.Copy(source, (((y / factor) * width) + (x / factor)) * 4, large, ((y * largeWidth) + x) * 4, 4);
            }
        }

        return FromBgraPixels(large, largeWidth, height * factor);
    }
}
