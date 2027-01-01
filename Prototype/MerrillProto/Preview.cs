// Feasibility prototype - not production code.
//
// Renders small sRGB images from the raw data: the preview images that are
// embedded in the DNG. The conversion follows
// the Kalpanika X3F Tools (https://github.com/Kalpanika/x3f), Copyright (c)
// 2015 Roland Karlsson, Erik Karlsson, Mark Roden, BSD-style licence - see
// Prototype/THIRD-PARTY-NOTICES.txt.

namespace MerrillProto;

internal static class Preview
{
    /// <summary>
    /// Whole reduction factor for a wanted length of the longer side of the
    /// active area: the image becomes at most that long, or - with
    /// <paramref name="atLeast"/> - at least that long.
    /// </summary>
    public static int ReductionFor(RawImage image, ColorData color, int longSide, bool atLeast = false)
    {
        int width = image.Columns, height = image.Rows;
        if (color.ActiveArea is { } a) (width, height) = (a[3] - a[1], a[2] - a[0]);
        int longer = Math.Max(width, height);
        return Math.Max(1, atLeast ? longer / longSide : (longer + longSide - 1) / longSide);
    }

    /// <summary>
    /// Renders the active image area, reduced by a whole factor, as the camera
    /// does it: white balance, colour matrix and, unless switched off, the
    /// tone curve of the camera JPEG for each of red, green and blue.
    /// </summary>
    public static RgbImage Render(RawImage image, ColorData color, int reduction, SpatialGain? gain = null)
    {
        int top = 0, left = 0, bottom = image.Rows, right = image.Columns;
        if (color.ActiveArea is { } a) (top, left, bottom, right) = (a[0], a[1], a[2], a[3]);

        int width = (right - left) / reduction, height = (bottom - top) / reduction;

        // layer values -> white balance, scaled by the ISO factor -> XYZ -> linear sRGB
        double[] m = Mat3.Mul(Mat3.XyzToSrgb, color.BmtToXyz);
        double white = DngWriter.CameraToneCurve ? ToneCurve.WhiteLevel : 1.0;
        // The layers saturate at different levels after the white balance.
        // All are cut off at the lowest of these levels before the colour
        // conversion, as a raw converter does it; otherwise blown areas
        // would become magenta instead of white.
        double limit = color.Gain.Min() * color.IsoScaling;

        var rgb = new byte[width * height * 3];
        Parallel.For(0, height, y =>
        {
            Span<double> v = stackalloc double[3];
            for (int x = 0; x < width; x++)
            {
                v.Clear();
                for (int r = 0; r < reduction; r++)
                    for (int c = 0; c < reduction; c++)
                    {
                        int i = ((top + y * reduction + r) * image.Columns + left + x * reduction + c) * 3;
                        v[0] += image.Data[i]; v[1] += image.Data[i + 1]; v[2] += image.Data[i + 2];
                    }
                for (int k = 0; k < 3; k++)
                    v[k] = (v[k] / (reduction * reduction) - color.BlackLevel[k]) / (color.WhiteLevel[k] - color.BlackLevel[k]);

                if (gain is not null)
                {
                    double rowRelative = (top + (y + 0.5) * reduction) / image.Rows;
                    double columnRelative = (left + (x + 0.5) * reduction) / image.Columns;
                    for (int k = 0; k < 3; k++) v[k] *= gain.Tables[k].At(rowRelative, columnRelative);
                }
                for (int k = 0; k < 3; k++) v[k] = Math.Min(v[k] * color.Gain[k] * color.IsoScaling, limit);

                int o = (y * width + x) * 3;
                for (int k = 0; k < 3; k++)
                {
                    double linear = m[3 * k] * v[0] + m[3 * k + 1] * v[1] + m[3 * k + 2] * v[2];
                    rgb[o + k] = Encode(DngWriter.CameraToneCurve ? Curve(linear / white) : linear);
                }
            }
        });

        return new RgbImage(rgb, width, height);
    }

    // The tone curve of the camera JPEG: straight lines between its points.
    private static double Curve(double x)
    {
        float[] p = ToneCurve.Points;
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        int low = 0, high = p.Length / 2 - 1;
        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            if (p[2 * middle] <= x) low = middle; else high = middle;
        }
        return p[2 * low + 1] + (p[2 * high + 1] - p[2 * low + 1]) * (x - p[2 * low]) / (p[2 * high] - p[2 * low]);
    }

    private static byte Encode(double linear)
    {
        if (linear <= 0) return 0;
        if (linear >= 1) return 255;
        double srgb = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (byte)Math.Round(srgb * 255);
    }
}
