namespace MerrillConverter.Core.Processing;

/// <summary>
/// A plane of <see cref="float"/> values of the colour noise reduction
/// (appendix B of the SRS) with a border of <see cref="Pad"/> pixels on every
/// side, so that the filters can read beyond the edges without checks.
/// </summary>
internal sealed class FloatPlane
{
    /// <exception cref="OverflowException">The plane is too large for one array.</exception>
    public FloatPlane(int width, int height, int pad)
    {
        Width = width;
        Height = height;
        Pad = pad;
        Stride = checked(width + 2 * pad);
        Data = GC.AllocateUninitializedArray<float>(checked(Stride * (height + 2 * pad)));
    }

    /// <summary>Number of pixels per row, without the border.</summary>
    public int Width { get; }

    /// <summary>Number of rows, without the border.</summary>
    public int Height { get; }

    /// <summary>Width of the border on every side.</summary>
    public int Pad { get; }

    /// <summary>Distance of two rows in <see cref="Data"/>.</summary>
    public int Stride { get; }

    /// <summary>The values row by row, border included.</summary>
    public float[] Data { get; }

    /// <summary>Position of the pixel in column <paramref name="x"/> and row <paramref name="y"/> in <see cref="Data"/>; the border has negative positions.</summary>
    public int IndexOf(int x, int y) => (y + Pad) * Stride + Pad + x;

    /// <summary>Row <paramref name="y"/> without the border.</summary>
    public Span<float> Row(int y) => Data.AsSpan(IndexOf(0, y), Width);

    /// <summary>
    /// Fills the border by continuing the plane mirrored at its edges, without
    /// repeating the edge pixel (column -1 holds column 1), as in the
    /// prototype (step 3 of appendix B of the SRS).
    /// </summary>
    public void MirrorBorder(StepContext context)
    {
        if (Pad == 0) return;
        Parallel.For(0, Height, context.ParallelOptions, y =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            int row = (y + Pad) * Stride + Pad;
            for (int x = -Pad; x < 0; x++) Data[row + x] = Data[row + Reflect(x, Width)];
            for (int x = Width; x < Width + Pad; x++) Data[row + x] = Data[row + Reflect(x, Width)];
        });
        for (int y = -Pad; y < 0; y++) CopyRow(Reflect(y, Height), y);
        for (int y = Height; y < Height + Pad; y++) CopyRow(Reflect(y, Height), y);
    }

    /// <summary>
    /// The position inside <c>0 .. length-1</c> that the mirrored continuation
    /// gives to <paramref name="position"/>: -1 becomes 1, <c>length</c>
    /// becomes <c>length-2</c>. For the positions that the prototype covers
    /// (less than one length outside) this is its formula; a plane narrower
    /// than the border is mirrored again at the other edge.
    /// </summary>
    public static int Reflect(int position, int length)
    {
        if (length == 1) return 0;
        int period = 2 * (length - 1);
        position %= period;
        if (position < 0) position += period;
        return position < length ? position : period - position;
    }

    private void CopyRow(int source, int target) =>
        Data.AsSpan((source + Pad) * Stride, Stride).CopyTo(Data.AsSpan((target + Pad) * Stride, Stride));
}
