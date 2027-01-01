namespace MerrillConverter.Core.X3f;

/// <summary>
/// What the conversion reads from an X3F file (SRS-X3F-006): file header,
/// property list, camera data and the decoded raw image.
/// </summary>
/// <param name="Header">The values of the file header.</param>
/// <param name="Properties">The property list with the shot data; empty when the file has none.</param>
/// <param name="CameraData">The camera data.</param>
/// <param name="RawImage">The raw image of the whole stored image.</param>
public sealed record X3fContent(X3fHeader Header, PropertyList Properties, CameraData CameraData, RawImage RawImage);
