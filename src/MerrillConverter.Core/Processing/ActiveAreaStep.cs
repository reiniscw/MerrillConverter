using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Determines the active area: the part of the stored image that is the
/// picture (SRS-DNG-003, SRS-X3F-009).
/// </summary>
public static class ActiveAreaStep
{
    /// <summary>
    /// The active area from <c>ActiveImageArea</c> of the camera data,
    /// converted from coordinates of the sensor to positions in the stored
    /// image with <c>KeepImageArea</c> (SRS-PRC-002).
    /// </summary>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="image">The stored image; only its size is used.</param>
    /// <param name="context">The context of the conversion.</param>
    /// <exception cref="ConversionException">
    /// <see cref="CauseCode.ActiveAreaMissing"/>: <c>ActiveImageArea</c> or
    /// <c>KeepImageArea</c> is missing or cannot be interpreted, or the area
    /// does not lie in the stored image.
    /// </exception>
    public static PixelRectangle Determine(CameraData cameraData, RawImage image, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(context);

        return KeepImageArea.Read(cameraData, image).ToStoredImage(cameraData, "ActiveImageArea")
            ?? throw new ConversionException(CauseCode.ActiveAreaMissing,
                "ActiveImageArea is missing in the camera data or does not lie in the stored image.");
    }
}
