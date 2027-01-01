using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// The part of the sensor that is stored in the file (<c>KeepImageArea</c>),
/// with which the areas of the camera data are converted from coordinates of
/// the sensor to positions in the stored image (SRS-PRC-002).
/// </summary>
/// <remarks>
/// Areas of the camera data are four whole numbers: left, top, right and
/// bottom column and row of the sensor, all inclusive. An area is cut to the
/// kept part and scaled by the ratio of the size of the stored image to the
/// size of the kept part, so that the raw resolutions Medium and Low are
/// served as well (SRS-X3F-008). The scaling with whole numbers and the
/// handling of areas that lie outside follow the prototype.
/// </remarks>
internal sealed class KeepImageArea
{
    private const string Name = "KeepImageArea";

    private readonly int _width;
    private readonly int _height;

    private KeepImageArea(long left, long top, long right, long bottom, int width, int height)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
        _width = width;
        _height = height;
    }

    /// <summary>First kept column of the sensor.</summary>
    public long Left { get; }

    /// <summary>First kept row of the sensor.</summary>
    public long Top { get; }

    /// <summary>Last kept column of the sensor (inclusive).</summary>
    public long Right { get; }

    /// <summary>Last kept row of the sensor (inclusive).</summary>
    public long Bottom { get; }

    /// <summary>
    /// Reads <c>KeepImageArea</c> for an image of the size of <paramref name="image"/>.
    /// </summary>
    /// <exception cref="ConversionException">
    /// <see cref="CauseCode.ActiveAreaMissing"/>: <c>KeepImageArea</c> is
    /// missing or cannot be interpreted (SRS-X3F-009 names it with the active area).
    /// </exception>
    public static KeepImageArea Read(CameraData cameraData, RawImage image)
    {
        if (cameraData.GetIntegers(Name, 4) is not { } keep || keep[2] < keep[0] || keep[3] < keep[1])
            throw new ConversionException(CauseCode.ActiveAreaMissing,
                "KeepImageArea is missing in the camera data or cannot be interpreted.");
        return new KeepImageArea(keep[0], keep[1], keep[2], keep[3], image.Width, image.Height);
    }

    /// <summary>
    /// The light-shielded areas of the sensor (SRS-PRC-001) in positions of
    /// the stored image: above, below and left of the image. The black level
    /// and the standard deviation around it are measured in the same areas.
    /// An area that is missing or does not lie in the stored image is left
    /// out.
    /// </summary>
    /// <exception cref="ConversionException"><see cref="CauseCode.BlackLevelAreasMissing"/>: no area is left.</exception>
    public IReadOnlyList<PixelRectangle> ReadShieldedAreas(CameraData cameraData)
    {
        var areas = new List<PixelRectangle>(3);
        if (ToStoredImage(cameraData, "DarkShieldTop") is { } top) areas.Add(top);
        if (ToStoredImage(cameraData, "DarkShieldBottom") is { } bottom) areas.Add(bottom);
        if (cameraData.GetIntegers("DarkShieldColRange", 4) is { } columns &&
            ToStoredImage(columns[0], Top, columns[1], Bottom) is { } left)
            areas.Add(left);
        return areas.Count > 0
            ? areas
            : throw new ConversionException(CauseCode.BlackLevelAreasMissing,
                "The camera data name no light-shielded area that lies in the stored image.");
    }

    /// <summary>
    /// The area of the camera data with the name <paramref name="name"/> in
    /// positions of the stored image, or null when it is missing or does not
    /// lie in the stored image.
    /// </summary>
    public PixelRectangle? ToStoredImage(CameraData cameraData, string name) =>
        cameraData.GetIntegers(name, 4) is { } area ? ToStoredImage(area[0], area[1], area[2], area[3]) : null;

    /// <summary>
    /// An area given in coordinates of the sensor (all inclusive) in positions
    /// of the stored image, or null when it does not lie in the stored image.
    /// </summary>
    public PixelRectangle? ToStoredImage(long left, long top, long right, long bottom)
    {
        if (left > Right || top > Bottom || right < Left || bottom < Top) return null;

        long keptColumns = Right - Left + 1, keptRows = Bottom - Top + 1;
        left = (Math.Max(left, Left) - Left) * _width / keptColumns;
        top = (Math.Max(top, Top) - Top) * _height / keptRows;
        right = (Math.Min(right, Right) - Left) * _width / keptColumns;
        bottom = (Math.Min(bottom, Bottom) - Top) * _height / keptRows;

        if (left > right || top > bottom || right >= _width || bottom >= _height) return null;
        return new PixelRectangle((int)left, (int)top, (int)right + 1, (int)bottom + 1);
    }
}
