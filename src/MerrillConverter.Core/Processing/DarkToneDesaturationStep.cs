using MerrillConverter.Core.Colour;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Step 7 of the conversion: desaturation of dark tones (SRS-PRC-019 to
/// SRS-PRC-021, SRS-PRC-024). The conversion calls it only when the option
/// is switched on.
/// </summary>
/// <remarks>
/// <para>
/// Details that the SRS leaves open follow the prototype:
/// </para>
/// <list type="bullet">
/// <item>The blocks start at the top left corner of the active area; blocks
/// at the right and bottom edge may be smaller. The level of a block uses the
/// mean of its pixels and the border correction at the point 2 pixels right
/// of and below its top left corner, also for a smaller block.</item>
/// <item>The level of a block and the share of a block are kept as 32-bit
/// floating-point numbers; the mean of the levels is computed from them.</item>
/// <item>The centre of block <c>b</c> lies at pixel position
/// <c>4 * b + 1.5</c>. A pixel at <c>p</c> lies at
/// <c>(p + 0.5) / 4 - 0.5</c> in block units, limited to the first and the
/// last block centre; the share is interpolated between the four block
/// centres around it.</item>
/// <item>The border correction of a pixel is taken at its centre.</item>
/// <item>The result is rounded half to even and limited to 0 to 65535.</item>
/// </list>
/// <para>
/// Each pass works row-parallel; every row writes only its own pixels, so
/// the result does not depend on the number of threads.
/// </para>
/// </remarks>
public static class DarkToneDesaturationStep
{
    private const int BlockSize = 4;

    /// <summary>Level from which a block keeps all its colour (SRS-PRC-020).</summary>
    private const double FullColorLevel = 0.115;

    /// <summary>Share of the colour lost per halving of the level (SRS-PRC-020).</summary>
    private const double LossPerStop = 0.16;

    /// <summary>Smallest share of the colour that is kept (SRS-PRC-020).</summary>
    private const double MinimumShare = 0.35;

    /// <summary>Share from which a pixel stays unchanged (SRS-PRC-021).</summary>
    private const double UnchangedShare = 0.999;

    /// <summary>Moves the layer values of dark pixels of the active area towards the grey of the same brightness.</summary>
    /// <param name="image">The stored image, changed in place inside <paramref name="activeArea"/>.</param>
    /// <param name="levels">Black and white level in the steps of the values of <paramref name="image"/>.</param>
    /// <param name="colorValues">White balance gains, matrix <c>M</c> and ISO scaling of the shot.</param>
    /// <param name="activeArea">The active area; it must lie in the stored image.</param>
    /// <param name="borderCorrection">The border correction tables, or null when they are not available (SRS-PRC-014).</param>
    /// <param name="context">The context of the conversion; the cancellation signal is checked once per row.</param>
    /// <exception cref="ArgumentException">The active area does not lie in the stored image.</exception>
    public static void Apply(RawImage image, BlackAndWhiteLevel levels, ColorValues colorValues, PixelRectangle activeArea,
        BorderCorrectionTables? borderCorrection, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var values = DesaturationValues.Create(image, levels, colorValues, activeArea, nameof(activeArea));

        int blockColumns = (activeArea.Width + BlockSize - 1) / BlockSize;
        int blockRows = (activeArea.Height + BlockSize - 1) / BlockSize;
        float[] blockLevels = ComputeBlockLevels(image, values, colorValues.IsoScaling, activeArea, borderCorrection,
            blockColumns, blockRows, context);
        float[] blockShares = ComputeBlockShares(blockLevels, blockColumns, blockRows, context);
        Desaturate(image, values, activeArea, borderCorrection, blockShares, blockColumns, blockRows, context);
    }

    /// <summary>The level of each block (SRS-PRC-019), row by row.</summary>
    private static float[] ComputeBlockLevels(RawImage image, DesaturationValues values, double isoScaling,
        PixelRectangle area, BorderCorrectionTables? borderCorrection, int blockColumns, int blockRows, StepContext context)
    {
        var levels = new float[blockColumns * blockRows];
        ushort[] data = image.Data;
        double[] black = values.Black, scale = values.Scale, weight = values.Weight;

        Parallel.For(0, blockRows, context.ParallelOptions, blockRow =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            int firstRow = blockRow * BlockSize, endRow = Math.Min(area.Height, firstRow + BlockSize);
            double relativeY = (area.Top + (blockRow * BlockSize + BlockSize / 2.0)) / image.Height;
            for (int blockColumn = 0; blockColumn < blockColumns; blockColumn++)
            {
                int firstColumn = blockColumn * BlockSize, endColumn = Math.Min(area.Width, firstColumn + BlockSize);
                long sum0 = 0, sum1 = 0, sum2 = 0;
                int count = 0;
                for (int row = firstRow; row < endRow; row++)
                {
                    int i = ((area.Top + row) * image.Width + area.Left + firstColumn) * 3;
                    for (int column = firstColumn; column < endColumn; column++, count++, i += 3)
                    {
                        sum0 += data[i];
                        sum1 += data[i + 1];
                        sum2 += data[i + 2];
                    }
                }

                double relativeX = (area.Left + (blockColumn * BlockSize + BlockSize / 2.0)) / image.Width;
                double y = 0;
                y += weight[0] * ((double)sum0 / count - black[0]) * scale[0] *
                     DesaturationValues.BorderCorrection(borderCorrection, 0, relativeX, relativeY);
                y += weight[1] * ((double)sum1 / count - black[1]) * scale[1] *
                     DesaturationValues.BorderCorrection(borderCorrection, 1, relativeX, relativeY);
                y += weight[2] * ((double)sum2 / count - black[2]) * scale[2] *
                     DesaturationValues.BorderCorrection(borderCorrection, 2, relativeX, relativeY);
                levels[blockRow * blockColumns + blockColumn] = (float)(y * isoScaling);
            }
        });
        return levels;
    }

    /// <summary>The share of the colour of each block (SRS-PRC-020), from the mean level of the up to 3 x 3 blocks around it.</summary>
    private static float[] ComputeBlockShares(float[] levels, int blockColumns, int blockRows, StepContext context)
    {
        var shares = new float[levels.Length];
        Parallel.For(0, blockRows, context.ParallelOptions, blockRow =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            int firstRow = Math.Max(0, blockRow - 1), lastRow = Math.Min(blockRows - 1, blockRow + 1);
            for (int blockColumn = 0; blockColumn < blockColumns; blockColumn++)
            {
                int firstColumn = Math.Max(0, blockColumn - 1), lastColumn = Math.Min(blockColumns - 1, blockColumn + 1);
                double sum = 0;
                int count = 0;
                for (int row = firstRow; row <= lastRow; row++)
                    for (int column = firstColumn; column <= lastColumn; column++, count++)
                        sum += levels[row * blockColumns + column];
                double mean = sum / count;
                shares[blockRow * blockColumns + blockColumn] = mean <= 0
                    ? (float)MinimumShare
                    : (float)Math.Clamp(1 + LossPerStop * Math.Log2(mean / FullColorLevel), MinimumShare, 1);
            }
        });
        return shares;
    }

    /// <summary>Interpolates the share of each pixel and moves its values towards its brightness (SRS-PRC-021, SRS-PRC-024).</summary>
    private static void Desaturate(RawImage image, DesaturationValues values, PixelRectangle area,
        BorderCorrectionTables? borderCorrection, float[] shares, int blockColumns, int blockRows, StepContext context)
    {
        // Position of each column between the block centres; the same for every row.
        var leftBlock = new int[area.Width];
        var rightBlock = new int[area.Width];
        var columnWeight = new double[area.Width];
        for (int column = 0; column < area.Width; column++)
        {
            double position = Math.Clamp((column + 0.5) / BlockSize - 0.5, 0, blockColumns - 1);
            leftBlock[column] = (int)position;
            rightBlock[column] = Math.Min(leftBlock[column] + 1, blockColumns - 1);
            columnWeight[column] = position - leftBlock[column];
        }

        AreaBorderCorrection[] corrections = AreaBorderCorrection.ForLayers(borderCorrection, area, image.Width, image.Height);
        ushort[] data = image.Data;
        double[] black = values.Black, scale = values.Scale, weight = values.Weight;

        Parallel.For(0, area.Height, context.ParallelOptions, row =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            double position = Math.Clamp((row + 0.5) / BlockSize - 0.5, 0, blockRows - 1);
            int upperBlock = (int)position, lowerBlock = Math.Min(upperBlock + 1, blockRows - 1);
            double ty = position - upperBlock;
            int upper = upperBlock * blockColumns, lower = lowerBlock * blockColumns;
            var correction0 = corrections[0].GetRow(row);
            var correction1 = corrections[1].GetRow(row);
            var correction2 = corrections[2].GetRow(row);

            for (int column = 0; column < area.Width; column++)
            {
                int x0 = leftBlock[column], x1 = rightBlock[column];
                double tx = columnWeight[column];
                double share =
                    (1 - ty) * ((1 - tx) * shares[upper + x0] + tx * shares[upper + x1]) +
                    ty * ((1 - tx) * shares[lower + x0] + tx * shares[lower + x1]);
                if (share >= UnchangedShare) continue;

                int i = ((area.Top + row) * image.Width + area.Left + column) * 3;
                double factor0 = scale[0] * correction0[column];
                double factor1 = scale[1] * correction1[column];
                double factor2 = scale[2] * correction2[column];
                double value0 = (data[i] - black[0]) * factor0;
                double value1 = (data[i + 1] - black[1]) * factor1;
                double value2 = (data[i + 2] - black[2]) * factor2;
                double y = 0;
                y += weight[0] * value0;
                y += weight[1] * value1;
                y += weight[2] * value2;

                data[i] = Store(y + share * (value0 - y), factor0, black[0]);
                data[i + 1] = Store(y + share * (value1 - y), factor1, black[1]);
                data[i + 2] = Store(y + share * (value2 - y), factor2, black[2]);
            }
        });
    }

    /// <summary>A white-balanced, border-corrected value as a stored layer value, rounded half to even.</summary>
    private static ushort Store(double value, double factor, double black) =>
        (ushort)Math.Clamp(Math.Round(value / factor + black), 0, ushort.MaxValue);
}
