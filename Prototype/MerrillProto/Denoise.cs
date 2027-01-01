// Feasibility prototype - not production code.
//
// Colour noise reduction. The sequence of steps, the colour difference
// channels and the strengths follow the Kalpanika X3F Tools
// (https://github.com/Kalpanika/x3f, src/x3f_denoise.cpp and
// src/x3f_denoise_utils.cpp), Copyright (c) 2015 Roland Karlsson,
// Erik Karlsson, Mark Roden, BSD-style licence - see
// Prototype/THIRD-PARTY-NOTICES.txt.
//
// The Kalpanika X3F Tools call OpenCV for the non-local means filter, the
// median filter and the resizing. Those are written anew here; small
// differences to OpenCV's results are possible.

using System.Diagnostics;
using System.Numerics;

namespace MerrillProto;

internal static class Denoise
{
    /// <summary>Filter strength "h" of the Kalpanika X3F Tools for Merrill sensors.</summary>
    public static double Strength { get; set; } = 100;

    /// <summary>
    /// The result is stored with this factor, so that the smoothed colour is
    /// not rounded back to the coarse steps of the 12-bit raw values.
    /// </summary>
    private const int OutputScale = 4;

    // The strengths refer to data scaled to 14 bits, as in the Kalpanika X3F Tools.
    private const double IntermediateUnit = 16383;

    /// <summary>
    /// Smooths the colour of the active area and leaves the brightness as it
    /// is. Rescales the image data and the levels in <paramref name="color"/>.
    /// </summary>
    public static string Apply(RawImage image, ColorData color)
    {
        var watch = Stopwatch.StartNew();
        int top = color.ActiveArea?[0] ?? 0, left = color.ActiveArea?[1] ?? 0;
        int width = (color.ActiveArea?[3] ?? image.Columns) - left;
        int height = (color.ActiveArea?[2] ?? image.Rows) - top;
        var data = image.Data;

        // Scale of each layer: white-balanced, so that grey has no colour
        // difference, and 14 bits wide.
        double maxGain = color.Gain.Max();
        var scale = new double[3];
        double bias = 0;
        for (int k = 0; k < 3; k++)
        {
            double range = color.WhiteLevel[k] - color.BlackLevel[k];
            bias = Math.Max(bias, 4.0 * color.BlackDeviation[k] * color.Gain[k] / maxGain * IntermediateUnit / range);
        }
        for (int k = 0; k < 3; k++)
            scale[k] = color.Gain[k] / maxGain * (IntermediateUnit - bias) / (color.WhiteLevel[k] - color.BlackLevel[k]);

        // Brightness and two colour differences.
        var y = new float[width * height];
        var u = new float[width * height];
        var v = new float[width * height];
        Parallel.For(0, height, row =>
        {
            int i = ((top + row) * image.Columns + left) * 3, o = row * width;
            for (int x = 0; x < width; x++, i += 3, o++)
            {
                double b = (data[i] - color.BlackLevel[0]) * scale[0];
                double m = (data[i + 1] - color.BlackLevel[1]) * scale[1];
                double t = (data[i + 2] - color.BlackLevel[2]) * scale[2];
                y[o] = (float)((b + m + t) / 3);
                u[o] = (float)(2 * b - 2 * t);
                v[o] = (float)(b - 2 * m + t);
            }
        });

        NonLocalMeans(y, u, v, width, height, radius: 5, Strength, Strength);
        v = Median3x3(v, width, height);

        // Coarse colour blotches: the same filter on a quarter-size copy;
        // what it removes there is subtracted from the full-size image.
        bool lowFrequency = width % 4 == 0 && height % 4 == 0;
        if (lowFrequency)
        {
            int sw = width / 4, sh = height / 4;
            float[] sy = Reduce4(y, width, height), su = Reduce4(u, width, height), sv = Reduce4(v, width, height);
            float[] du = (float[])su.Clone(), dv = (float[])sv.Clone();
            NonLocalMeans(sy, du, dv, sw, sh, radius: 10, Strength / 8, Strength / 4);
            for (int i = 0; i < du.Length; i++) { du[i] = su[i] - du[i]; dv[i] = sv[i] - dv[i]; }
            SubtractEnlarged4(u, du, sw, sh);
            SubtractEnlarged4(v, dv, sw, sh);
        }

        // Back to layer values, stored with a finer step.
        Parallel.For(0, image.Rows, row =>
        {
            bool activeRow = row >= top && row < top + height;
            int i = row * image.Columns * 3;
            for (int col = 0; col < image.Columns; col++, i += 3)
            {
                if (activeRow && col >= left && col < left + width)
                {
                    int o = (row - top) * width + col - left;
                    double b = y[o] + u[o] / 4 + v[o] / 6;
                    double m = y[o] - v[o] / 3;
                    double t = y[o] - u[o] / 4 + v[o] / 6;
                    data[i] = ToStored(b / scale[0] + color.BlackLevel[0]);
                    data[i + 1] = ToStored(m / scale[1] + color.BlackLevel[1]);
                    data[i + 2] = ToStored(t / scale[2] + color.BlackLevel[2]);
                }
                else
                {
                    for (int k = 0; k < 3; k++) data[i + k] = (ushort)Math.Min(65535, data[i + k] * OutputScale);
                }
            }
        });
        for (int k = 0; k < 3; k++)
        {
            color.BlackLevel[k] *= OutputScale;
            color.BlackDeviation[k] *= OutputScale;
            color.WhiteLevel[k] *= OutputScale;
        }

        return $"colour only, strength {Strength:0.#}{(lowFrequency ? "" : ", without the coarse pass")}, " +
               $"{watch.ElapsedMilliseconds} ms";
    }

    private static ushort ToStored(double value) =>
        (ushort)Math.Clamp(Math.Round(value * OutputScale), 0, 65535);

    /// <summary>
    /// Non-local means on the two colour difference planes. Each pixel becomes
    /// the weighted mean of the pixels in its surroundings; the weight falls
    /// with the difference of the 3x3 neighbourhoods in all three planes.
    /// </summary>
    private static void NonLocalMeans(float[] y, float[] u, float[] v, int width, int height,
                                      int radius, double strengthU, double strengthV)
    {
        int pad = radius + 1, paddedWidth = width + 2 * pad;
        float[] py = Pad(y, width, height, pad), pu = Pad(u, width, height, pad), pv = Pad(v, width, height, pad);

        // Weight by the sum of the differences over the 3x3 neighbourhood and
        // the three planes. Weights below 0.001 count as zero.
        int tableLength = (int)(9 * 4.6 * Math.Max(strengthU, strengthV)) + 2;
        float[] weightU = WeightTable(strengthU, tableLength), weightV = WeightTable(strengthV, tableLength);

        const int Strip = 32;
        Parallel.For(0, (height + Strip - 1) / Strip, strip =>
        {
            int firstRow = strip * Strip, rows = Math.Min(height, firstRow + Strip) - firstRow;
            var sumWeightU = new float[rows * width];
            var sumWeightV = new float[rows * width];
            var sumU = new float[rows * width];
            var sumV = new float[rows * width];
            var difference = new float[width + 2];
            float[][] rowSums = [new float[width], new float[width], new float[width]];
            int step = Vector<float>.Count;

            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                    for (int row = firstRow - 1; row <= firstRow + rows; row++)
                    {
                        // Differences of this row to the shifted image, from column -1 to width.
                        int p = (row + pad) * paddedWidth + pad - 1, q = p + dy * paddedWidth + dx;
                        int n = width + 2, i = 0;
                        for (; i <= n - step; i += step)
                        {
                            var sum = Vector.Abs(new Vector<float>(py, p + i) - new Vector<float>(py, q + i))
                                      + Vector.Abs(new Vector<float>(pu, p + i) - new Vector<float>(pu, q + i))
                                      + Vector.Abs(new Vector<float>(pv, p + i) - new Vector<float>(pv, q + i));
                            sum.CopyTo(difference, i);
                        }
                        for (; i < n; i++)
                            difference[i] = Math.Abs(py[p + i] - py[q + i]) + Math.Abs(pu[p + i] - pu[q + i]) +
                                            Math.Abs(pv[p + i] - pv[q + i]);

                        // Sums over three columns; three such rows give the 3x3 sum.
                        float[] current = rowSums[(row - firstRow + 1) % 3];
                        for (i = 0; i <= width - step; i += step)
                            (new Vector<float>(difference, i) + new Vector<float>(difference, i + 1) +
                             new Vector<float>(difference, i + 2)).CopyTo(current, i);
                        for (; i < width; i++) current[i] = difference[i] + difference[i + 1] + difference[i + 2];

                        if (row < firstRow + 1) continue;

                        int centre = row - 1, o = (centre - firstRow) * width;
                        int source = (centre + pad + dy) * paddedWidth + pad + dx;
                        float[] a = rowSums[0], b = rowSums[1], c = rowSums[2];
                        for (int x = 0; x < width; x++)
                        {
                            int index = (int)(a[x] + b[x] + c[x]);
                            if (index >= tableLength) continue;
                            float wu = weightU[index], wv = weightV[index];
                            sumWeightU[o + x] += wu;
                            sumU[o + x] += wu * pu[source + x];
                            sumWeightV[o + x] += wv;
                            sumV[o + x] += wv * pv[source + x];
                        }
                    }

            // The pixel itself always has weight 1, so the sums are never zero.
            int target = firstRow * width;
            for (int i = 0; i < rows * width; i++)
            {
                u[target + i] = sumU[i] / sumWeightU[i];
                v[target + i] = sumV[i] / sumWeightV[i];
            }
        });
    }

    private static float[] WeightTable(double strength, int length)
    {
        var table = new float[length];
        for (int i = 0; i < length; i++)
        {
            double distance = i / 9.0;
            double weight = Math.Exp(-distance * distance / (strength * strength * 3));
            table[i] = weight < 0.001 ? 0 : (float)weight;
        }
        return table;
    }

    /// <summary>Adds a mirrored border (without repeating the edge pixel).</summary>
    private static float[] Pad(float[] plane, int width, int height, int pad)
    {
        int paddedWidth = width + 2 * pad;
        var result = new float[paddedWidth * (height + 2 * pad)];
        Parallel.For(-pad, height + pad, row =>
        {
            int sourceRow = row < 0 ? -row : row >= height ? 2 * height - 2 - row : row;
            int target = (row + pad) * paddedWidth;
            for (int col = -pad; col < width + pad; col++)
            {
                int sourceCol = col < 0 ? -col : col >= width ? 2 * width - 2 - col : col;
                result[target + col + pad] = plane[sourceRow * width + sourceCol];
            }
        });
        return result;
    }

    /// <summary>Median of each pixel and its eight neighbours.</summary>
    private static float[] Median3x3(float[] plane, int width, int height)
    {
        var result = new float[plane.Length];
        Parallel.For(0, height, row =>
        {
            Span<float> w = stackalloc float[9];
            int r0 = Math.Max(row - 1, 0) * width, r1 = row * width, r2 = Math.Min(row + 1, height - 1) * width;
            for (int x = 0; x < width; x++)
            {
                int xl = Math.Max(x - 1, 0), xr = Math.Min(x + 1, width - 1);
                w[0] = plane[r0 + xl]; w[1] = plane[r0 + x]; w[2] = plane[r0 + xr];
                w[3] = plane[r1 + xl]; w[4] = plane[r1 + x]; w[5] = plane[r1 + xr];
                w[6] = plane[r2 + xl]; w[7] = plane[r2 + x]; w[8] = plane[r2 + xr];
                // Sorting network for the median of nine values.
                Sort(ref w[1], ref w[2]); Sort(ref w[4], ref w[5]); Sort(ref w[7], ref w[8]);
                Sort(ref w[0], ref w[1]); Sort(ref w[3], ref w[4]); Sort(ref w[6], ref w[7]);
                Sort(ref w[1], ref w[2]); Sort(ref w[4], ref w[5]); Sort(ref w[7], ref w[8]);
                Sort(ref w[0], ref w[3]); Sort(ref w[5], ref w[8]); Sort(ref w[4], ref w[7]);
                Sort(ref w[3], ref w[6]); Sort(ref w[1], ref w[4]); Sort(ref w[2], ref w[5]);
                Sort(ref w[4], ref w[7]); Sort(ref w[4], ref w[2]); Sort(ref w[6], ref w[4]);
                Sort(ref w[4], ref w[2]);
                result[r1 + x] = w[4];
            }
        });
        return result;

        static void Sort(ref float low, ref float high)
        {
            if (low > high) (low, high) = (high, low);
        }
    }

    /// <summary>Quarter-size copy: mean of each 4x4 block.</summary>
    private static float[] Reduce4(float[] plane, int width, int height)
    {
        int sw = width / 4, sh = height / 4;
        var result = new float[sw * sh];
        Parallel.For(0, sh, row =>
        {
            for (int x = 0; x < sw; x++)
            {
                float sum = 0;
                for (int dy = 0; dy < 4; dy++)
                {
                    int i = (row * 4 + dy) * width + x * 4;
                    sum += plane[i] + plane[i + 1] + plane[i + 2] + plane[i + 3];
                }
                result[row * sw + x] = sum / 16;
            }
        });
        return result;
    }

    /// <summary>
    /// Enlarges a quarter-size plane by cubic interpolation and subtracts it
    /// from the full-size plane.
    /// </summary>
    private static void SubtractEnlarged4(float[] plane, float[] small, int sw, int sh)
    {
        int width = sw * 4, height = sh * 4;

        // Position of the four full-size pixels inside a quarter-size pixel
        // and the weights of the four nearest quarter-size pixels.
        var offset = new int[4];
        var weights = new float[4][];
        for (int phase = 0; phase < 4; phase++)
        {
            double position = (phase + 0.5) / 4 - 0.5;
            offset[phase] = (int)Math.Floor(position);
            double t = position - offset[phase];
            const double A = -0.75;
            double w0 = ((A * (t + 1) - 5 * A) * (t + 1) + 8 * A) * (t + 1) - 4 * A;
            double w1 = ((A + 2) * t - (A + 3)) * t * t + 1;
            double w2 = ((A + 2) * (1 - t) - (A + 3)) * (1 - t) * (1 - t) + 1;
            weights[phase] = [(float)w0, (float)w1, (float)w2, (float)(1 - w0 - w1 - w2)];
        }

        // Columns first, then rows.
        var wide = new float[width * sh];
        Parallel.For(0, sh, row =>
        {
            for (int x = 0; x < width; x++)
            {
                int first = x / 4 + offset[x % 4] - 1;
                float[] w = weights[x % 4];
                float sum = 0;
                for (int k = 0; k < 4; k++) sum += w[k] * small[row * sw + Math.Clamp(first + k, 0, sw - 1)];
                wide[row * width + x] = sum;
            }
        });
        Parallel.For(0, height, row =>
        {
            int first = row / 4 + offset[row % 4] - 1;
            float[] w = weights[row % 4];
            int r0 = Math.Clamp(first, 0, sh - 1) * width, r1 = Math.Clamp(first + 1, 0, sh - 1) * width;
            int r2 = Math.Clamp(first + 2, 0, sh - 1) * width, r3 = Math.Clamp(first + 3, 0, sh - 1) * width;
            for (int x = 0; x < width; x++)
                plane[row * width + x] -= w[0] * wide[r0 + x] + w[1] * wide[r1 + x] + w[2] * wide[r2 + x] + w[3] * wide[r3 + x];
        });
    }
}
