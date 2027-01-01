namespace MerrillConverter.Core.Processing;

/// <summary>
/// A rectangle of pixels in the stored image, for example the active area
/// (SRS-DNG-003): column and row positions counted from the top left pixel of
/// the stored image, which is (0, 0). <see cref="Right"/> and
/// <see cref="Bottom"/> are exclusive, as in the DNG field <c>ActiveArea</c>
/// (top, left, bottom, right).
/// </summary>
public readonly record struct PixelRectangle
{
    /// <exception cref="ArgumentOutOfRangeException">A position is negative or the rectangle is empty.</exception>
    public PixelRectangle(int left, int top, int right, int bottom)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(left);
        ArgumentOutOfRangeException.ThrowIfNegative(top);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(right, left);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(bottom, top);
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    /// <summary>First column.</summary>
    public int Left { get; }

    /// <summary>First row.</summary>
    public int Top { get; }

    /// <summary>The column after the last one.</summary>
    public int Right { get; }

    /// <summary>The row after the last one.</summary>
    public int Bottom { get; }

    /// <summary>Number of columns.</summary>
    public int Width => Right - Left;

    /// <summary>Number of rows.</summary>
    public int Height => Bottom - Top;
}
