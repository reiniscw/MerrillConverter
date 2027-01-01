using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// The non-local means filter of the colour noise reduction (steps 3 and 5
/// of appendix B of the SRS): <c>U</c> and <c>V</c> of each pixel become the
/// weighted mean of the pixels in the surrounding square; the weight falls
/// with the difference of the 3 x 3 neighbourhoods in <c>L</c>, <c>U</c> and
/// <c>V</c>.
/// </summary>
/// <remarks>
/// <para>
/// The filter computes the same numbers as the prototype
/// (<c>Prototype/MerrillProto/Denoise.cs</c>), bit for bit: the same
/// operations on <see cref="float"/> values in the same order. For every
/// pixel the weights and weighted values are added up over the offsets of
/// the square row by row, starting at the top left; the difference of a
/// 3 x 3 neighbourhood is the sum of three row sums, each the sum of three
/// differences from left to right. The prototype adds the three row sums in
/// an order that depends on the position of the row in its strips of 32
/// rows; this order is kept (<see cref="PrototypeStripRows"/>). The weights
/// come from the same table. Vector instructions work element by element and
/// change no result, so the result depends neither on the number of threads
/// nor on the width of the vectors of the processor.
/// </para>
/// <para>
/// Faster than the prototype: the image is worked on in tiles whose sums fit
/// into the cache, all loops except the look-up of the weights use vector
/// instructions, a vector of pixels whose weights are all 0 is skipped
/// (adding 0 changes no sum), and when both planes have the same strength
/// the weights are looked up and added up once. Processors with 256-bit
/// vectors take a path that looks up and adds in one loop; the others take
/// a path with <see cref="Vector{T}"/> of the width of the processor.
/// </para>
/// </remarks>
internal sealed class NonLocalMeansFilter
{
    /// <summary>Height of the strips of the prototype, which decides the order of the vertical sum.</summary>
    private const int PrototypeStripRows = 32;

    /// <summary>Rows of a tile.</summary>
    private const int TileRows = 32;

    /// <summary>Columns of a tile, about; the width is chosen so that the tiles of a row spread evenly over the processors.</summary>
    private const int TileColumns = 256;

    /// <summary>Rows of a band of <see cref="FilterInPlace"/>: several rows of tiles, so that the threads seldom wait for each other.</summary>
    private const int BandRows = 4 * TileRows;

    private readonly int _radius;
    private readonly float[] _weightU;
    private readonly float[] _weightV;
    private readonly bool _sameWeights;
    private readonly float _tableLength;

    /// <param name="radius">Half the side of the square without the centre: 5 for 11 x 11 pixels.</param>
    /// <param name="strengthU">Filter strength <c>h</c> for <c>U</c>.</param>
    /// <param name="strengthV">Filter strength <c>h</c> for <c>V</c>.</param>
    public NonLocalMeansFilter(int radius, double strengthU, double strengthV)
    {
        _radius = radius;

        // As in the prototype: the table ends where every weight is below 0.001.
        int length = (int)(9 * 4.6 * Math.Max(strengthU, strengthV)) + 2;
        _tableLength = length;
        _weightU = WeightTable(strengthU, length);
        _sameWeights = strengthU == strengthV;
        _weightV = _sameWeights ? _weightU : WeightTable(strengthV, length);
    }

    /// <summary>Width of the border that the planes need: the radius plus one pixel for the 3 x 3 neighbourhood.</summary>
    public int Pad => _radius + 1;

    /// <summary>
    /// Filters <paramref name="u"/> and <paramref name="v"/> and writes the
    /// result over their inner pixels; the border keeps the values before
    /// filtering. Needs, besides the three planes, two buffers of
    /// <see cref="BandRows"/> rows per plane.
    /// </summary>
    /// <remarks>
    /// The image is filtered in bands of <see cref="BandRows"/> rows; the
    /// result of a band is written into the planes as soon as the following
    /// band, the last one that reads the band, is done. This needs bands of
    /// more rows than the border.
    /// </remarks>
    public void FilterInPlace(FloatPlane y, FloatPlane u, FloatPlane v, StepContext context)
    {
        CheckPlanes(y, u, v);
        int width = y.Width, height = y.Height;
        var (tiles, tileWidth) = TileLayout(width);
        float[][] bandU = [new float[BandRows * width], new float[BandRows * width]];
        float[][] bandV = [new float[BandRows * width], new float[BandRows * width]];
        var workspaces = new ConcurrentBag<Workspace>();

        int bands = (height + BandRows - 1) / BandRows;
        for (int band = 0; band < bands; band++)
        {
            int bandTop = band * BandRows, bandBottom = Math.Min(height, bandTop + BandRows);
            int tileRows = (bandBottom - bandTop + TileRows - 1) / TileRows;
            float[] resultU = bandU[band % 2], resultV = bandV[band % 2];
            Parallel.For(0, tiles * tileRows, context.ParallelOptions,
                () => workspaces.TryTake(out var workspace) ? workspace : new Workspace(TileRows, tileWidth),
                (tile, _, workspace) =>
                {
                    int top = bandTop + tile / tiles * TileRows, bottom = Math.Min(bandBottom, top + TileRows);
                    int left = tile % tiles * tileWidth, right = Math.Min(width, left + tileWidth);
                    int start = (top - bandTop) * width + left;
                    FilterTile(y, u, v, left, top, right, bottom, resultU.AsSpan(start), resultV.AsSpan(start), width,
                        workspace, context.CancellationToken);
                    return workspace;
                },
                workspaces.Add);

            if (band > 0) WriteBack(u, v, bandU[(band - 1) % 2], bandV[(band - 1) % 2], (band - 1) * BandRows, bandTop);
        }
        WriteBack(u, v, bandU[(bands - 1) % 2], bandV[(bands - 1) % 2], (bands - 1) * BandRows, height);
    }

    /// <summary>
    /// Filters <paramref name="u"/> and <paramref name="v"/> into
    /// <paramref name="resultU"/> and <paramref name="resultV"/> (row by row,
    /// without border); the planes are not changed.
    /// </summary>
    public void Filter(FloatPlane y, FloatPlane u, FloatPlane v, float[] resultU, float[] resultV, StepContext context)
    {
        CheckPlanes(y, u, v);
        int width = y.Width, height = y.Height;
        if (resultU.Length < width * height || resultV.Length < width * height)
            throw new ArgumentException("The result arrays are too small.");

        var (tiles, tileWidth) = TileLayout(width);
        int tileRows = (height + TileRows - 1) / TileRows;
        var workspaces = new ConcurrentBag<Workspace>();
        Parallel.For(0, tiles * tileRows, context.ParallelOptions,
            () => workspaces.TryTake(out var workspace) ? workspace : new Workspace(TileRows, tileWidth),
            (tile, _, workspace) =>
            {
                int top = tile / tiles * TileRows, bottom = Math.Min(height, top + TileRows);
                int left = tile % tiles * tileWidth, right = Math.Min(width, left + tileWidth);
                FilterTile(y, u, v, left, top, right, bottom, resultU.AsSpan(top * width + left),
                    resultV.AsSpan(top * width + left), width, workspace, context.CancellationToken);
                return workspace;
            },
            workspaces.Add);
    }

    private void CheckPlanes(FloatPlane y, FloatPlane u, FloatPlane v)
    {
        foreach (var plane in (ReadOnlySpan<FloatPlane>)[u, v])
            if (plane.Width != y.Width || plane.Height != y.Height || plane.Pad != y.Pad)
                throw new ArgumentException("The planes differ in size.");
        if (y.Pad < Pad) throw new ArgumentException("The border of the planes is too narrow for the radius.");
    }

    /// <summary>Number and width of the tiles of a row: a multiple of the processors, each a multiple of the vector width.</summary>
    private static (int Tiles, int TileWidth) TileLayout(int width)
    {
        int processors = Environment.ProcessorCount;
        int tiles = processors * ((width + processors * TileColumns - 1) / (processors * TileColumns));
        int step = Vector<float>.Count;
        int tileWidth = ((width + tiles - 1) / tiles + step - 1) / step * step;
        return ((width + tileWidth - 1) / tileWidth, tileWidth);
    }

    private static void WriteBack(FloatPlane u, FloatPlane v, float[] resultU, float[] resultV, int top, int bottom)
    {
        int width = u.Width;
        for (int row = top; row < bottom; row++)
        {
            resultU.AsSpan((row - top) * width, width).CopyTo(u.Row(row));
            resultV.AsSpan((row - top) * width, width).CopyTo(v.Row(row));
        }
    }

    /// <summary>
    /// The weight for each value of the sum of the 27 differences (9 times
    /// the distance <c>D</c>), as in the prototype. One entry with weight 0
    /// is added at the end for all sums beyond the table.
    /// </summary>
    private static float[] WeightTable(double strength, int length)
    {
        var table = new float[length + 1];
        for (int i = 0; i < length; i++)
        {
            double distance = i / 9.0;
            double weight = Math.Exp(-distance * distance / (strength * strength * 3));
            table[i] = weight < 0.001 ? 0 : (float)weight;
        }
        return table;
    }

    /// <summary>Filters the pixels in columns <paramref name="left"/> to <paramref name="right"/> (exclusive) and rows <paramref name="top"/> to <paramref name="bottom"/> (exclusive).</summary>
    private void FilterTile(FloatPlane y, FloatPlane u, FloatPlane v, int left, int top, int right, int bottom,
        Span<float> resultU, Span<float> resultV, int resultStride, Workspace workspace, CancellationToken cancellationToken)
    {
        int columns = right - left, rows = bottom - top, stride = y.Stride, n = columns + 2;
        int pixels = rows * columns;
        float[] yData = y.Data, uData = u.Data, vData = v.Data;
        Span<float> difference = workspace.Difference.AsSpan(0, n);
        Span<float> horizontal = workspace.Horizontal.AsSpan(0, (rows + 2) * columns);
        Span<int> index = workspace.Index.AsSpan(0, columns);
        Span<float> weightU = workspace.WeightU.AsSpan(0, columns), weightV = workspace.WeightV.AsSpan(0, columns);
        Span<float> sumWeightU = workspace.SumWeightU.AsSpan(0, pixels), sumWeightV = workspace.SumWeightV.AsSpan(0, pixels);
        Span<float> sumU = workspace.SumU.AsSpan(0, pixels), sumV = workspace.SumV.AsSpan(0, pixels);
        sumWeightU.Clear();
        sumWeightV.Clear();
        sumU.Clear();
        sumV.Clear();

        for (int dy = -_radius; dy <= _radius; dy++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int dx = -_radius; dx <= _radius; dx++)
            {
                // Row sums of the differences, for the rows above and below the tile as well.
                int shift = dy * stride + dx;
                for (int row = top - 1; row <= bottom; row++)
                {
                    int p = y.IndexOf(left - 1, row), q = p + shift;
                    DifferenceRow(yData.AsSpan(p, n), yData.AsSpan(q, n), uData.AsSpan(p, n), uData.AsSpan(q, n),
                        vData.AsSpan(p, n), vData.AsSpan(q, n), difference);
                    HorizontalSum(difference, horizontal.Slice((row - top + 1) * columns, columns));
                }

                for (int row = top; row < bottom; row++)
                {
                    var above = horizontal.Slice((row - top) * columns, columns);
                    var centre = horizontal.Slice((row - top + 1) * columns, columns);
                    var below = horizontal.Slice((row - top + 2) * columns, columns);
                    ReadOnlySpan<float> first, second, third;
                    switch (row % PrototypeStripRows % 3)
                    {
                        case 0: first = above; second = centre; third = below; break;
                        case 1: first = below; second = above; third = centre; break;
                        default: first = centre; second = below; third = above; break;
                    }

                    int source = u.IndexOf(left + dx, row + dy), o = (row - top) * columns;
                    var valueU = uData.AsSpan(source, columns);
                    var valueV = vData.AsSpan(source, columns);
                    if (Vector256.IsHardwareAccelerated)
                    {
                        WeighRow256(first, second, third, valueU, valueV, sumWeightU.Slice(o, columns),
                            sumWeightV.Slice(o, columns), sumU.Slice(o, columns), sumV.Slice(o, columns));
                        continue;
                    }

                    IndexRow(first, second, third, _tableLength, index);
                    if (_sameWeights)
                    {
                        Lookup(index, _weightU, weightU);
                        Accumulate(weightU, valueU, valueV, sumWeightU.Slice(o, columns), sumU.Slice(o, columns), sumV.Slice(o, columns));
                    }
                    else
                    {
                        Lookup(index, _weightU, _weightV, weightU, weightV);
                        Accumulate(weightU, valueU, sumWeightU.Slice(o, columns), sumU.Slice(o, columns));
                        Accumulate(weightV, valueV, sumWeightV.Slice(o, columns), sumV.Slice(o, columns));
                    }
                }
            }
        }

        // The pixel itself always has weight 1, so the sums of the weights are never 0.
        var weightsOfV = _sameWeights ? sumWeightU : sumWeightV;
        for (int row = 0; row < rows; row++)
        {
            Divide(sumU.Slice(row * columns, columns), sumWeightU.Slice(row * columns, columns), resultU.Slice(row * resultStride, columns));
            Divide(sumV.Slice(row * columns, columns), weightsOfV.Slice(row * columns, columns), resultV.Slice(row * resultStride, columns));
        }
    }

    /// <summary>
    /// Computes the weights of one offset for a row from its three row sums
    /// (added in the order given) and adds the weights and the weighted
    /// values, in vectors of 8. A vector whose weights are all 0 is skipped:
    /// adding 0 would not change the sums.
    /// </summary>
    private void WeighRow256(ReadOnlySpan<float> first, ReadOnlySpan<float> second, ReadOnlySpan<float> third,
        ReadOnlySpan<float> valueU, ReadOnlySpan<float> valueV, Span<float> sumWeightU, Span<float> sumWeightV,
        Span<float> sumU, Span<float> sumV)
    {
        float[] tableU = _weightU, tableV = _weightV;
        var limit = Vector256.Create(_tableLength);
        int n = first.Length, i = 0;
        for (; i <= n - Vector256<float>.Count; i += Vector256<float>.Count)
        {
            var sum = Load256(first, i) + Load256(second, i) + Load256(third, i);
            if (!Vector256.LessThanAny(sum, limit)) continue;

            var position = Vector256.ConvertToInt32(Vector256.Min(sum, limit));
            var weight = Gather(tableU, position);
            Store256(Load256(sumWeightU, i) + weight, sumWeightU, i);
            Store256(Load256(sumU, i) + weight * Load256(valueU, i), sumU, i);
            if (!_sameWeights)
            {
                weight = Gather(tableV, position);
                Store256(Load256(sumWeightV, i) + weight, sumWeightV, i);
            }
            Store256(Load256(sumV, i) + weight * Load256(valueV, i), sumV, i);
        }
        for (; i < n; i++)
        {
            float sum = first[i] + second[i] + third[i];
            if (sum >= _tableLength) continue;

            int position = (int)sum;
            float weight = tableU[position];
            sumWeightU[i] += weight;
            sumU[i] += weight * valueU[i];
            if (!_sameWeights)
            {
                weight = tableV[position];
                sumWeightV[i] += weight;
            }
            sumV[i] += weight * valueV[i];
        }
    }

    private static Vector256<float> Gather(float[] table, Vector256<int> position) => Vector256.Create(
        table[position.GetElement(0)], table[position.GetElement(1)], table[position.GetElement(2)], table[position.GetElement(3)],
        table[position.GetElement(4)], table[position.GetElement(5)], table[position.GetElement(6)], table[position.GetElement(7)]);

    private static Vector256<float> Load256(ReadOnlySpan<float> span, int i) =>
        Vector256.LoadUnsafe(ref MemoryMarshal.GetReference(span), (nuint)i);

    private static void Store256(Vector256<float> value, Span<float> span, int i) =>
        value.StoreUnsafe(ref MemoryMarshal.GetReference(span), (nuint)i);

    /// <summary><c>|L1 - L2| + |U1 - U2| + |V1 - V2|</c> for each position.</summary>
    private static void DifferenceRow(ReadOnlySpan<float> y1, ReadOnlySpan<float> y2, ReadOnlySpan<float> u1,
        ReadOnlySpan<float> u2, ReadOnlySpan<float> v1, ReadOnlySpan<float> v2, Span<float> difference)
    {
        int n = difference.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            for (; i <= n - Vector<float>.Count; i += Vector<float>.Count)
            {
                var sum = Vector.Abs(Load(y1, i) - Load(y2, i)) + Vector.Abs(Load(u1, i) - Load(u2, i)) +
                          Vector.Abs(Load(v1, i) - Load(v2, i));
                Store(sum, difference, i);
            }
        }
        for (; i < n; i++)
            difference[i] = Math.Abs(y1[i] - y2[i]) + Math.Abs(u1[i] - u2[i]) + Math.Abs(v1[i] - v2[i]);
    }

    /// <summary>Sum of three neighbouring differences, from left to right.</summary>
    private static void HorizontalSum(ReadOnlySpan<float> difference, Span<float> sum)
    {
        int n = sum.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            for (; i <= n - Vector<float>.Count; i += Vector<float>.Count)
                Store(Load(difference, i) + Load(difference, i + 1) + Load(difference, i + 2), sum, i);
        }
        for (; i < n; i++) sum[i] = difference[i] + difference[i + 1] + difference[i + 2];
    }

    /// <summary>
    /// Position in the weight table: the sum of the three row sums in the
    /// order given, cut to a whole number; sums beyond the table point to its
    /// last entry, which has weight 0.
    /// </summary>
    private static void IndexRow(ReadOnlySpan<float> first, ReadOnlySpan<float> second, ReadOnlySpan<float> third,
        float tableLength, Span<int> index)
    {
        int n = index.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var limit = new Vector<float>(tableLength);
            for (; i <= n - Vector<float>.Count; i += Vector<float>.Count)
            {
                var sum = Load(first, i) + Load(second, i) + Load(third, i);
                Vector.ConvertToInt32(Vector.Min(sum, limit)).StoreUnsafe(ref MemoryMarshal.GetReference(index), (nuint)i);
            }
        }
        for (; i < n; i++) index[i] = (int)Math.Min(first[i] + second[i] + third[i], tableLength);
    }

    /// <summary>The weights of the positions; each position is checked against the table.</summary>
    private static void Lookup(ReadOnlySpan<int> index, float[] table, Span<float> weight)
    {
        weight = weight[..index.Length];
        ref int position = ref MemoryMarshal.GetReference(index);
        ref float target = ref MemoryMarshal.GetReference(weight);
        for (int i = 0; i < weight.Length; i++)
            Unsafe.Add(ref target, i) = table[Unsafe.Add(ref position, i)];
    }

    /// <summary>The weights of the positions in two tables of the same length.</summary>
    private static void Lookup(ReadOnlySpan<int> index, float[] tableU, float[] tableV, Span<float> weightU, Span<float> weightV)
    {
        weightU = weightU[..index.Length];
        weightV = weightV[..index.Length];
        if (tableV.Length != tableU.Length) throw new ArgumentException("The tables differ in length.");
        ref int position = ref MemoryMarshal.GetReference(index);
        ref float targetU = ref MemoryMarshal.GetReference(weightU);
        ref float targetV = ref MemoryMarshal.GetReference(weightV);
        for (int i = 0; i < weightU.Length; i++)
        {
            int p = Unsafe.Add(ref position, i);
            Unsafe.Add(ref targetU, i) = tableU[p];
            Unsafe.Add(ref targetV, i) = tableV[p];
        }
    }

    /// <summary>Adds the weights and the weighted values of one offset.</summary>
    private static void Accumulate(ReadOnlySpan<float> weight, ReadOnlySpan<float> value, Span<float> sumWeight, Span<float> sum)
    {
        int n = weight.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            for (; i <= n - Vector<float>.Count; i += Vector<float>.Count)
            {
                var w = Load(weight, i);
                Store(Load(sumWeight, i) + w, sumWeight, i);
                Store(Load(sum, i) + w * Load(value, i), sum, i);
            }
        }
        for (; i < n; i++)
        {
            sumWeight[i] += weight[i];
            sum[i] += weight[i] * value[i];
        }
    }

    /// <summary>Adds the weights and the weighted values of one offset for both planes with the same weights.</summary>
    private static void Accumulate(ReadOnlySpan<float> weight, ReadOnlySpan<float> valueU, ReadOnlySpan<float> valueV,
        Span<float> sumWeight, Span<float> sumU, Span<float> sumV)
    {
        int n = weight.Length, i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            for (; i <= n - Vector<float>.Count; i += Vector<float>.Count)
            {
                var w = Load(weight, i);
                Store(Load(sumWeight, i) + w, sumWeight, i);
                Store(Load(sumU, i) + w * Load(valueU, i), sumU, i);
                Store(Load(sumV, i) + w * Load(valueV, i), sumV, i);
            }
        }
        for (; i < n; i++)
        {
            sumWeight[i] += weight[i];
            sumU[i] += weight[i] * valueU[i];
            sumV[i] += weight[i] * valueV[i];
        }
    }

    private static void Divide(ReadOnlySpan<float> sum, ReadOnlySpan<float> sumWeight, Span<float> result)
    {
        for (int i = 0; i < result.Length; i++) result[i] = sum[i] / sumWeight[i];
    }

    // Loads and stores within the span: the loops above keep i + Count <= Length.
    private static Vector<float> Load(ReadOnlySpan<float> span, int i) =>
        Vector.LoadUnsafe(ref MemoryMarshal.GetReference(span), (nuint)i);

    private static void Store(Vector<float> value, Span<float> span, int i) =>
        value.StoreUnsafe(ref MemoryMarshal.GetReference(span), (nuint)i);

    /// <summary>The buffers of one thread for the tiles it filters, allocated once per pass and thread.</summary>
    private sealed class Workspace(int rows, int columns)
    {
        public float[] Difference { get; } = new float[columns + 2];
        public float[] Horizontal { get; } = new float[(rows + 2) * columns];
        public int[] Index { get; } = new int[columns];
        public float[] WeightU { get; } = new float[columns];
        public float[] WeightV { get; } = new float[columns];
        public float[] SumWeightU { get; } = new float[rows * columns];
        public float[] SumWeightV { get; } = new float[rows * columns];
        public float[] SumU { get; } = new float[rows * columns];
        public float[] SumV { get; } = new float[rows * columns];
    }
}
