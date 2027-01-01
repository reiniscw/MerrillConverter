using System.Globalization;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Batch;
using MerrillConverter.Core.Tests.Colour;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.Tests.Processing;
using MerrillConverter.Core.Tests.Synthetic;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Conversion;

/// <summary>The conversion of one file with synthetic data (WP-2.11).</summary>
public class FileConverterTests
{
    // A stored image of 40 x 30 pixels; the kept part of the sensor starts at
    // column 10 and row 20, so that the areas are given in sensor coordinates.
    private const int Width = 40, Height = 30;
    private const string FileName = "SDIM0001.X3F";

    private static readonly long[] Keep = [10, 20, 49, 49];
    private static readonly long[] DarkTop = [14, 20, 45, 21];         // image columns 4-35, rows 0-1
    private static readonly long[] DarkBottom = [14, 48, 45, 49];      // image columns 4-35, rows 28-29
    private static readonly long[] DarkColumns = [10, 11, 48, 49];     // left: image columns 0-1
    private static readonly long[] Active = [14, 23, 45, 46];          // image columns 4-35, rows 3-26

    /// <summary>The kinds of basic data of TC-U-03 that a test can leave out.</summary>
    public enum BasicData
    {
        BlackLevelAreas,
        WhiteLevel,
        ActiveArea,
        KeepImageArea,
        WhiteBalanceGains,
        OvercastGains,
        ColorMatrix,
    }

    /// <summary>The data of TC-U-04 that only a single step needs and that a test can leave out.</summary>
    public enum StepData
    {
        BorderCorrectionTables,

        /// <summary>The tables are there but have a single row: incomplete (decision of the project owner).</summary>
        BorderCorrectionTablesWithOneRow,
        AdditionalBorderCorrectionValue,
        ColorModeMatrix,
        IsoValues,
    }

    /// <summary>The lists of defective (SRS-PRC-004) and saturated pixels (SRS-PRC-009) in the camera data.</summary>
    private static readonly string[] PixelLists =
        ["BadPixels", "BadPixelsF20", "Jpeg_BadClusters", "HighlightPixelsInfo", "BadPixelsChromaF23", "SatMapR", "SatMapG", "SatMapB"];

    /// <summary>
    /// Synthetic content of an X3F file with all basic data: dark areas that
    /// hold about 100, the picture about 1000 to 3000 per layer, white level
    /// 4095; white balance setting "Auto", colour mode "Vivid". It also holds
    /// the data of every single step (TC-U-04): two calibration sets of the
    /// border correction, the value of the additional border correction for
    /// "Auto", the colour matrix of the colour mode and the ISO values; it
    /// holds no list of defective or saturated pixels.
    /// </summary>
    private static X3fContent Content(BasicData? missing = null, StepData? missingStepData = null)
    {
        var colors = ColorValuesStepTests.Data(
            autoGains: missing != BasicData.WhiteBalanceGains,
            overcastGains: missing != BasicData.OvercastGains,
            autoMatrix: missing != BasicData.ColorMatrix,
            vividMatrix: missingStepData != StepData.ColorModeMatrix,
            captureIso: missingStepData == StepData.IsoValues ? null : 400);

        var lists = colors.PropertyLists.ToDictionary();
        var matrices = colors.Matrices.ToDictionary();
        if (missingStepData != StepData.BorderCorrectionTables)
        {
            var calibration = BorderCorrectionTestData.Camera(
                [CalibrationSet.Create("SpatialGainsProps_4_32", 1), CalibrationSet.Create("SpatialGainsProps_8_32", 2)],
                captureAperture: 5.6);
            foreach (var list in calibration.PropertyLists) lists.Add(list.Key, list.Value);
            foreach (var matrix in calibration.Matrices) matrices.Add(matrix.Key, matrix.Value);
            if (missingStepData == StepData.BorderCorrectionTablesWithOneRow)
            {
                foreach (string name in calibration.Matrices.Keys.Where(name => name.Contains("_Table", StringComparison.Ordinal)))
                    matrices[name] = CameraDataMatrix.FromIntegers([1, 3], [100, 110, 120]);
            }
        }
        if (missingStepData != StepData.AdditionalBorderCorrectionValue)
        {
            lists["WhiteBalanceColorShadingFactor"] = new([new("Auto", "Shading")]);
            matrices["Shading"] = CameraDataMatrix.FromFloats([2, 2], [0.04, 0.12, -0.03, 0.06]);
        }

        void Add(string name, long[] values) => matrices[name] = CameraDataMatrix.FromIntegers([values.Length], values);
        if (missing != BasicData.KeepImageArea) Add("KeepImageArea", Keep);
        if (missing != BasicData.ActiveArea) Add("ActiveImageArea", Active);
        if (missing != BasicData.WhiteLevel) Add("ImageDepth", [12]);
        if (missing != BasicData.BlackLevelAreas)
        {
            Add("DarkShieldTop", DarkTop);
            Add("DarkShieldBottom", DarkBottom);
            Add("DarkShieldColRange", DarkColumns);
        }

        var image = new RawImage(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                bool dark = x < 2 || y < 2 || y >= Height - 2;
                for (int k = 0; k < 3; k++)
                    image.Data[(y * Width + x) * 3 + k] = (ushort)(dark ? 100 + k : 1000 + 20 * x + 30 * y + 300 * k);
            }

        var cameraData = new CameraData { PropertyLists = lists, Matrices = matrices };
        var properties = new PropertyList([new("CAMMANUF", "SIGMA"), new("CAMMODEL", "SIGMA DP2 Merrill"), new("ISO", "400")]);
        return new X3fContent(new X3fHeader(3, 0, 90, "Auto", "Vivid"), properties, cameraData, image);
    }

    /// <summary>
    /// The content with the colour mode <paramref name="header"/> in the file
    /// header and <paramref name="shotData"/> in the shot data (null: without
    /// one). The camera data hold <paramref name="matrix"/> for each of the
    /// colour modes <paramref name="known"/>.
    /// </summary>
    private static X3fContent WithColorMode(X3fContent content, string header, string? shotData, double[] matrix, params string[] known)
    {
        var lists = content.CameraData.PropertyLists.ToDictionary();
        lists["ColorModeCompensations"] = new(known.Select(mode => new KeyValuePair<string, string>(mode, "CM_Test")));
        var matrices = content.CameraData.Matrices.ToDictionary();
        matrices["CM_Test"] = CameraDataMatrix.FromFloats([3, 3], matrix);
        var properties = content.Properties.Names.Select(name => new KeyValuePair<string, string>(name, content.Properties[name]!));
        return content with
        {
            Header = content.Header with { ColorMode = header },
            Properties = new PropertyList(shotData is null ? properties : properties.Append(new("CM_DESC", shotData))),
            CameraData = new CameraData { PropertyLists = lists, Matrices = matrices },
        };
    }

    /// <summary>The fields of the first image directory whose values depend on the layout of the file.</summary>
    private static readonly ushort[] LayoutTags = [TiffTag.StripOffsets, TiffTag.SubIfds, TiffTag.ExifIfd, TiffTag.ExtraCameraProfiles];

    /// <summary>Two cameras, two white balance settings, two ISO values, both colour spaces, the colour matrix of the colour mode off and on.</summary>
    public static TheoryData<string, string, double, string, bool> BlueToneCases()
    {
        var data = new TheoryData<string, string, double, string, bool>();
        foreach (string camera in new[] { "SIGMA DP2 Merrill", "SIGMA SD1 Merrill" })
            foreach (string whiteBalance in new[] { "Auto", "Sunlight" })
                foreach (double iso in new[] { 100.0, 800.0 })
                    foreach (string colorSpace in new[] { "sRGB", "AdobeRGB" })
                        foreach (bool colorModeMatrix in new[] { false, true })
                            data.Add(camera, whiteBalance, iso, colorSpace, colorModeMatrix);
        return data;
    }

    // TC-U-104: the hue table of the blue tone adjustment (SRS-COL-015 to SRS-COL-017).
    [Theory]
    [MemberData(nameof(BlueToneCases))]
    public void TC_U_104_BlueToneAdjustment_AddsTheSameTwoFieldsInEveryCaseAndNothingElse(
        string camera, string whiteBalance, double iso, string colorSpace, bool colorModeMatrix)
    {
        TiffFile Convert(bool blueToneAdjustment)
        {
            X3fContent content = Content();
            var matrices = content.CameraData.Matrices.ToDictionary();
            matrices["CaptureISO"] = CameraDataMatrix.FromFloats([], [iso]);
            content = content with
            {
                Header = content.Header with { WhiteBalance = whiteBalance },
                Properties = new PropertyList([new("CAMMODEL", camera), new("COLORSPACE", colorSpace)]),
                CameraData = new CameraData { PropertyLists = content.CameraData.PropertyLists, Matrices = matrices },
            };
            content = WithColorMode(content, "Neutral", null, Vivid, "Neutral");
            using var output = new MemoryStream();
            var options = new ConversionOptions { ColorModeMatrix = colorModeMatrix, BlueToneAdjustment = blueToneAdjustment };
            Assert.Equal(ResultStatus.Converted, FileConverter.Convert(content, FileName, output, options, Context()).Status);
            return TiffFile.Read(output.ToArray());
        }

        using TiffFile off = Convert(false), on = Convert(true);

        TiffDirectory offFirst = off.Directories[0], onFirst = on.Directories[0];
        Assert.False(offFirst.Contains(TiffTag.ProfileHueSatMapDims));
        Assert.False(offFirst.Contains(TiffTag.ProfileHueSatMapData1));
        Assert.Equal(TiffType.Long, onFirst[TiffTag.ProfileHueSatMapDims].Type);
        Assert.Equal([36, 2, 1], onFirst[TiffTag.ProfileHueSatMapDims].Integers);

        // The order of the DNG specification: hue by hue, the saturations of a hue one after the other; shift, saturation, value.
        var shifts = new Dictionary<int, float>
        {
            [140] = 1.7f, [150] = 5.8f, [160] = 13.4f, [170] = 18.0f, [180] = 16.7f, [190] = 15.5f,
            [200] = 14.3f, [210] = 12.0f, [220] = 8.4f, [230] = 4.6f, [240] = 1.5f,
        };
        double[] expected = [.. Enumerable.Range(0, 36).SelectMany(hue =>
        {
            double shift = shifts.GetValueOrDefault(hue * 10);
            return new[] { shift, 1, 1, shift, 1, 1 };
        })];
        Assert.Equal(TiffType.Float, onFirst[TiffTag.ProfileHueSatMapData1].Type);
        Assert.Equal(expected, onFirst[TiffTag.ProfileHueSatMapData1].Numbers);

        Assert.Equal(offFirst.Tags, onFirst.Tags.Except([TiffTag.ProfileHueSatMapDims, TiffTag.ProfileHueSatMapData1]));
        foreach (TiffEntry entry in offFirst.Entries.Where(entry => !LayoutTags.Contains(entry.Tag) && entry.Tag != TiffTag.ProfileName))
            Assert.Equal(entry.Data, onFirst[entry.Tag].Data);
        foreach (TiffEntry entry in offFirst.ExifDirectory!.Entries) Assert.Equal(entry.Data, onFirst.ExifDirectory![entry.Tag].Data);
        TiffDirectory offRaw = offFirst.SubDirectories[0], onRaw = onFirst.SubDirectories[0];
        Assert.Equal(offRaw.Tags, onRaw.Tags);
        foreach (TiffEntry entry in offRaw.Entries.Where(entry => !LayoutTags.Contains(entry.Tag))) Assert.Equal(entry.Data, onRaw[entry.Tag].Data);
        Assert.Equal(offRaw.ReadStrips(), onRaw.ReadStrips());
    }

    /// <summary>The names of the colour profiles in the order of SRS-COL-020, with the switches for blue tones and colour mode.</summary>
    private static readonly (string Name, bool BlueTones, bool ColorMode)[] ProfileNames =
    [
        ("Merrill Converter", true, false),
        ("Merrill Converter Blue Off", false, false),
        ("Merrill Converter Color Mode", true, true),
        ("Merrill Converter Color Mode Blue Off", false, true),
    ];

    /// <summary>
    /// The content with the matrix <paramref name="modeMatrix"/> for the colour
    /// mode of the shot <paramref name="mode"/> (null: without one), converted
    /// with the two switches; checks the notes and returns the DNG.
    /// </summary>
    private static TiffFile ConvertWithMode(string mode, double[]? modeMatrix, bool blueTones, bool colorMode)
    {
        X3fContent content = modeMatrix is null
            ? WithColorMode(Content(), mode, null, Unit)
            : WithColorMode(Content(), mode, null, modeMatrix, mode);
        using var output = new MemoryStream();
        var options = new ConversionOptions { BlueToneAdjustment = blueTones, ColorModeMatrix = colorMode };
        var result = FileConverter.Convert(content, FileName, output, options, Context());
        Assert.Equal(ResultStatus.Converted, result.Status);
        bool usable = modeMatrix is not null && modeMatrix != NotInvertible && modeMatrix != AlmostNotInvertible;
        Assert.Equal(colorMode && !usable ? [NoteCode.ColorModeMatrixNotAvailable] : [], result.Notes);
        return TiffFile.Read(output.ToArray());
    }

    private static readonly double[] Vivid = [1.1, -0.05, -0.05, -0.05, 1.1, -0.05, -0.05, -0.05, 1.1];
    private static readonly double[] Unit = [1, 0, 0, 0, 1, 0, 0, 0, 1];
    private static readonly double[] NotInvertible = [1, 2, 3, 2, 4, 6, 0, 0, 1];

    // It can be inverted, but the inverse has values of about 100,000, which do not fit the number format of ColorMatrix1.
    private static readonly double[] AlmostNotInvertible = [1, 0, 0, 0, 1, 0, 0, 0, 1e-5];

    [Theory]
    [InlineData("de-DE")]
    [InlineData("en-US")]
    public void TC_U_114_FourColorProfiles_AreTheSameWithEverySwitchAndLanguage(string language)
    {
        var (culture, uiCulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(language);
            foreach (var (mode, modeMatrix) in new[] { ("Neutral", Vivid), ("Standard", Unit) })
            {
                var known = new Dictionary<string, Dictionary<ushort, byte[]>>();
                foreach (var (name, blueTones, colorMode) in ProfileNames)
                {
                    using TiffFile dng = ConvertWithMode(mode, modeMatrix, blueTones, colorMode);
                    var profiles = DngProfiles.Read(dng);

                    // The profile of the switches first, for Standard without the blue tone adjustment
                    // (SRS-COL-022), the others in the order of SRS-COL-020.
                    string main = mode == "Neutral" || !blueTones ? name : name + " Blue Off";
                    Assert.Equal([main, .. ProfileNames.Select(profile => profile.Name).Where(other => other != main)], profiles.Select(profile => profile.Name));
                    foreach (var (profileName, fields) in profiles)
                    {
                        // Only the profiles with the blue tone adjustment have the hue table.
                        Assert.Equal(!profileName.EndsWith("Blue Off", StringComparison.Ordinal), fields.ContainsKey(TiffTag.ProfileHueSatMapData1));
                        if (known.TryAdd(profileName, fields)) continue;
                        Assert.Equal(known[profileName].Keys.Order(), fields.Keys.Order());
                        foreach (var (tag, data) in fields) Assert.Equal(known[profileName][tag], data);
                    }
                }
                AssertDifferences(known, equalInPairs: modeMatrix == Unit);
            }
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, uiCulture);
        }
    }

    /// <summary>
    /// The profiles differ only in the name, the hue table and, with the
    /// matrix of the colour mode, in the two matrices; with the unit matrix
    /// they are equal in pairs apart from the name.
    /// </summary>
    private static void AssertDifferences(Dictionary<string, Dictionary<ushort, byte[]>> profiles, bool equalInPairs)
    {
        ushort[] matrices = [TiffTag.ColorMatrix1, TiffTag.ForwardMatrix1], table = [TiffTag.ProfileHueSatMapDims, TiffTag.ProfileHueSatMapData1];
        void AssertDifferent(string first, string second, ushort[] expected)
        {
            var (a, b) = (profiles[first], profiles[second]);
            Assert.Equal(expected.Append(TiffTag.ProfileName).Order(), a.Keys.Union(b.Keys)
                .Where(tag => !a.TryGetValue(tag, out byte[]? x) || !b.TryGetValue(tag, out byte[]? y) || !x.AsSpan().SequenceEqual(y)).Order());
        }
        AssertDifferent("Merrill Converter", "Merrill Converter Blue Off", table);
        AssertDifferent("Merrill Converter Color Mode", "Merrill Converter Color Mode Blue Off", table);
        AssertDifferent("Merrill Converter", "Merrill Converter Color Mode", equalInPairs ? [] : matrices);
        AssertDifferent("Merrill Converter Blue Off", "Merrill Converter Color Mode Blue Off", equalInPairs ? [] : matrices);
    }

    public static TheoryData<double[]?> UnusableMatrices() => new() { (double[]?)null, NotInvertible, AlmostNotInvertible };

    [Theory]
    [MemberData(nameof(UnusableMatrices), DisableDiscoveryEnumeration = true)]
    public void TC_U_114_WithoutUsableMatrixOfTheColorMode_TwoColorProfiles(double[]? modeMatrix)
    {
        foreach (var (_, blueTones, colorMode) in ProfileNames)
        {
            using TiffFile dng = ConvertWithMode("Neutral", modeMatrix, blueTones, colorMode);
            string[] names = ["Merrill Converter", "Merrill Converter Blue Off"];
            Assert.Equal(blueTones ? names : names.Reverse(), DngProfiles.Read(dng).Select(profile => profile.Name));
        }
    }

    private static readonly string[] ColorModes = ["Standard", "Vivid", "Neutral", "Portrait", "Landscape", "FCBlue"];

    /// <summary>
    /// The colour modes in the file header and the shot data, and whether the shot
    /// counts as Neutral. "Unknown" is a mode that the camera data do not know.
    /// </summary>
    public static TheoryData<string, string?, bool> ColorModeCases()
    {
        var data = new TheoryData<string, string?, bool>();
        foreach (string mode in ColorModes)
        {
            data.Add(mode, mode, mode == "Neutral");
            data.Add(mode, null, mode == "Neutral");
            data.Add(mode, "Unknown", mode == "Neutral");
        }
        data.Add("Standard", "Neutral", true);
        data.Add("Neutral", "Standard", false);
        return data;
    }

    // TC-U-117: the blue tone adjustment acts only on shots in the colour mode Neutral (SRS-COL-022).
    [Theory]
    [MemberData(nameof(ColorModeCases))]
    public void TC_U_117_BlueToneAdjustment_ActsOnlyOnShotsInNeutral(string header, string? shotData, bool neutral)
    {
        byte[] Convert(bool blueTones, bool colorMode)
        {
            X3fContent content = WithColorMode(Content(), header, shotData, Vivid, ColorModes);
            // A cyan area on the left, a blue one on the right.
            for (int y = 2; y < Height - 2; y++)
                for (int x = 2; x < Width; x++)
                {
                    ushort[] values = x < Width / 2 ? [134, 475, 316] : [167, 350, 359];
                    values.CopyTo(content.RawImage.Data, (y * Width + x) * 3);
                }
            using var output = new MemoryStream();
            // Without the noise reduction and the desaturation, which change the few pixels of the areas.
            var options = new ConversionOptions
            {
                ColorNoiseReduction = false,
                DarkToneDesaturation = false,
                BlueToneAdjustment = blueTones,
                ColorModeMatrix = colorMode,
            };
            var result = FileConverter.Convert(content, FileName, output, options, Context());
            Assert.Equal(ResultStatus.Converted, result.Status);
            Assert.Empty(result.Notes);
            return output.ToArray();
        }

        foreach (bool colorMode in new[] { false, true })
        {
            byte[] on = Convert(true, colorMode), off = Convert(false, colorMode);
            using TiffFile onDng = TiffFile.Read(on), offDng = TiffFile.Read(off);
            string blueOff = "Merrill Converter" + (colorMode ? " Color Mode" : "") + " Blue Off";
            string main = neutral ? blueOff.Replace(" Blue Off", "", StringComparison.Ordinal) : blueOff;
            foreach (var (dng, expected) in new[] { (onDng, main), (offDng, blueOff) })
            {
                var profiles = DngProfiles.Read(dng);
                Assert.Equal([expected, .. ProfileNames.Select(profile => profile.Name).Where(name => name != expected)], profiles.Select(profile => profile.Name));
                Assert.All(profiles, profile => Assert.Equal(!profile.Name.EndsWith("Blue Off", StringComparison.Ordinal),
                    profile.Fields.ContainsKey(TiffTag.ProfileHueSatMapData1)));
            }

            if (!neutral)
            {
                Assert.Equal(off, on);
                continue;
            }
            // The hues of the preview image move from green to blue in both areas: green falls.
            TiffDirectory small = offDng.Directories[0];
            byte[] before = DngImageReader.ReadSamples8(small), after = DngImageReader.ReadSamples8(onDng.Directories[0]);
            int width = (int)small[TiffTag.ImageWidth].Integers[0];
            foreach (int x in new[] { 0, width - 1 }) Assert.True(after[3 * x + 1] < before[3 * x + 1], $"Column {x}: green {before[3 * x + 1]} became {after[3 * x + 1]}.");
        }
    }

    // TC-U-103: the colour space of the property list reaches the DNG.
    [Fact]
    public void TC_U_103_ConvertedInAdobeRgb_HasTheColorMatrixOfAdobeRgbAndOtherwiseTheSameProfile()
    {
        TiffFile Convert(string? colorSpace)
        {
            X3fContent content = Content();
            if (colorSpace is not null)
                content = content with { Properties = new PropertyList([new("CAMMODEL", "SIGMA DP2 Merrill"), new("ISO", "400"), new("COLORSPACE", colorSpace)]) };
            using var output = new MemoryStream();
            Assert.Equal(ResultStatus.Converted, FileConverter.Convert(content, FileName, output, new ConversionOptions(), Context()).Status);
            return TiffFile.Read(output.ToArray());
        }
        double[] adobeRgbToXyz = [0.57667, 0.18556, 0.18823, 0.29734, 0.62736, 0.07529, 0.02703, 0.07069, 0.99134];

        using TiffFile without = Convert(null), srgb = Convert("sRGB"), adobeRgb = Convert("AdobeRGB");

        double[] expected = without.Directories[0][TiffTag.ColorMatrix1].Numbers;
        Assert.Equal(expected, srgb.Directories[0][TiffTag.ColorMatrix1].Numbers);
        // ColorMatrix1 * M is the unit matrix; the same colour matrix with the other matrix to XYZ:
        // ColorMatrix1(Adobe RGB) * (Adobe RGB to XYZ) = ColorMatrix1(sRGB) * (sRGB to XYZ).
        double[] left = ColorValuesStepTests.Multiply(adobeRgb.Directories[0][TiffTag.ColorMatrix1].Numbers, adobeRgbToXyz);
        double[] right = ColorValuesStepTests.Multiply(expected, ColorValuesStepTests.SrgbToXyz);
        for (int i = 0; i < 9; i++) Assert.Equal(right[i], left[i], 1e-5);
        foreach (ushort tag in new[] { TiffTag.AsShotNeutral, TiffTag.CameraCalibration1, TiffTag.BaselineExposure })
            Assert.Equal(srgb.Directories[0][tag].Numbers, adobeRgb.Directories[0][tag].Numbers);
    }

    private static StepContext Context(List<ConversionProgress>? reports = null) =>
        new(TestContext.Current.CancellationToken, reports is null ? null : new Action<ConversionProgress>(reports.Add));

    [Theory]
    [InlineData(BasicData.BlackLevelAreas, CauseCode.BlackLevelAreasMissing)]
    [InlineData(BasicData.WhiteLevel, CauseCode.WhiteLevelMissing)]
    [InlineData(BasicData.ActiveArea, CauseCode.ActiveAreaMissing)]
    [InlineData(BasicData.KeepImageArea, CauseCode.ActiveAreaMissing)]
    [InlineData(BasicData.WhiteBalanceGains, CauseCode.WhiteBalanceGainsMissing)]
    [InlineData(BasicData.OvercastGains, CauseCode.OvercastGainsMissing)]
    [InlineData(BasicData.ColorMatrix, CauseCode.ColorMatrixMissing)]
    public void TC_U_03_MissingBasicData_FailsWithTheCauseThatNamesIt(BasicData missing, CauseCode expected)
    {
        using var output = new MemoryStream();

        var result = FileConverter.Convert(Content(missing), FileName, output, new ConversionOptions(), Context());

        Assert.Equal(ResultStatus.Failed, result.Status);
        Assert.Equal(expected, result.Cause);
        Assert.Empty(result.Notes);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void Convert_CompleteData_WritesTheDng()
    {
        using var output = new MemoryStream();

        var result = FileConverter.Convert(Content(), FileName, output, new ConversionOptions(), Context());

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.Null(result.Cause);
        using var dng = TiffFile.Read(output.ToArray());
        TiffDirectory first = dng.Directories[0];
        TiffDirectory raw = first.SubDirectories[0];
        Assert.Equal([(long)Width], raw[TiffTag.ImageWidth].Integers);
        Assert.Equal([(long)Height], raw[TiffTag.ImageLength].Integers);
        Assert.Equal([3L, 4, 27, 36], raw[TiffTag.ActiveArea].Integers);   // top, left, bottom, right
        // The default options reduce the colour noise: the white level 4095 is stored 4 times as fine (SRS-PRC-008).
        Assert.Equal([4 * 4095L, 4 * 4095, 4 * 4095], raw[TiffTag.WhiteLevel].Integers);
        Assert.Equal([6L], first[TiffTag.Orientation].Integers);
        Assert.Equal(FileName, first[TiffTag.OriginalRawFileName].Text);
        Assert.Equal("SIGMA DP2 Merrill", first[TiffTag.Model].Text);
    }

    [Fact]
    public void Convert_ReportsProgressAfterEachOfTheElevenSteps()
    {
        var reports = new List<ConversionProgress>();

        FileConverter.Convert(Content(), FileName, new MemoryStream(), new ConversionOptions(), Context(reports));

        Assert.Equal(Enum.GetValues<ConversionStep>(), reports.Select(report => report.CompletedStep));
        Assert.Equal(StepContext.StepCount, reports.Count);
        Assert.Equal(1.0, reports[^1].Fraction);
        Assert.True(reports.Zip(reports.Skip(1)).All(pair => pair.First.Fraction < pair.Second.Fraction));
    }

    [Fact]
    public void Convert_OptionsSwitchedOff_StillReportsElevenSteps()
    {
        var reports = new List<ConversionProgress>();
        var options = new ConversionOptions
        {
            ColorNoiseReduction = false,
            DarkToneDesaturation = false,
            HighlightDesaturation = false,
            AdditionalBorderCorrection = false,
        };

        var result = FileConverter.Convert(Content(), FileName, new MemoryStream(), options, Context(reports));

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.Equal(Enum.GetValues<ConversionStep>(), reports.Select(report => report.CompletedStep));
    }

    [Fact]
    public void Convert_FailureInAStep_ReportsOnlyTheStepsBefore()
    {
        var reports = new List<ConversionProgress>();

        FileConverter.Convert(Content(BasicData.WhiteLevel), FileName, new MemoryStream(), new ConversionOptions(), Context(reports));

        Assert.Equal([ConversionStep.ReadFile], reports.Select(report => report.CompletedStep));
    }

    // WP-3.7: the notes of the steps at the level of the conversion.

    /// <summary>Every switch that can give a note is on: additional border correction and colour matrix of the colour mode.</summary>
    private static readonly ConversionOptions AllNoteOptions = new() { AdditionalBorderCorrection = true, ColorModeMatrix = true };

    [Fact]
    public void TC_U_04_CompleteData_IsConvertedWithoutNote()
    {
        using var output = new MemoryStream();

        var result = FileConverter.Convert(Content(), FileName, output, AllNoteOptions, Context());

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.Empty(result.Notes);
        using var dng = TiffFile.Read(output.ToArray());
        Assert.True(dng.Directories[0].SubDirectories[0].Contains(TiffTag.OpcodeList2));
    }

    [Theory]
    [InlineData(StepData.BorderCorrectionTables, NoteCode.BorderCorrectionNotAvailable)]
    [InlineData(StepData.BorderCorrectionTablesWithOneRow, NoteCode.BorderCorrectionNotAvailable)]
    [InlineData(StepData.AdditionalBorderCorrectionValue, NoteCode.AdditionalBorderCorrectionNotAvailable)]
    [InlineData(StepData.ColorModeMatrix, NoteCode.ColorModeMatrixNotAvailable)]
    [InlineData(StepData.IsoValues, NoteCode.IsoValuesNotAvailable)]
    public void TC_U_04_DataOfASingleStepMissing_IsConvertedWithTheNoteOfThatStepOnly(StepData missing, NoteCode expected)
    {
        using var output = new MemoryStream();

        var result = FileConverter.Convert(Content(missingStepData: missing), FileName, output, AllNoteOptions, Context());

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.Null(result.Cause);
        Assert.Equal([expected], result.Notes);
        using var dng = TiffFile.Read(output.ToArray());
        bool withTables = missing is not (StepData.BorderCorrectionTables or StepData.BorderCorrectionTablesWithOneRow);
        Assert.Equal(withTables, dng.Directories[0].SubDirectories[0].Contains(TiffTag.OpcodeList2));
    }

    /// <summary>
    /// The part of TC-U-05 at the level of the conversion: without the lists
    /// of defective and saturated pixels the file is converted without note,
    /// and these two steps change no layer value.
    /// </summary>
    [Fact]
    public void TC_U_05_WithoutListsOfDefectiveAndSaturatedPixels_IsConvertedWithoutNote()
    {
        X3fContent content = Content();
        Assert.DoesNotContain(content.CameraData.Matrices.Keys, name => PixelLists.Contains(name));
        Assert.DoesNotContain(content.CameraData.PropertyLists.Keys, name => PixelLists.Contains(name));
        ushort[] read = (ushort[])content.RawImage.Data.Clone();
        var options = new ConversionOptions { ColorNoiseReduction = false, DarkToneDesaturation = false, HighlightDesaturation = false };
        using var output = new MemoryStream();

        var result = FileConverter.Convert(content, FileName, output, options, Context());

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.Empty(result.Notes);
        using var dng = TiffFile.Read(output.ToArray());
        Assert.Equal(read, DngImageReader.ReadSamples16(dng, dng.Directories[0].SubDirectories[0]));
    }

    /// <summary>
    /// TC-U-18 at the level of the conversion (the form with the steps and the
    /// writer alone is in <c>GainMapWriterTests</c>): the border correction is
    /// stored as gain maps only, not applied to the layer values (SRS-PRC-015).
    /// </summary>
    [Fact]
    public void TC_U_18_ConvertedWithAndWithoutBorderCorrectionTables_TheWrittenLayerValuesAreTheSame()
    {
        var options = new ConversionOptions { DarkToneDesaturation = false, HighlightDesaturation = false };
        using var withOutput = new MemoryStream();
        using var withoutOutput = new MemoryStream();

        var with = FileConverter.Convert(Content(), FileName, withOutput, options, Context());
        var without = FileConverter.Convert(Content(missingStepData: StepData.BorderCorrectionTables), FileName, withoutOutput, options, Context());

        Assert.Equal((ResultStatus.Converted, ResultStatus.Converted), (with.Status, without.Status));
        Assert.Empty(with.Notes);
        Assert.Equal([NoteCode.BorderCorrectionNotAvailable], without.Notes);
        using var withDng = TiffFile.Read(withOutput.ToArray());
        using var withoutDng = TiffFile.Read(withoutOutput.ToArray());
        TiffDirectory withRaw = withDng.Directories[0].SubDirectories[0], withoutRaw = withoutDng.Directories[0].SubDirectories[0];
        Assert.True(withRaw.Contains(TiffTag.OpcodeList2));
        Assert.False(withoutRaw.Contains(TiffTag.OpcodeList2));
        Assert.Equal(DngImageReader.ReadSamples16(withoutDng, withoutRaw), DngImageReader.ReadSamples16(withDng, withRaw));
    }


    // WP-5.1: the end of a conversion as a result; no exception leaves it.

    [Fact]
    public void Convert_CancelledBeforeTheStart_IsCancelledAndWritesNothing()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var reports = new List<ConversionProgress>();
        using var output = new MemoryStream();

        var result = FileConverter.Convert(Content(), FileName, output, new ConversionOptions(), new StepContext(cancellation.Token, reports.Add));

        Assert.Equal(ResultStatus.Cancelled, result.Status);
        Assert.Null(result.Cause);
        Assert.Empty(reports);
        Assert.Equal(0, output.Length);
    }

    [Theory]
    [InlineData(ConversionStep.ReadFile)]
    [InlineData(ConversionStep.BlackAndWhiteLevel)]
    [InlineData(ConversionStep.DefectivePixels)]
    [InlineData(ConversionStep.HighlightDesaturation)]
    [InlineData(ConversionStep.ColorProfile)]
    [InlineData(ConversionStep.PreviewImages)]
    public void Convert_CancelledAfterAStep_StopsBeforeTheNextStep(ConversionStep cancelledAfter)
    {
        using var cancellation = new CancellationTokenSource();
        var reports = new List<ConversionProgress>();
        var context = new StepContext(cancellation.Token, report =>
        {
            reports.Add(report);
            if (report.CompletedStep == cancelledAfter) cancellation.Cancel();
        });
        using var output = new MemoryStream();

        var result = FileConverter.Convert(Content(), FileName, output, new ConversionOptions(), context);

        Assert.Equal(ResultStatus.Cancelled, result.Status);
        Assert.Equal(cancelledAfter, reports[^1].CompletedStep);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void Convert_ConversionExceptionOfAStep_FailsWithItsCauseAndMessage()
    {
        var result = FileConverter.Convert(Content(BasicData.OvercastGains), FileName, new MemoryStream(), new ConversionOptions(), Context());

        Assert.Equal(CauseCode.OvercastGainsMissing, result.Cause);
        Assert.Contains("Overcast", result.CauseMessage);
    }

    [Fact]
    public void Convert_UnexpectedException_FailsWithUnexpectedErrorAndItsMessage()
    {
        // A stream that cannot be written: the writer throws NotSupportedException.
        using var output = new MemoryStream([], writable: false);

        var result = FileConverter.Convert(Content(), FileName, output, new ConversionOptions(), Context());

        Assert.Equal(ResultStatus.Failed, result.Status);
        Assert.Equal(CauseCode.UnexpectedError, result.Cause);
        Assert.False(string.IsNullOrWhiteSpace(result.CauseMessage));
    }

    [Fact]
    public void Convert_OperationCanceledExceptionWithoutCancel_IsAnUnexpectedError()
    {
        var context = new StepContext(TestContext.Current.CancellationToken, report =>
        {
            if (report.CompletedStep == ConversionStep.ColorProfile) throw new OperationCanceledException("Not a cancel of the run.");
        });

        var result = FileConverter.Convert(Content(), FileName, new MemoryStream(), new ConversionOptions(), context);

        Assert.Equal(CauseCode.UnexpectedError, result.Cause);
        Assert.Equal("Not a cancel of the run.", result.CauseMessage);
    }

    // The entry point from file to file (IFileConverter).

    [Fact]
    public void ConvertFile_SourceFileThatDoesNotExist_FailsAsNotReadableAndWritesNoFile()
    {
        using var folder = new TemporaryFolder();
        var reports = new List<ConversionProgress>();

        var result = new FileConverter().Convert(Path.Combine(folder.Path, FileName), Path.Combine(folder.Path, "out", "SDIM0001.dng"),
            new ConversionOptions(), reports.Add, TestContext.Current.CancellationToken);

        Assert.Equal(ResultStatus.Failed, result.Status);
        Assert.Equal(CauseCode.SourceFileNotReadable, result.Cause);
        Assert.False(string.IsNullOrWhiteSpace(result.CauseMessage));
        Assert.Empty(reports);
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder.Path));
    }

    [Fact]
    public void ConvertFile_SourceFileThatIsNoX3fFile_FailsWithItsCause()
    {
        using var folder = new TemporaryFolder();
        string source = Path.Combine(folder.Path, FileName);
        File.WriteAllBytes(source, [1, 2, 3, 4, 5, 6, 7, 8]);

        var result = new FileConverter().Convert(source, Path.Combine(folder.Path, "SDIM0001.dng"), new ConversionOptions(), null, TestContext.Current.CancellationToken);

        Assert.Equal(CauseCode.NotAnX3fFile, result.Cause);
        Assert.Equal([FileName], Directory.EnumerateFiles(folder.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void ConvertFile_SourceFile_IsReadBeforeTheStepsRun()
    {
        // A synthetic file without basic data: it is read (step 1) and fails in step 2.
        using var folder = new TemporaryFolder();
        string source = Path.Combine(folder.Path, FileName);
        File.WriteAllBytes(source, new SyntheticX3f().Build());
        var reports = new List<ConversionProgress>();

        var result = new FileConverter().Convert(source, Path.Combine(folder.Path, "SDIM0001.dng"), new ConversionOptions(), reports.Add, TestContext.Current.CancellationToken);

        Assert.Equal(CauseCode.ActiveAreaMissing, result.Cause);
        Assert.Equal([ConversionStep.ReadFile], reports.Select(report => report.CompletedStep));
    }

    [Fact]
    public void ConvertFile_CancelledBeforeTheStart_IsCancelled()
    {
        using var folder = new TemporaryFolder();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var result = new FileConverter().Convert(Path.Combine(folder.Path, FileName), Path.Combine(folder.Path, "SDIM0001.dng"),
            new ConversionOptions(), null, cancellation.Token);

        Assert.Equal(ResultStatus.Cancelled, result.Status);
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder.Path));
    }
}
