using System.Globalization;
using System.Text.RegularExpressions;
using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Tests.Files;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Colour;

/// <summary>
/// The computed values of the colour profile and the tone curve (WP-2.4). The
/// DNG writer tests the fields it writes from them in its parts of TC-U-34
/// and TC-U-35.
/// </summary>
public class ColorProfileStepTests
{
    /// <summary>Bradford adaptation from D65 to D50, the values of the prototype.</summary>
    private static readonly double[] BradfordD65ToD50 =
    [
        +1.0478112, +0.0228866, -0.0501270,
        +0.0295424, +0.9904844, -0.0170491,
        -0.0092345, +0.0150436, +0.7521316,
    ];

    private static readonly double[] Gains = [1.8, 1.25, 2.4];
    private static readonly double[] OvercastGains = [1.6, 1.3, 2.1];
    private static readonly double[] CameraToXyz = [0.45, 0.35, 0.15, 0.22, 0.70, 0.08, 0.02, 0.10, 0.95];

    private static StepContext NewContext() => new(TestContext.Current.CancellationToken);

    private static void AssertValues(IReadOnlyList<double> expected, IReadOnlyList<double> actual, double tolerance = 1e-12)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++) Assert.Equal(expected[i], actual[i], tolerance);
    }

    [Fact]
    public void TC_U_34_ComputedValues_ForConstructedGainsAndMatrices()
    {
        var profile = ColorProfileStep.Compute(new ColorValues(Gains, OvercastGains, CameraToXyz, 2.0), true, NewContext());

        AssertValues([1 / 1.8, 1 / 1.25, 1 / 2.4], profile.AsShotNeutral);
        AssertValues([1, 0, 0, 0, 1, 0, 0, 0, 1], ColorValuesStepTests.Multiply(profile.Main.ColorMatrix1, CameraToXyz));
        AssertValues(ColorValuesStepTests.Multiply(BradfordD65ToD50, CameraToXyz), profile.Main.ForwardMatrix1);
        AssertValues([1 / 1.6, 0, 0, 0, 1 / 1.3, 0, 0, 0, 1 / 2.1], profile.CameraCalibration1);
        // S = 2, smallest gain 1.25.
        Assert.Equal(Math.Log2(2.0 * 1.25 / 0.6), profile.BaselineExposure, 1e-12);
    }

    [Fact]
    public void TC_U_34_ComputedValues_FromCameraData_IncludeTheGainFactors()
    {
        var values = ColorValuesStep.Compute(ColorValuesStepTests.Data(), new X3fHeader(3, 0, 0, "Auto", "Vivid"), PropertyList.Empty, false, NewContext());

        var profile = ColorProfileStep.Compute(values, true, NewContext());

        // Gains of "Overcast" 1.4, 1.1, 1.9 with the factors 1.1, 1.1, 1.1; 1, 1.02, 1.05; 0.9, 0.95, 1.
        AssertValues([1 / (1.4 * 1.1 * 0.9), 0, 0, 0, 1 / (1.1 * 1.1 * 1.02 * 0.95), 0, 0, 0, 1 / (1.9 * 1.1 * 1.05)], profile.CameraCalibration1);
        AssertValues([1 / (1.5 * 1.1 * 0.9), 1 / (1.0 * 1.1 * 1.02 * 0.95), 1 / (2.0 * 1.1 * 1.05)], profile.AsShotNeutral);
        AssertValues([1, 0, 0, 0, 1, 0, 0, 0, 1], ColorValuesStepTests.Multiply(profile.Main.ColorMatrix1, values.CameraToXyz));
        // ISO scaling 4, smallest gain that of the second layer.
        Assert.Equal(Math.Log2(4 * (1.0 * 1.1 * 1.02 * 0.95) / 0.6), profile.BaselineExposure, 1e-12);
    }

    [Fact]
    public void TC_U_34_ComputedValues_WhiteOfTheShotMapsToD50()
    {
        // The white of the shot (all white-balanced layer values equal) is grey
        // in sRGB with the matrix of the prototype, so ForwardMatrix1 maps it to
        // the white point D50 (DNG specification).
        double[] colorMatrix = [1, 0, 0, 0, 1, 0, 0, 0, 1];
        var values = new ColorValues(Gains, OvercastGains, ColorValuesStepTests.Multiply(ColorValuesStepTests.SrgbToXyz, colorMatrix), 1.0);

        var forward = ColorProfileStep.Compute(values, true, NewContext()).Main.ForwardMatrix1;

        double[] white = [forward[0] + forward[1] + forward[2], forward[3] + forward[4] + forward[5], forward[6] + forward[7] + forward[8]];
        AssertValues([0.9642, 1.0, 0.8251], white, 2e-3);
    }

    [Fact]
    public void ColorProfile_MatrixThatCannotBeInverted_FailsWithColorMatrixMissing()
    {
        var values = new ColorValues(Gains, OvercastGains, [1, 2, 3, 2, 4, 6, 0, 0, 1], 1.0);
        var exception = Assert.Throws<ConversionException>(() => ColorProfileStep.Compute(values, true, NewContext()));
        Assert.Equal(CauseCode.ColorMatrixMissing, exception.Cause);
    }

    [Fact]
    public void TC_U_35_ComputedValues_ToneCurveEqualsAppendixAOfTheSrs()
    {
        var expected = ReadAppendixA();

        Assert.Equal(50, expected.Count);
        Assert.Equal(expected, ToneCurve.Points);
        Assert.Equal(0.6, ToneCurve.CameraWhite);
    }

    /// <summary>The points of the table of appendix A of the SRS, read row by row.</summary>
    private static List<ToneCurvePoint> ReadAppendixA()
    {
        string root = TestFiles.RepositoryRoot ?? throw new InvalidOperationException("MerrillConverter.slnx was not found.");
        string[] lines = File.ReadAllLines(Path.Combine(root, "Documentation", "SRS.md"));
        int start = Array.FindIndex(lines, line => line.StartsWith("## Appendix A", StringComparison.Ordinal));
        Assert.True(start >= 0, "Appendix A was not found in the SRS.");

        var points = new List<ToneCurvePoint>();
        foreach (string line in lines.Skip(start + 1).TakeWhile(line => !line.StartsWith("## ", StringComparison.Ordinal)))
        {
            if (!line.StartsWith("| 0.", StringComparison.Ordinal) && !line.StartsWith("| 1.", StringComparison.Ordinal)) continue;
            var numbers = Regex.Matches(line, @"\d+\.\d+").Select(match => float.Parse(match.Value, CultureInfo.InvariantCulture)).ToList();
            Assert.Equal(10, numbers.Count);
            for (int i = 0; i < numbers.Count; i += 2) points.Add(new ToneCurvePoint(numbers[i], numbers[i + 1]));
        }
        return points;
    }
}
