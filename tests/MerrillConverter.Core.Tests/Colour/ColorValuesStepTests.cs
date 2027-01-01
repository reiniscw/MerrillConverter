using MerrillConverter.Core.Colour;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Colour;

/// <summary>White balance gains, colour matrix and ISO scaling (WP-2.3).</summary>
public class ColorValuesStepTests
{
    /// <summary>From linear sRGB to CIE XYZ (D65), the values of the prototype.</summary>
    internal static readonly double[] SrgbToXyz =
    [
        0.4124, 0.3576, 0.1805,
        0.2126, 0.7152, 0.0722,
        0.0193, 0.1192, 0.9505,
    ];

    private static readonly double[] AutoGains = [1.5, 1.0, 2.0];
    private static readonly double[] OvercastGains = [1.4, 1.1, 1.9];
    private static readonly double[] SunlightGains = [1.3, 1.2, 1.7];
    private static readonly double[] SensorFactor = [1.1, 1.1, 1.1];
    private static readonly double[] TempFactor = [1.0, 1.02, 1.05];
    private static readonly double[] FNumberFactor = [0.9, 0.95, 1.0];

    private static readonly double[] AutoMatrix = [1.2, -0.1, -0.1, -0.2, 1.3, -0.1, 0.0, -0.3, 1.3];
    private static readonly double[] SunlightMatrix = [1.1, -0.05, -0.05, -0.1, 1.2, -0.1, 0.05, -0.2, 1.15];
    private static readonly double[] VividMatrix = [1.1, -0.05, -0.05, -0.05, 1.1, -0.05, -0.05, -0.05, 1.1];

    private static StepContext NewContext() => new(TestContext.Current.CancellationToken);

    private static X3fHeader Header(string whiteBalance = "Auto", string colorMode = "Vivid") => new(3, 0, 0, whiteBalance, colorMode);

    /// <summary>Camera data with gains, matrices and ISO values; entries can be left out or replaced.</summary>
    internal static CameraData Data(
        bool sensorFactor = true, bool tempFactor = true, bool fNumberFactor = true,
        bool autoGains = true, bool overcastGains = true, bool autoMatrix = true, bool vividMatrix = true,
        double? captureIso = 400, double? sensorIso = 100, double[]? autoMatrixValues = null)
    {
        var matrices = new Dictionary<string, CameraDataMatrix>
        {
            ["WB_Sunlight"] = CameraDataMatrix.FromFloats([3], SunlightGains),
            ["CC_Sunlight"] = CameraDataMatrix.FromFloats([3, 3], SunlightMatrix),
        };
        void Add(bool present, string name, double[] values, int[] dimensions)
        {
            if (present) matrices[name] = CameraDataMatrix.FromFloats(dimensions, values);
        }
        Add(autoGains, "WB_Auto", AutoGains, [3]);
        Add(overcastGains, "WB_Overcast", OvercastGains, [3]);
        Add(autoMatrix, "CC_Auto", autoMatrixValues ?? AutoMatrix, [3, 3]);
        Add(vividMatrix, "CM_Vivid", VividMatrix, [3, 3]);
        Add(sensorFactor, "SensorAdjustmentGainFact", SensorFactor, [3]);
        Add(tempFactor, "TempGainFact", TempFactor, [3]);
        Add(fNumberFactor, "FNumberGainFact", FNumberFactor, [3]);
        if (captureIso is { } capture) matrices["CaptureISO"] = CameraDataMatrix.FromFloats([], [capture]);
        if (sensorIso is { } sensor) matrices["SensorISO"] = CameraDataMatrix.FromFloats([], [sensor]);

        return new CameraData
        {
            PropertyLists = new Dictionary<string, PropertyList>
            {
                ["WhiteBalanceGains"] = new([new("Sunlight", "WB_Sunlight"), new("Overcast", "WB_Overcast"), new("Auto", "WB_Auto")]),
                ["WhiteBalanceColorCorrections"] = new([new("Sunlight", "CC_Sunlight"), new("Overcast", "CC_Sunlight"), new("Auto", "CC_Auto")]),
                ["ColorModeCompensations"] = new([new("Standard", "CM_Standard"), new("Vivid", "CM_Vivid")]),
            },
            Matrices = matrices,
        };
    }

    internal static double[] Multiply(IReadOnlyList<double> a, IReadOnlyList<double> b)
    {
        var product = new double[9];
        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
                for (int k = 0; k < 3; k++)
                    product[3 * row + column] += a[3 * row + k] * b[3 * k + column];
        return product;
    }

    private static void AssertValues(IReadOnlyList<double> expected, IReadOnlyList<double> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (int i = 0; i < expected.Count; i++) Assert.Equal(expected[i], actual[i], 1e-12);
    }

    private static void AssertCause(CauseCode expected, CameraData data, X3fHeader? header = null)
    {
        var exception = Assert.Throws<ConversionException>(() => ColorValuesStep.Compute(data, header ?? Header(), PropertyList.Empty, false, NewContext()));
        Assert.Equal(expected, exception.Cause);
    }

    [Fact]
    public void TC_U_31_WhiteBalanceGains_WithAllThreeGainFactors()
    {
        var values = ColorValuesStep.Compute(Data(), Header(), PropertyList.Empty, false, NewContext());

        AssertValues([1.5 * 1.1 * 1.0 * 0.9, 1.0 * 1.1 * 1.02 * 0.95, 2.0 * 1.1 * 1.05 * 1.0], values.WhiteBalanceGains);
        AssertValues([1.4 * 1.1 * 1.0 * 0.9, 1.1 * 1.1 * 1.02 * 0.95, 1.9 * 1.1 * 1.05 * 1.0], values.OvercastGains);
    }

    [Fact]
    public void TC_U_31_WhiteBalanceGains_WithOneGainFactor()
    {
        var values = ColorValuesStep.Compute(Data(sensorFactor: false, fNumberFactor: false), Header(), PropertyList.Empty, false, NewContext());

        AssertValues([1.5, 1.0 * 1.02, 2.0 * 1.05], values.WhiteBalanceGains);
        AssertValues([1.4, 1.1 * 1.02, 1.9 * 1.05], values.OvercastGains);
    }

    [Fact]
    public void TC_U_31_WhiteBalanceGains_WithoutGainFactors_AreTheGainsOfTheCameraData()
    {
        var context = NewContext();
        var values = ColorValuesStep.Compute(Data(sensorFactor: false, tempFactor: false, fNumberFactor: false), Header(), PropertyList.Empty, false, context);

        AssertValues(AutoGains, values.WhiteBalanceGains);
        AssertValues(OvercastGains, values.OvercastGains);
        Assert.Empty(context.Notes); // a missing factor gives no note (SRS section 6.2)
    }

    [Fact]
    public void WhiteBalanceGains_ShotWithDaylight_UseTheEntriesForSunlight()
    {
        var values = ColorValuesStep.Compute(Data(sensorFactor: false, tempFactor: false, fNumberFactor: false), Header("Daylight"), PropertyList.Empty, false, NewContext());

        AssertValues(SunlightGains, values.WhiteBalanceGains);
        AssertValues(Multiply(SrgbToXyz, SunlightMatrix), values.CameraToXyz);
    }

    [Fact]
    public void TC_U_32_ColorMatrix_ColorModeSwitchedOff_IsTheMatrixOfTheWhiteBalanceSetting()
    {
        var context = NewContext();
        var values = ColorValuesStep.Compute(Data(), Header(), PropertyList.Empty, false, context);

        AssertValues(Multiply(SrgbToXyz, AutoMatrix), values.CameraToXyz);
        Assert.Empty(context.Notes);

        // Switched off, a missing matrix of the colour mode gives no note.
        context = NewContext();
        ColorValuesStep.Compute(Data(vividMatrix: false), Header(), PropertyList.Empty, false, context);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void TC_U_32_ColorMatrix_ColorModeSwitchedOn_IsMultipliedFromTheLeftByTheMatrixOfTheColorMode()
    {
        var context = NewContext();
        var values = ColorValuesStep.Compute(Data(), Header(), PropertyList.Empty, true, context);

        AssertValues(Multiply(SrgbToXyz, Multiply(VividMatrix, AutoMatrix)), values.CameraToXyz);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void ColorMatrix_ColorModeSwitchedOnButMissing_StaysUnchangedWithANote()
    {
        foreach (var (data, header) in new[] { (Data(vividMatrix: false), Header()), (Data(), Header(colorMode: "Portrait")) })
        {
            var context = NewContext();
            var values = ColorValuesStep.Compute(data, header, PropertyList.Empty, true, context);

            AssertValues(Multiply(SrgbToXyz, AutoMatrix), values.CameraToXyz);
            Assert.Equal([NoteCode.ColorModeMatrixNotAvailable], context.Notes);
        }
    }

    // TC-U-113: the colour mode of the shot data, that of the file header only when the camera data do not know the first.
    [Theory]
    [InlineData("Vivid", "Vivid", 1)]
    [InlineData("Neutral", "Vivid", 2)]
    [InlineData("Unknown", "Vivid", 1)]
    [InlineData(null, "Vivid", 1)]
    [InlineData("Neutral", "Unknown", 2)]
    [InlineData("Unknown", "Unknown", 0)]
    [InlineData(null, "Unknown", 0)]
    public void TC_U_113_ColorMode_IsTheOneOfTheShotDataWhenTheCameraDataKnowIt(string? shotData, string header, int expected)
    {
        double[] neutral = [0.9, 0.05, 0.05, 0.05, 0.9, 0.05, 0.05, 0.05, 0.9];
        CameraData data = Data();
        var lists = data.PropertyLists.ToDictionary();
        lists["ColorModeCompensations"] = new([new("Vivid", "CM_Vivid"), new("Neutral", "CM_Neutral")]);
        var matrices = data.Matrices.ToDictionary();
        matrices["CM_Neutral"] = CameraDataMatrix.FromFloats([3, 3], neutral);
        data = new CameraData { PropertyLists = lists, Matrices = matrices };
        PropertyList properties = shotData is null ? PropertyList.Empty : new([new("CM_DESC", shotData)]);
        double[] plain = Multiply(SrgbToXyz, AutoMatrix);
        double[]? withMode = expected == 0 ? null : Multiply(SrgbToXyz, Multiply(expected == 1 ? VividMatrix : neutral, AutoMatrix));

        StepContext onContext = NewContext(), offContext = NewContext();
        ColorValues on = ColorValuesStep.Compute(data, Header(colorMode: header), properties, true, onContext);
        ColorValues off = ColorValuesStep.Compute(data, Header(colorMode: header), properties, false, offContext);

        AssertValues(plain, off.CameraToXyz);
        Assert.False(off.HasColorModeMatrix);
        Assert.Empty(offContext.Notes);
        Assert.Equal(withMode is not null, on.HasColorModeMatrix);
        AssertValues(withMode ?? plain, on.CameraToXyz);
        Assert.Equal(withMode is null ? [NoteCode.ColorModeMatrixNotAvailable] : [], onContext.Notes);
        if (withMode is null)
        {
            Assert.Null(on.OtherCameraToXyz);
            Assert.Null(off.OtherCameraToXyz);
        }
        else
        {
            AssertValues(plain, on.OtherCameraToXyz!);
            AssertValues(withMode, off.OtherCameraToXyz!);
        }
    }

    /// <summary>From linear Adobe RGB (1998) to CIE XYZ (D65), the values of SRS-COL-014.</summary>
    private static readonly double[] AdobeRgbToXyz =
    [
        0.57667, 0.18556, 0.18823,
        0.29734, 0.62736, 0.07529,
        0.02703, 0.07069, 0.99134,
    ];

    /// <summary>A property list with an entry for the colour space.</summary>
    private static PropertyList ColorSpace(string value) => new([new("CAMMODEL", "SIGMA DP2 Merrill"), new("COLORSPACE", value)]);

    [Fact]
    public void TC_U_103_ShotInAdobeRgb_ColorMatrixLeadsToXyzThroughAdobeRgb()
    {
        var context = NewContext();

        var off = ColorValuesStep.Compute(Data(), Header(), ColorSpace("AdobeRGB"), false, context);
        var on = ColorValuesStep.Compute(Data(), Header(), ColorSpace("AdobeRGB"), true, context);

        AssertValues(Multiply(AdobeRgbToXyz, AutoMatrix), off.CameraToXyz);
        AssertValues(Multiply(AdobeRgbToXyz, Multiply(VividMatrix, AutoMatrix)), on.CameraToXyz);
        Assert.Empty(context.Notes);
    }

    [Theory]
    [InlineData("sRGB")]
    [InlineData("ProPhotoRGB")]
    [InlineData("")]
    [InlineData(null)]
    public void TC_U_103_ShotNotInAdobeRgb_ColorMatrixLeadsToXyzThroughSrgb(string? colorSpace)
    {
        var context = NewContext();

        var values = ColorValuesStep.Compute(
            Data(), Header(), colorSpace is null ? PropertyList.Empty : ColorSpace(colorSpace), false, context);

        AssertValues(Multiply(SrgbToXyz, AutoMatrix), values.CameraToXyz);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void TC_U_103_Grey_StaysGreyInAdobeRgb()
    {
        // The rows of the colour matrix add up to 1: equal layer values give the white point D65.
        var values = ColorValuesStep.Compute(Data(), Header(), ColorSpace("AdobeRGB"), false, NewContext());

        double[] white = [.. Enumerable.Range(0, 3).Select(row => values.CameraToXyz.Skip(3 * row).Take(3).Sum())];
        double[] srgbWhite = [.. Enumerable.Range(0, 3).Select(row => SrgbToXyz.Skip(3 * row).Take(3).Sum())];
        for (int i = 0; i < 3; i++) Assert.Equal(srgbWhite[i], white[i], 1e-4);
    }

    // The colour matrices that two shots of a DP1 Merrill with the same firmware
    // hold for the setting "Sunlight", one taken in sRGB, one in Adobe RGB
    // (section 14.2 of the concept), rounded to 3 decimals: the camera stores
    // the matrix for the colour space of the shot, so that both describe the
    // same colours.
    [Fact]
    public void TC_U_103_MatricesOfTheSameCameraInBothColorSpaces_GiveTheSameColours()
    {
        double[] srgbMatrix = [3.352, -4.039, 1.688, -1.656, 3.687, -1.031, 0.969, -4.531, 4.563];
        double[] adobeRgbMatrix = [1.930, -1.844, 0.914, -1.656, 3.687, -1.031, 0.859, -4.195, 4.336];

        var srgb = ColorValuesStep.Compute(Data(autoMatrixValues: srgbMatrix), Header(), ColorSpace("sRGB"), false, NewContext());
        var adobeRgb = ColorValuesStep.Compute(Data(autoMatrixValues: adobeRgbMatrix), Header(), ColorSpace("AdobeRGB"), false, NewContext());

        for (int i = 0; i < 9; i++) Assert.Equal(srgb.CameraToXyz[i], adobeRgb.CameraToXyz[i], 0.005);
    }

    [Fact]
    public void TC_U_33_IsoScaling_CaptureIso400AndSensorIso100_Is4()
    {
        var context = NewContext();
        var values = ColorValuesStep.Compute(Data(captureIso: 400, sensorIso: 100), Header(), PropertyList.Empty, false, context);

        Assert.Equal(4.0, values.IsoScaling);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void IsoScaling_IsoValueMissing_Is1WithANote()
    {
        foreach (var data in new[] { Data(captureIso: null), Data(sensorIso: null), Data(captureIso: null, sensorIso: null), Data(sensorIso: 0) })
        {
            var context = NewContext();
            var values = ColorValuesStep.Compute(data, Header(), PropertyList.Empty, false, context);

            Assert.Equal(1.0, values.IsoScaling);
            Assert.Equal([NoteCode.IsoValuesNotAvailable], context.Notes);
        }
    }

    [Fact]
    public void BasicDataMissing_FailWithTheirCause()
    {
        AssertCause(CauseCode.WhiteBalanceGainsMissing, Data(autoGains: false));
        AssertCause(CauseCode.WhiteBalanceGainsMissing, Data(), Header("Incandescent"));
        AssertCause(CauseCode.OvercastGainsMissing, Data(overcastGains: false));
        AssertCause(CauseCode.ColorMatrixMissing, Data(autoMatrix: false));
        // A colour matrix that cannot be inverted cannot be interpreted.
        AssertCause(CauseCode.ColorMatrixMissing, Data(autoMatrixValues: [1, 2, 3, 2, 4, 6, 0, 0, 1]));
    }
}
