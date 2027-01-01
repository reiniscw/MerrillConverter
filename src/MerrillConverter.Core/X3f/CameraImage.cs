namespace MerrillConverter.Core.X3f;

/// <summary>
/// The camera image of an X3F file for display (SRS-X3F-015): the largest
/// JPEG preview image that the camera stored in the file.
/// </summary>
/// <param name="Jpeg">The JPEG data stream as it is stored in the file; its image is not rotated and has no colour profile.</param>
/// <param name="Rotation">The rotation from the file header in degrees, as in <see cref="X3fHeader"/>.</param>
/// <param name="IsAdobeRgb">Whether the colours are in Adobe RGB (1998); otherwise they are in sRGB.</param>
public sealed record CameraImage(byte[] Jpeg, uint Rotation, bool IsAdobeRgb);
