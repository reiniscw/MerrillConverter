namespace MerrillConverter.App.Services;

/// <summary>Size and place of the main window (SRS-SET-008).</summary>
/// <param name="Left">The left edge in pixels, as Windows counts them over all monitors.</param>
/// <param name="Top">The upper edge in pixels.</param>
/// <param name="Width">
/// The width in device-independent pixels, so that the window keeps its
/// apparent size when the display scaling changes.
/// </param>
/// <param name="Height">The height in device-independent pixels.</param>
/// <param name="IsMaximized">Whether the window fills the screen; the other values are then those to which it returns.</param>
public sealed record WindowPlacement(int Left, int Top, int Width, int Height, bool IsMaximized);
