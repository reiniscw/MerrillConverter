using MerrillConverter.Core.Histogram;
using MerrillConverter.Core.Tests.Colour;
using MerrillConverter.Core.Tests.Preview;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// TC-F-19 (WP-11.2): the histogram of every test file against a simple
/// computation that follows section 3.14 of the SRS pixel by pixel. It takes
/// the camera data itself and uses none of the steps of the library.
/// </summary>
public class HistogramFileTests
{
    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_19_Histogram_AgreesWithTheSimpleComputation(string testFile)
    {
        string path = TestFiles.Require(testFile);
        var (expected, saturated, pixels) = Simple(X3fReader.Read(path, TestContext.Current.CancellationToken));

        RawHistogram histogram = HistogramCalculator.Compute(path, TestContext.Current.CancellationToken);

        IReadOnlyList<long>[] curves = [histogram.Brightness, histogram.Red, histogram.Green, histogram.Blue];
        for (int curve = 0; curve < 4; curve++)
        {
            long difference = expected[curve].Zip(curves[curve], (a, b) => Math.Abs(a - b)).Sum();
            Assert.True(difference <= pixels / 10000, $"Curve {curve}: the classes differ by {difference} of {pixels} pixels.");
            Assert.True(expected[curve].Sum() > pixels / 2, $"Curve {curve} holds only {expected[curve].Sum()} of {pixels} pixels.");
        }
        Assert.Equal((double)saturated / pixels, histogram.SaturatedShare);
        TestContext.Current.SendDiagnosticMessage($"{testFile}: {histogram.SaturatedShare:P3} saturated.");
    }

    private static (long[][] Curves, long Saturated, long Pixels) Simple(X3fContent content)
    {
        CameraData camera = content.CameraData;
        ushort[] data = content.RawImage.Data;
        int width = content.RawImage.Width, height = content.RawImage.Height;
        IReadOnlyList<long> Integers(string name) => camera.Matrices[name].Integers;

        // The areas are given in sensor coordinates, the last column and row included.
        long left = Integers("KeepImageArea")[0], top = Integers("KeepImageArea")[1];

        // Black level: the mean over the light-shielded areas.
        var sums = new double[3];
        long count = 0;
        void Add(long x0, long y0, long x1, long y1)
        {
            for (long y = y0 - top; y <= y1 - top; y++)
                for (long x = x0 - left; x <= x1 - left; x++, count++)
                    for (int k = 0; k < 3; k++) sums[k] += data[(y * width + x) * 3 + k];
        }
        foreach (string name in new[] { "DarkShieldTop", "DarkShieldBottom" })
        {
            var area = Integers(name);
            if (area[0] >= left && area[1] >= top && area[2] - left < width && area[3] - top < height) Add(area[0], area[1], area[2], area[3]);
        }
        var columns = Integers("DarkShieldColRange");
        Add(columns[0], top, columns[1], top + height - 1);
        double[] black = [.. sums.Select(sum => sum / count)];
        double white = Math.Pow(2, Integers("ImageDepth")[0]) - 1;

        // Listed saturated pixels: pairs of the pixels to skip and the saturated pixels that follow.
        string[] lists = ["SatMapR", "SatMapG", "SatMapB"];
        for (int k = 0; k < 3; k++)
        {
            if (!camera.Matrices.TryGetValue(lists[k], out var list)) continue;
            long position = 0;
            for (int i = 0; i + 1 < list.Integers.Count; i += 2)
            {
                position += list.Integers[i];
                for (long n = 0; n < list.Integers[i + 1]; n++, position++)
                    if (data[position * 3 + k] >= black[k] + 0.9 * (white - black[k])) data[position * 3 + k] = (ushort)white;
            }
        }

        // Colour values, without the matrix of the colour mode.
        double[] gains = [.. camera.GetFloatsForWhiteBalance("WhiteBalanceGains", content.Header.WhiteBalance, 3)!];
        foreach (string factor in new[] { "SensorAdjustmentGainFact", "TempGainFact", "FNumberGainFact" })
            if (camera.Matrices.TryGetValue(factor, out var values))
                for (int k = 0; k < 3; k++) gains[k] *= values.Floats[k];
        double iso = camera.Matrices["CaptureISO"].Floats[0] / camera.Matrices["SensorISO"].Floats[0];
        double[] space = content.Properties["COLORSPACE"] == "AdobeRGB"
            ? [0.57667, 0.18556, 0.18823, 0.29734, 0.62736, 0.07529, 0.02703, 0.07069, 0.99134]
            : ColorValuesStepTests.SrgbToXyz;
        double[] m = ColorValuesStepTests.Multiply(space, camera.GetFloatsForWhiteBalance("WhiteBalanceColorCorrections", content.Header.WhiteBalance, 9)!);

        long[][] curves = [new long[110], new long[110], new long[110], new long[110]];
        long saturated = 0, pixels = 0;
        var active = Integers("ActiveImageArea");
        for (long y = active[1] - top; y <= active[3] - top; y++)
            for (long x = active[0] - left; x <= active[2] - left; x++, pixels++)
            {
                long i = (y * width + x) * 3;
                if (data[i] >= white || data[i + 1] >= white || data[i + 2] >= white) saturated++;
                double b = (data[i] - black[0]) / (white - black[0]) * gains[0], c = (data[i + 1] - black[1]) / (white - black[1]) * gains[1],
                    d = (data[i + 2] - black[2]) / (white - black[2]) * gains[2];
                double xx = m[0] * b + m[1] * c + m[2] * d, yy = m[3] * b + m[4] * c + m[5] * d, zz = m[6] * b + m[7] * c + m[8] * d;
                double[] s = PreviewTestData.XyzToSrgb;
                Count(curves[0], yy);
                Count(curves[1], s[0] * xx + s[1] * yy + s[2] * zz);
                Count(curves[2], s[3] * xx + s[4] * yy + s[5] * zz);
                Count(curves[3], s[6] * xx + s[7] * yy + s[8] * zz);
            }
        return (curves, saturated, pixels);

        void Count(long[] curve, double value)
        {
            value *= iso / 0.6;
            if (value <= 0) return;
            double position = 10 * (Math.Log2(value) + 8);
            if (position >= 0 && position < 110) curve[(int)position]++;
        }
    }
}
