namespace MerrillConverter.Core.X3f;

/// <summary>
/// The decoded raw image: three layer values per pixel for the whole stored
/// image (SRS-X3F-007, section 8.1 of the architecture documentation). It is
/// the image data of a conversion: the processing steps change
/// <see cref="Data"/> in place, and the DNG writer stores it.
/// </summary>
public sealed class RawImage
{
    /// <summary>Creates an image whose layer values are all 0.</summary>
    public RawImage(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if ((long)width * height * 3 > Array.MaxLength)
            throw new ArgumentOutOfRangeException(nameof(width), "The image is too large.");

        Width = width;
        Height = height;
        Data = new ushort[width * height * 3];
    }

    /// <summary>Number of pixels per row.</summary>
    public int Width { get; }

    /// <summary>Number of rows.</summary>
    public int Height { get; }

    /// <summary>
    /// The layer values row by row, three per pixel: first the bottom layer,
    /// then the middle and the top layer. The value of layer <c>k</c> of the
    /// pixel in column <c>x</c> and row <c>y</c> lies at
    /// <c>(y * Width + x) * 3 + k</c>.
    /// </summary>
    public ushort[] Data { get; }
}
