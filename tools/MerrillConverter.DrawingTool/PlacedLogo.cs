using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// Places the rendering of the logo, unchanged, on a plain area of a fixed
/// size: white, optionally with a light grey stripe at the left edge. This is
/// the form of the dialog images of the installer that decision OP-129
/// permits (SRS-ART-013). Nothing else is drawn.
/// </summary>
internal static class PlacedLogo
{
    /// <summary>Colour of the area: white.</summary>
    public static readonly Color Area = Color.FromRgb(255, 255, 255);

    /// <summary>Colour of the stripe at the left edge: light grey.</summary>
    public static readonly Color Stripe = Color.FromRgb(240, 240, 240);

    /// <summary>
    /// Returns an opaque 24-bit image of width x height pixels: the area,
    /// the stripe of the given width at the left edge (0 = none), and the
    /// logo pixels at (x, y), blended over the colour beneath them by their
    /// alpha. The logo must lie wholly on one colour: inside the stripe or
    /// wholly to the right of it.
    /// </summary>
    public static BitmapSource Compose(BitmapSource logo, int width, int height, int stripeWidth, int x, int y)
    {
        int size = logo.PixelWidth;
        if (width < 1 || height < 1 || width > 4096 || height > 4096)
        {
            throw new ToolException($"Size {width} x {height} is out of range.");
        }

        if (stripeWidth < 0 || stripeWidth > width)
        {
            throw new ToolException($"Stripe width {stripeWidth} is out of range 0 to {width}.");
        }

        if (x < 0 || y < 0 || x + size > width || y + logo.PixelHeight > height)
        {
            throw new ToolException($"The logo of {size} x {logo.PixelHeight} pixels at ({x}, {y}) does not fit into {width} x {height} pixels.");
        }

        bool inStripe = x + size <= stripeWidth;
        if (!inStripe && x < stripeWidth)
        {
            throw new ToolException($"The logo at x = {x} to {x + size} would lie partly on the stripe of {stripeWidth} pixels; it must lie wholly on one colour.");
        }

        var pixels = new byte[width * height * 3];
        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                SetPixel(pixels, (row * width) + column, column < stripeWidth ? Stripe : Area);
            }
        }

        Color beneath = inStripe ? Stripe : Area;
        byte[] logoPixels = Images.GetBgraPixels(logo);
        for (int row = 0; row < logo.PixelHeight; row++)
        {
            for (int column = 0; column < size; column++)
            {
                int i = ((row * size) + column) * 4;
                int alpha = logoPixels[i + 3];
                int o = (((y + row) * width) + x + column) * 3;
                pixels[o] = Blend(logoPixels[i], beneath.B, alpha);
                pixels[o + 1] = Blend(logoPixels[i + 1], beneath.G, alpha);
                pixels[o + 2] = Blend(logoPixels[i + 2], beneath.R, alpha);
            }
        }

        BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr24, null, pixels, width * 3);
        image.Freeze();
        return image;
    }

    private static void SetPixel(byte[] pixels, int index, Color colour)
    {
        pixels[index * 3] = colour.B;
        pixels[(index * 3) + 1] = colour.G;
        pixels[(index * 3) + 2] = colour.R;
    }

    /// <summary>Straight-alpha blending of one channel over an opaque colour, rounded.</summary>
    private static byte Blend(byte value, byte beneath, int alpha) =>
        (byte)(((value * alpha) + (beneath * (255 - alpha)) + 127) / 255);
}
