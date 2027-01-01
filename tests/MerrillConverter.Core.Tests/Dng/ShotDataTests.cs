using System.Text;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Dng;

/// <summary>TC-U-60: the shot data of the DNG (WP-2.10, section 3.6 of the SRS).</summary>
public class ShotDataTests
{
    /// <summary>The tags of the first image directory that do not come from the shot data.</summary>
    private static readonly ushort[] FixedFirstDirectoryTags =
    [
        TiffTag.NewSubFileType, TiffTag.ImageWidth, TiffTag.ImageLength, TiffTag.BitsPerSample, TiffTag.Compression,
        TiffTag.PhotometricInterpretation, TiffTag.Make, TiffTag.Model, TiffTag.StripOffsets, TiffTag.Orientation,
        TiffTag.SamplesPerPixel, TiffTag.RowsPerStrip, TiffTag.StripByteCounts, TiffTag.PlanarConfiguration,
        TiffTag.Software, TiffTag.SubIfds, TiffTag.ExifIfd, TiffTag.DngVersion, TiffTag.DngBackwardVersion,
        TiffTag.UniqueCameraModel, TiffTag.ColorMatrix1, TiffTag.CameraCalibration1, TiffTag.AsShotNeutral,
        TiffTag.BaselineExposure, TiffTag.CalibrationIlluminant1, TiffTag.OriginalRawFileName, TiffTag.ProfileName,
        TiffTag.ProfileToneCurve, TiffTag.ForwardMatrix1, TiffTag.PreviewColorSpace, TiffTag.DefaultBlackRender,
    ];

    /// <summary>The names of table 1 of the SRS.</summary>
    private static readonly string[] Table1Names =
    [
        "TIME", "SH_DESC", "SHUTTER", "AP_DESC", "APERTURE", "ISO", "PMODE", "EXPCOMP", "AEMODE", "FLASH",
        "FLENGTH", "FLEQ35MM", "WB_DESC", "LENSFRANGE", "LENSARANGE", "CAMSERIAL",
    ];

    [Fact]
    public void TC_U_60_EveryEntryOfTable1_IsWrittenIntoItsFields()
    {
        var (first, exif, _) = Write(
            ("TIME", "1356998399"), ("SH_DESC", "1/160"), ("AP_DESC", "5.6"), ("ISO", "100"), ("PMODE", "A"),
            ("EXPCOMP", "-0.7"), ("AEMODE", "8"), ("FLASH", "OFF"), ("FLENGTH", "30"), ("FLEQ35MM", "45"),
            ("WB_DESC", "Auto"), ("LENSFRANGE", "30"), ("LENSARANGE", "2.8 to 16"), ("CAMSERIAL", "93012345"));

        Assert.Equal(
            new ushort[]
            {
                TiffTag.ExposureTime, TiffTag.FNumber, TiffTag.ExposureProgram, TiffTag.PhotographicSensitivity,
                TiffTag.ExifVersion, TiffTag.DateTimeOriginal, TiffTag.DateTimeDigitized, TiffTag.ExposureBiasValue,
                TiffTag.MeteringMode, TiffTag.Flash, TiffTag.FocalLength, TiffTag.WhiteBalance,
                TiffTag.FocalLengthIn35mmFilm, TiffTag.BodySerialNumber, TiffTag.LensSpecification,
            },
            exif.Tags);
        Assert.Equal(
            FixedFirstDirectoryTags.Concat([TiffTag.DateTime, TiffTag.CameraSerialNumber, TiffTag.LensInfo]).Order(),
            first.Tags);

        Assert.Equal("2012:12:31 23:59:59", first[TiffTag.DateTime].Text);
        Assert.Equal("2012:12:31 23:59:59", exif[TiffTag.DateTimeOriginal].Text);
        Assert.Equal("2012:12:31 23:59:59", exif[TiffTag.DateTimeDigitized].Text);
        AssertRationals(exif[TiffTag.ExposureTime], (1, 160));
        AssertRationals(exif[TiffTag.FNumber], (56, 10));
        AssertShort(exif[TiffTag.ExposureProgram], 3);
        AssertShort(exif[TiffTag.PhotographicSensitivity], 100);
        Assert.Equal(TiffType.SRational, exif[TiffTag.ExposureBiasValue].Type);
        Assert.Equal(-0.7, exif[TiffTag.ExposureBiasValue].Number, 1e-9);
        AssertShort(exif[TiffTag.MeteringMode], 5);
        AssertShort(exif[TiffTag.Flash], 0);
        AssertRationals(exif[TiffTag.FocalLength], (300, 10));
        AssertShort(exif[TiffTag.FocalLengthIn35mmFilm], 45);
        AssertShort(exif[TiffTag.WhiteBalance], 0);
        Assert.Equal("93012345", exif[TiffTag.BodySerialNumber].Text);
        Assert.Equal("93012345", first[TiffTag.CameraSerialNumber].Text);
        AssertRationals(exif[TiffTag.LensSpecification], (300, 10), (300, 10), (28, 10), (28, 10));
        AssertRationals(first[TiffTag.LensInfo], (300, 10), (300, 10), (28, 10), (28, 10));
    }

    [Fact]
    public void TC_U_60_ExifDirectory_HasExifVersion23()
    {
        var (first, exif, _) = Write();

        Assert.Equal(TiffType.Long, first[TiffTag.ExifIfd].Type);
        TiffEntry version = exif[TiffTag.ExifVersion];
        Assert.Equal(TiffType.Undefined, version.Type);
        Assert.Equal("0230"u8.ToArray(), version.Data);
    }

    [Theory]
    [InlineData("M", 1)]
    [InlineData("P", 2)]
    [InlineData("A", 3)]
    [InlineData("S", 4)]
    [InlineData("X", null)]
    [InlineData("m", null)]
    public void TC_U_60_ExposureProgram(string value, int? expected) =>
        AssertShortOrAbsent(Write(("PMODE", value)).Exif, TiffTag.ExposureProgram, expected);

    [Theory]
    [InlineData("8", 5)]
    [InlineData("C", 6)]
    [InlineData("A", 2)]
    [InlineData("a", null)]
    [InlineData("5", null)]
    public void TC_U_60_MeteringMode(string value, int? expected) =>
        AssertShortOrAbsent(Write(("AEMODE", value)).Exif, TiffTag.MeteringMode, expected);

    [Theory]
    [InlineData("ON", 9)]
    [InlineData("OFF", 0)]
    [InlineData("AUTO", null)]
    public void TC_U_60_Flash(string value, int? expected) =>
        AssertShortOrAbsent(Write(("FLASH", value)).Exif, TiffTag.Flash, expected);

    [Theory]
    [InlineData("Auto", 0)]
    [InlineData("Sunlight", 1)]
    [InlineData("Overcast", 1)]
    [InlineData("Custom", 1)]
    public void TC_U_60_WhiteBalance(string value, int expected) =>
        AssertShortOrAbsent(Write(("WB_DESC", value)).Exif, TiffTag.WhiteBalance, expected);

    [Theory]
    [InlineData("1", 1)]
    [InlineData("100", 100)]
    [InlineData("65535", 65535)]
    [InlineData("0", null)]
    [InlineData("65536", null)]
    [InlineData("-100", null)]
    [InlineData("high", null)]
    public void TC_U_60_IsoAndFocalLengthIn35mmFilm(string value, int? expected)
    {
        AssertShortOrAbsent(Write(("ISO", value)).Exif, TiffTag.PhotographicSensitivity, expected);
        AssertShortOrAbsent(Write(("FLEQ35MM", value)).Exif, TiffTag.FocalLengthIn35mmFilm, expected);
    }

    [Theory]
    [InlineData("1/160", null, 1u, 160u)]
    [InlineData("1/8000", null, 1u, 8000u)]
    [InlineData("2.0", null, 20u, 10u)]
    [InlineData("1/160", "0.5", 1u, 160u)]
    [InlineData(null, "0.00625", 6250u, 1_000_000u)]
    [InlineData("", "2.5", 2_500_000u, 1_000_000u)]
    public void TC_U_60_ExposureTime_FromShDescOtherwiseFromShutter(string? shown, string? seconds, uint numerator, uint denominator)
    {
        var (_, exif, _) = Write(("SH_DESC", shown), ("SHUTTER", seconds));

        AssertRationals(exif[TiffTag.ExposureTime], (numerator, denominator));
    }

    [Theory]
    [InlineData("2.8", null, 28u)]
    [InlineData("5.6", "8", 56u)]
    [InlineData(null, "11.3", 113u)]
    [InlineData("", "4", 40u)]
    public void TC_U_60_FNumber_FromApDescOtherwiseFromAperture(string? shown, string? aperture, uint tenths)
    {
        var (_, exif, _) = Write(("AP_DESC", shown), ("APERTURE", aperture));

        AssertRationals(exif[TiffTag.FNumber], (tenths, 10));
    }

    [Theory]
    [InlineData("-0.7")]
    [InlineData("0")]
    [InlineData("+1.3")]
    public void TC_U_60_ExposureBiasValue(string value)
    {
        TiffEntry entry = Write(("EXPCOMP", value)).Exif[TiffTag.ExposureBiasValue];

        Assert.Equal(TiffType.SRational, entry.Type);
        Assert.Equal(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture), entry.Number, 1e-9);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("yesterday")]
    public void TC_U_60_TimeNotGreaterThan0_DateFieldsAreAbsent(string value)
    {
        var (first, exif, _) = Write(("TIME", value));

        Assert.False(first.Contains(TiffTag.DateTime));
        Assert.False(exif.Contains(TiffTag.DateTimeOriginal));
        Assert.False(exif.Contains(TiffTag.DateTimeDigitized));
    }

    [Fact]
    public void TC_U_60_CaptureTime_IsTheLocalTimeOfTheCameraWithoutConversion()
    {
        // 1 356 998 399 s after 1970-01-01 00:00:00 is the last second of
        // 2012. Any conversion to or from a time zone would change the year.
        var (first, exif, _) = Write(("TIME", "1356998399"));

        Assert.Equal("2012:12:31 23:59:59", first[TiffTag.DateTime].Text);
        Assert.Equal("2012:12:31 23:59:59", exif[TiffTag.DateTimeOriginal].Text);
        Assert.Equal("2012:12:31 23:59:59", exif[TiffTag.DateTimeDigitized].Text);
        Assert.Equal(TiffType.Ascii, first[TiffTag.DateTime].Type);
        Assert.Equal(20, (int)first[TiffTag.DateTime].Count);
    }

    [Fact]
    public void TC_U_60_FixedFocalLengthLens_ShortestAndLongestAreEqualAndTheApertureIsKnownAtBoth()
    {
        var (first, exif, _) = Write(("LENSFRANGE", "19"), ("LENSARANGE", "2.8 to 16"), ("LENSMODEL", "1003"));

        AssertRationals(exif[TiffTag.LensSpecification], (190, 10), (190, 10), (28, 10), (28, 10));
        AssertRationals(first[TiffTag.LensInfo], (190, 10), (190, 10), (28, 10), (28, 10));
        AssertNoLensName(first, exif);
    }

    [Fact]
    public void TC_U_60_ZoomLens_ApertureAtTheLongEndIsUnknown()
    {
        var (first, exif, _) = Write(("LENSFRANGE", "17 to 50"), ("LENSARANGE", "2.8 to 22"), ("LENSMODEL", "1005"));

        AssertRationals(exif[TiffTag.LensSpecification], (170, 10), (500, 10), (28, 10), (0, 0));
        AssertRationals(first[TiffTag.LensInfo], (170, 10), (500, 10), (28, 10), (0, 0));
        AssertNoLensName(first, exif);
    }

    [Theory]
    [InlineData("19", null)]
    [InlineData(null, "2.8 to 16")]
    [InlineData("wide", "2.8 to 16")]
    public void TC_U_60_LensDataWithoutBothRanges_AreAbsent(string? focal, string? aperture)
    {
        var (first, exif, _) = Write(("LENSFRANGE", focal), ("LENSARANGE", aperture));

        Assert.False(exif.Contains(TiffTag.LensSpecification));
        Assert.False(first.Contains(TiffTag.LensInfo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void TC_U_60_EmptyEntries_GiveNoField(string value)
    {
        var (first, exif, _) = Write([.. Table1Names.Select(name => (name, (string?)value))]);

        Assert.Equal([TiffTag.ExifVersion], exif.Tags);
        Assert.Equal(FixedFirstDirectoryTags.Order(), first.Tags);
    }

    [Fact]
    public void TC_U_60_MissingEntries_GiveNoField()
    {
        var (first, exif, _) = Write();

        Assert.Equal([TiffTag.ExifVersion], exif.Tags);
        Assert.Equal(FixedFirstDirectoryTags.Order(), first.Tags);
    }

    [Fact]
    public void TC_U_60_EntriesThatAreNotToBeTransferred_AreNotWritten()
    {
        // Entries of a real property list that table 1 does not name (SRS-MET-006):
        // firmware version, autofocus mode, drive mode, colour mode, contrast,
        // saturation and sharpness setting, sensor temperatures, lens and camera name.
        (string, string?)[] entries =
        [
            ("FIRMVERS", "FirmwareMarker"), ("AFMODE", "AutofocusMarker"), ("DRIVE", "DriveMarker"),
            ("CM_DESC", "ColorModeMarker"), ("CONT_DESC", "ContrastMarker"), ("SATU_DESC", "SaturationMarker"),
            ("SHARP_DESC", "SharpnessMarker"), ("IMAGERTEMP", "31"), ("DARKTEMP", "30"),
            ("LENSMODEL", "LensNameMarker"), ("CAMNAME", "CameraNameMarker"), ("FOCUS", "FocusMarker"),
            ("FLASHPOWER", "FlashPowerMarker"), ("EXPNET", "0.3"), ("EXPTIME", "6250"),
        ];

        var (first, exif, bytes) = Write(entries);

        Assert.Equal([TiffTag.ExifVersion], exif.Tags);
        Assert.Equal(FixedFirstDirectoryTags.Order(), first.Tags);
        foreach (var (_, value) in entries.Where(entry => entry.Item2!.EndsWith("Marker", StringComparison.Ordinal)))
        {
            Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.ASCII.GetBytes(value!)));
            Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(value!)));
        }
    }

    [Fact]
    public void TC_U_60_OriginalRawFileName_IsTheNameOfTheX3fFile()
    {
        var content = DngTestContent.Create(originalFileName: "_SDI0007.X3F");

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffEntry name = file.Directories[0][TiffTag.OriginalRawFileName];
        Assert.Equal(TiffType.Ascii, name.Type);
        Assert.Equal("_SDI0007.X3F", name.Text);
    }

    [Fact]
    public void TC_U_60_OriginalRawFileName_OfAnAsciiName_IsAsciiWithClosingZero()
    {
        const string FileName = "SDIM0042 copy (2).X3F";
        var content = DngTestContent.Create(originalFileName: FileName);

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffEntry name = file.Directories[0][TiffTag.OriginalRawFileName];
        Assert.Equal(TiffType.Ascii, name.Type);
        Assert.Equal((uint)FileName.Length + 1, name.Count);
        Assert.Equal([.. Encoding.ASCII.GetBytes(FileName), (byte)0], name.Data);
    }

    [Theory]
    [InlineData("\u00C4pfel_\u00D6l_\u00DCbung_\u00E4\u00F6\u00FC\u00DF.X3F")] // umlauts and sharp s
    [InlineData("Strand \U0001F305 Abend.X3F")] // a character outside the Basic Multilingual Plane
    public void TC_U_60_OriginalRawFileName_WithNonAsciiCharacters_IsUtf8OfTypeByte(string fileName)
    {
        var content = DngTestContent.Create(originalFileName: fileName);

        using TiffFile file = DngTestContent.WriteAndRead(content);

        TiffEntry name = file.Directories[0][TiffTag.OriginalRawFileName];
        byte[] utf8 = Encoding.UTF8.GetBytes(fileName);
        Assert.Equal(TiffType.Byte, name.Type);
        Assert.Equal((uint)utf8.Length + 1, name.Count);
        Assert.Equal([.. utf8, (byte)0], name.Data);
        Assert.Equal(fileName, name.Text);
    }

    // ---- Helpers -----------------------------------------------------------

    /// <summary>
    /// Writes a DNG with a property list of camera maker and model and the
    /// given entries (null values are left out) and returns the first image
    /// directory, the EXIF directory and the bytes of the file.
    /// </summary>
    private static (TiffDirectory First, TiffDirectory Exif, byte[] Bytes) Write(params (string Name, string? Value)[] entries)
    {
        var properties = new PropertyList(
            DngTestContent.CameraProperties.Names.Select(name => new KeyValuePair<string, string>(name, DngTestContent.CameraProperties[name]!))
                .Concat(entries.Where(entry => entry.Value is not null).Select(entry => new KeyValuePair<string, string>(entry.Name, entry.Value!))));
        byte[] bytes = DngTestContent.Write(DngTestContent.Create(properties: properties));
        using TiffFile file = TiffFile.Read(bytes);
        TiffDirectory first = file.Directories[0];
        return (first, first.ExifDirectory ?? throw new InvalidDataException("No EXIF directory."), bytes);
    }

    private static void AssertShort(TiffEntry entry, int expected)
    {
        Assert.Equal(TiffType.Short, entry.Type);
        Assert.Equal(expected, entry.Number);
    }

    private static void AssertShortOrAbsent(TiffDirectory directory, ushort tag, int? expected)
    {
        if (expected is { } value) AssertShort(directory[tag], value);
        else Assert.False(directory.Contains(tag));
    }

    private static void AssertRationals(TiffEntry entry, params (long Numerator, long Denominator)[] expected)
    {
        Assert.Equal(TiffType.Rational, entry.Type);
        Assert.Equal(expected, entry.Rationals);
    }

    private static void AssertNoLensName(TiffDirectory first, TiffDirectory exif)
    {
        Assert.False(exif.Contains(TiffTag.LensMake));
        Assert.False(exif.Contains(TiffTag.LensModel));
        Assert.DoesNotContain(TiffTag.LensModel, first.Tags);
    }
}
