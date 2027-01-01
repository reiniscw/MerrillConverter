using System.Numerics;
using System.Runtime.InteropServices;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// The median, the reduction to a quarter and the enlargement of the colour
/// noise reduction (steps 4 and 5 of appendix B of the SRS). Each computes
/// the same numbers as the prototype (<c>Prototype/MerrillProto/Denoise.cs</c>).
/// </summary>
internal static class PlaneFilters
{
    /// <summary>Rows that the median computes before it writes them into the plane.</summary>
    private const int MedianBandRows = 256;

    /// <summary>Parameter of the cubic interpolation, as in the prototype.</summary>
    private const double CubicParameter = -0.75;

    /// <summary>
    /// Replaces each inner pixel of <paramref name="plane"/> by the median of
    /// itself and its eight neighbours; at the edges the edge pixels are
    /// repeated, as in the prototype. Needs two buffers of
    /// <see cref="MedianBandRows"/> rows.
    /// </summary>
    /// <remarks>
    /// The bands are written into the plane one band late, when the next
    /// band, the last one that reads them, is done. The sorting network of the
    /// prototype is kept; a pair is exchanged only when the first value is
    /// greater, as there.
    /// </remarks>
    public static void Median3x3InPlace(FloatPlane plane, StepContext context)
    {
        int width = plane.Width, height = plane.Height;
        float[][] buffers = [new float[MedianBandRows * width], new float[MedianBandRows * width]];
        int bands = (height + MedianBandRows - 1) / MedianBandRows;
        for (int band = 0; band < bands; band++)
        {
            int top = band * MedianBandRows, bottom = Math.Min(height, top + MedianBandRows);
            float[] buffer = buffers[band % 2];
            Parallel.For(top, bottom, context.ParallelOptions, row =>
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                MedianRow(plane.Row(Math.Max(row - 1, 0)), plane.Row(row), plane.Row(Math.Min(row + 1, height - 1)),
                    buffer.AsSpan((row - top) * width, width));
            });
            if (band > 0) WriteBack(plane, buffers[(band - 1) % 2], (band - 1) * MedianBandRows, top);
        }
        WriteBack(plane, buffers[(bands - 1) % 2], (bands - 1) * MedianBandRows, height);
    }

    private static void WriteBack(FloatPlane plane, float[] buffer, int top, int bottom)
    {
        for (int row = top; row < bottom; row++)
            buffer.AsSpan((row - top) * plane.Width, plane.Width).CopyTo(plane.Row(row));
    }

    private static void MedianRow(ReadOnlySpan<float> above, ReadOnlySpan<float> centre, ReadOnlySpan<float> below, Span<float> result)
    {
        int width = result.Length;
        int x = 0;
        Span<float> w = stackalloc float[9];
        for (; x < width; x++)
        {
            // Edge columns without vectors; the inner columns in vectors once a full vector fits.
            if (x == 1 && Vector.IsHardwareAccelerated && width - 1 - Vector<float>.Count >= 1)
            {
                for (; x <= width - 1 - Vector<float>.Count; x += Vector<float>.Count)
                    MedianVector(above, centre, below, x).StoreUnsafe(ref MemoryMarshal.GetReference(result), (nuint)x);
                if (x >= width) break;
            }
            int xl = Math.Max(x - 1, 0), xr = Math.Min(x + 1, width - 1);
            w[0] = above[xl]; w[1] = above[x]; w[2] = above[xr];
            w[3] = centre[xl]; w[4] = centre[x]; w[5] = centre[xr];
            w[6] = below[xl]; w[7] = below[x]; w[8] = below[xr];
            Sort(ref w[1], ref w[2]); Sort(ref w[4], ref w[5]); Sort(ref w[7], ref w[8]);
            Sort(ref w[0], ref w[1]); Sort(ref w[3], ref w[4]); Sort(ref w[6], ref w[7]);
            Sort(ref w[1], ref w[2]); Sort(ref w[4], ref w[5]); Sort(ref w[7], ref w[8]);
            Sort(ref w[0], ref w[3]); Sort(ref w[5], ref w[8]); Sort(ref w[4], ref w[7]);
            Sort(ref w[3], ref w[6]); Sort(ref w[1], ref w[4]); Sort(ref w[2], ref w[5]);
            Sort(ref w[4], ref w[7]); Sort(ref w[4], ref w[2]); Sort(ref w[6], ref w[4]);
            Sort(ref w[4], ref w[2]);
            result[x] = w[4];
        }

        static void Sort(ref float low, ref float high)
        {
            if (low > high) (low, high) = (high, low);
        }
    }

    /// <summary>The median network of <see cref="MedianRow"/> for a vector of inner columns starting at <paramref name="x"/>.</summary>
    private static Vector<float> MedianVector(ReadOnlySpan<float> above, ReadOnlySpan<float> centre, ReadOnlySpan<float> below, int x)
    {
        var w0 = Load(above, x - 1); var w1 = Load(above, x); var w2 = Load(above, x + 1);
        var w3 = Load(centre, x - 1); var w4 = Load(centre, x); var w5 = Load(centre, x + 1);
        var w6 = Load(below, x - 1); var w7 = Load(below, x); var w8 = Load(below, x + 1);
        Sort(ref w1, ref w2); Sort(ref w4, ref w5); Sort(ref w7, ref w8);
        Sort(ref w0, ref w1); Sort(ref w3, ref w4); Sort(ref w6, ref w7);
        Sort(ref w1, ref w2); Sort(ref w4, ref w5); Sort(ref w7, ref w8);
        Sort(ref w0, ref w3); Sort(ref w5, ref w8); Sort(ref w4, ref w7);
        Sort(ref w3, ref w6); Sort(ref w1, ref w4); Sort(ref w2, ref w5);
        Sort(ref w4, ref w7); Sort(ref w4, ref w2); Sort(ref w6, ref w4);
        Sort(ref w4, ref w2);
        return w4;

        static void Sort(ref Vector<float> low, ref Vector<float> high)
        {
            var greater = Vector.GreaterThan(low, high);
            var newLow = Vector.ConditionalSelect(greater, high, low);
            high = Vector.ConditionalSelect(greater, low, high);
            low = newLow;
        }
    }

    /// <summary>
    /// Writes the mean of each block of 4 x 4 pixels of <paramref name="source"/>
    /// into the inner pixels of <paramref name="target"/>, which has a quarter
    /// of its width and height.
    /// </summary>
    public static void Reduce4(FloatPlane source, FloatPlane target, StepContext context)
    {
        Parallel.For(0, target.Height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var result = target.Row(row);
            for (int x = 0; x < result.Length; x++)
            {
                float sum = 0;
                for (int dy = 0; dy < 4; dy++)
                {
                    var line = source.Row(row * 4 + dy).Slice(x * 4, 4);
                    sum += line[0] + line[1] + line[2] + line[3];
                }
                result[x] = sum / 16;
            }
        });
    }

    /// <summary>
    /// Enlarges <paramref name="small"/> (row by row, a quarter of the width
    /// and height of <paramref name="plane"/>) to the size of the plane by
    /// cubic interpolation and subtracts it from the inner pixels of the plane.
    /// </summary>
    /// <param name="wide">Buffer of at least plane width times small height values.</param>
    public static void SubtractEnlarged4(FloatPlane plane, float[] small, float[] wide, StepContext context)
    {
        int smallWidth = plane.Width / 4, smallHeight = plane.Height / 4, width = smallWidth * 4, height = smallHeight * 4;

        // Position of the four full-size pixels inside a quarter-size pixel
        // and the weights of the four nearest quarter-size pixels.
        var offset = new int[4];
        var weights = new float[4][];
        for (int phase = 0; phase < 4; phase++)
        {
            double position = (phase + 0.5) / 4 - 0.5;
            offset[phase] = (int)Math.Floor(position);
            double t = position - offset[phase];
            const double A = CubicParameter;
            double w0 = ((A * (t + 1) - 5 * A) * (t + 1) + 8 * A) * (t + 1) - 4 * A;
            double w1 = ((A + 2) * t - (A + 3)) * t * t + 1;
            double w2 = ((A + 2) * (1 - t) - (A + 3)) * (1 - t) * (1 - t) + 1;
            weights[phase] = [(float)w0, (float)w1, (float)w2, (float)(1 - w0 - w1 - w2)];
        }

        // Columns first, then rows.
        Parallel.For(0, smallHeight, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var source = small.AsSpan(row * smallWidth, smallWidth);
            var target = wide.AsSpan(row * width, width);
            for (int x = 0; x < width; x++)
            {
                int first = x / 4 + offset[x % 4] - 1;
                float[] w = weights[x % 4];
                float sum = 0;
                for (int k = 0; k < 4; k++) sum += w[k] * source[Math.Clamp(first + k, 0, smallWidth - 1)];
                target[x] = sum;
            }
        });
        Parallel.For(0, height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            int first = row / 4 + offset[row % 4] - 1;
            float[] w = weights[row % 4];
            var r0 = wide.AsSpan(Math.Clamp(first, 0, smallHeight - 1) * width, width);
            var r1 = wide.AsSpan(Math.Clamp(first + 1, 0, smallHeight - 1) * width, width);
            var r2 = wide.AsSpan(Math.Clamp(first + 2, 0, smallHeight - 1) * width, width);
            var r3 = wide.AsSpan(Math.Clamp(first + 3, 0, smallHeight - 1) * width, width);
            var target = plane.Row(row);
            int x = 0;
            if (Vector.IsHardwareAccelerated)
            {
                Vector<float> w0 = new(w[0]), w1 = new(w[1]), w2 = new(w[2]), w3 = new(w[3]);
                for (; x <= width - Vector<float>.Count; x += Vector<float>.Count)
                    (Load(target, x) - (w0 * Load(r0, x) + w1 * Load(r1, x) + w2 * Load(r2, x) + w3 * Load(r3, x)))
                        .StoreUnsafe(ref MemoryMarshal.GetReference(target), (nuint)x);
            }
            for (; x < width; x++) target[x] -= w[0] * r0[x] + w[1] * r1[x] + w[2] * r2[x] + w[3] * r3[x];
        });
    }

    // Loads within the span: the callers keep i + Count <= Length.
    private static Vector<float> Load(ReadOnlySpan<float> span, int i) =>
        Vector.LoadUnsafe(ref MemoryMarshal.GetReference(span), (nuint)i);
}
