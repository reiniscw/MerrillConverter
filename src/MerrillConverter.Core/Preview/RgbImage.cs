namespace MerrillConverter.Core.Preview;

/// <summary>
/// An image with 8 bits per sample in sRGB (SRS-PRV-007): the pixels row by
/// row from the top left, three bytes per pixel in the order red, green,
/// blue, encoded with the sRGB curve. The value of colour <c>c</c> of the
/// pixel in column <c>x</c> and row <c>y</c> lies at
/// <c>(y * Width + x) * 3 + c</c>. Like the raw image it is not rotated
/// (SRS-PRV-010).
/// </summary>
public sealed class RgbImage
{
    /// <exception cref="ArgumentException">The size is not positive or does not match the number of bytes.</exception>
    public RgbImage(int width, int height, byte[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.LongLength != (long)width * height * 3)
            throw new ArgumentException($"{width} x {height} pixels need {(long)width * height * 3} bytes, {pixels.Length} are given.", nameof(pixels));
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    /// <summary>Number of pixels per row.</summary>
    public int Width { get; }

    /// <summary>Number of rows.</summary>
    public int Height { get; }

    /// <summary>The samples, <c>Width * Height * 3</c> bytes.</summary>
    public byte[] Pixels { get; }
}
