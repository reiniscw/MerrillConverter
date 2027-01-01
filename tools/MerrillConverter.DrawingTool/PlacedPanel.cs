using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// Cuts a rectangle out of a generated image, scales it and places it at the
/// left edge of a plain white area of a fixed size: the form of the dialog
/// image of the installer with the packaging (SRS-ART-013, OP-187). Nothing
/// else is drawn.
/// </summary>
internal static class PlacedPanel
{
    /// <summary>
    /// Returns an opaque 24-bit image of width x height pixels: the
    /// rectangle <paramref name="crop"/> of the source, scaled to panelWidth x
    /// height pixels with its aspect ratio kept, and white to the right of it.
    /// </summary>
    public static BitmapSource Compose(BitmapSource source, Int32Rect crop, int width, int height, int panelWidth)
    {
        if (width < 1 || height < 1 || width > 4096 || height > 4096)
        {
            throw new ToolException($"Size {width} x {height} is out of range.");
        }

        if (panelWidth < 1 || panelWidth > width)
        {
            throw new ToolException($"Panel width {panelWidth} is out of range 1 to {width}.");
        }

        if (crop.Width < 1 || crop.Height < 1 || crop.X > source.PixelWidth - crop.Width || crop.Y > source.PixelHeight - crop.Height)
        {
            throw new ToolException(
                $"The rectangle of {crop.Width} x {crop.Height} pixels at ({crop.X}, {crop.Y}) does not lie in the image of {source.PixelWidth} x {source.PixelHeight} pixels.");
        }

        BitmapSource panel = SplashScaler.Scale(new CroppedBitmap(source, crop), panelWidth, height);
        var pixels = new byte[width * height * 3];
        Array.Fill(pixels, (byte)255);
        panel.CopyPixels(pixels, width * 3, 0);

        BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, pixels, width * 3);
        image.Freeze();
        return image;
    }
}
