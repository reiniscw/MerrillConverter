namespace MerrillConverter.Core.Preview;

/// <summary>
/// An image encoded as a baseline JPEG data stream with a JFIF header
/// (SRS-PRV-011), with its size in pixels.
/// </summary>
public sealed class JpegImage
{
    /// <exception cref="ArgumentException">The size is not positive or the data are empty.</exception>
    public JpegImage(int width, int height, byte[] data)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length == 0) throw new ArgumentException("The JPEG data stream is empty.", nameof(data));
        Width = width;
        Height = height;
        Data = data;
    }

    /// <summary>Number of pixels per row.</summary>
    public int Width { get; }

    /// <summary>Number of rows.</summary>
    public int Height { get; }

    /// <summary>The complete JPEG data stream, from SOI to EOI.</summary>
    public byte[] Data { get; }
}

/// <summary>The two preview images of the DNG (section 3.5 of the SRS).</summary>
/// <param name="SmallImage">
/// The small preview image, stored uncompressed in the first image directory
/// (SRS-PRV-001, SRS-PRV-003): the active area reduced so that its longer
/// side is at most 256 pixels.
/// </param>
/// <param name="JpegImage">
/// The JPEG preview image (SRS-PRV-002, SRS-PRV-004, SRS-PRV-011): the active
/// area reduced so that its longer side is at least 1024 pixels, encoded with
/// the baseline JPEG encoder of the library.
/// </param>
public sealed record PreviewImages(RgbImage SmallImage, JpegImage JpegImage);
