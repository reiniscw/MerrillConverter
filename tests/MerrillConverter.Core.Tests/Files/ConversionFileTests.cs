using System.Globalization;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// File tests that need a conversion but no correction of the image data
/// (WP-2.13). TC-F-08 and TC-F-16 use file locks and lie in the test project
/// of the application (section 6.4 of the test concept). TC-F-14 (WP-4.1)
/// records the progress reports of a conversion with the default options.
/// </summary>
public class ConversionFileTests
{
    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();


    [Fact]
    public void TC_F_05_FormatVersionChangedTo2_2_GivesTheSameDng()
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        using var files = new DefectiveFiles();
        // Under the name of the source file, which the DNG holds in OriginalRawFileName.
        string changed = Path.Combine(Directory.CreateDirectory(Path.Combine(files.Folder, "version-2.2")).FullName, Path.GetFileName(source));
        File.Move(files.WithFormatVersion(source, 2, 2), changed);

        byte[] expected = ConvertToBytes(source, files.Folder);
        byte[] actual = ConvertToBytes(changed, files.Folder);

        Assert.True(expected.AsSpan().SequenceEqual(actual), "The DNG of the file with format version 2.2 differs from that of the unchanged file.");
    }

    [Fact]
    public void TC_F_06_CameraDataTypeOrRawImageFormatChanged_FailsAsCameraNotSupported()
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        using var files = new DefectiveFiles();

        foreach (string changed in new[]
        {
            files.WithCameraDataType(source, 5),
            files.WithRawImageFormat(source, 0x00010023),
        })
        {
            string target = Path.ChangeExtension(changed, ".dng");

            var result = new FileConverter().Convert(changed, target, new ConversionOptions(), null, TestContext.Current.CancellationToken);

            Assert.Equal(ResultStatus.Failed, result.Status);
            Assert.Equal(CauseCode.CameraNotSupported, result.Cause);
            Assert.False(File.Exists(target));
        }
    }

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_09_ShotDataForDisplay_EqualTheValuesOfTheReferenceDng(string testFile)
    {
        string referencePath = TestFiles.RequireReferenceDng("R1", testFile);

        var shotData = ShotValues.From(X3fReader.ReadShotData(TestFiles.FullPath(testFile)));

        using TiffFile reference = TiffFile.Open(referencePath);
        Assert.Equal(ShotValues.From(reference), shotData);
        // The test files hold all five values.
        Assert.DoesNotContain(null, new object?[] { shotData.Model, shotData.Lens, shotData.ExposureTime, shotData.Aperture, shotData.Iso });
    }

    [Fact]
    public void TC_F_09_ShotDataForDisplay_OfAFileWithADamagedRawImage_EqualThoseOfTheUndamagedFile()
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        using var files = new DefectiveFiles();
        string damaged = files.WithDamagedRawImage(source);

        var expected = ShotValues.From(X3fReader.ReadShotData(source));
        var actual = ShotValues.From(X3fReader.ReadShotData(damaged));

        Assert.Equal(expected, actual);
        Assert.NotNull(actual.Model);
        Assert.NotNull(actual.Iso);
    }

    // TC-F-14: a test file converted with the default options, which run
    // every step of section 2 of the SRS: at least one progress report after
    // each step; the values rise and end at 1 (SRS-JOB-021).
    [Fact]
    public void TC_F_14_ConvertedTestFile_ReportsProgressAfterEachStep_RisingToOne()
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        using var folder = new Batch.TemporaryFolder();
        var reports = new List<ConversionProgress>();

        var result = new FileConverter().Convert(
            source, Path.Combine(folder.Path, "converted.dng"), new ConversionOptions(), reports.Add, TestContext.Current.CancellationToken);

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.All(Enum.GetValues<ConversionStep>(), step => Assert.Contains(reports, report => report.CompletedStep == step));
        Assert.True(reports.Zip(reports.Skip(1)).All(pair => pair.First.Fraction < pair.Second.Fraction),
            $"The progress values do not rise: {string.Join(", ", reports.Select(report => report.Fraction))}");
        Assert.Equal(1.0, reports[^1].Fraction);
    }

    /// <summary>Converts a file into a DNG in <paramref name="folder"/> and returns the bytes of the DNG, deleting it.</summary>
    private static byte[] ConvertToBytes(string path, string folder)
    {
        string target = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".dng");
        var result = new FileConverter().Convert(path, target, new ConversionOptions(), null, TestContext.Current.CancellationToken);
        Assert.Equal(ResultStatus.Converted, result.Status);
        byte[] dng = File.ReadAllBytes(target);
        File.Delete(target);
        return dng;
    }

    /// <summary>
    /// The shot data that the main window shows (SRS-UI-009): camera model,
    /// lens (shortest and longest focal length, largest aperture), exposure
    /// time in seconds, aperture and ISO value; null when not present. Numbers
    /// are rounded to the precision of the DNG fields (tenths, exposure time
    /// to 1e-9 seconds), so that the values of the property list and of the
    /// DNG can be compared.
    /// </summary>
    private sealed record ShotValues(string? Model, string? Lens, double? ExposureTime, double? Aperture, long? Iso)
    {
        public static ShotValues From(PropertyList properties)
        {
            double? exposure = Fraction(Text(properties, "SH_DESC")) ?? Number(Text(properties, "SHUTTER"));
            double? aperture = Number(Text(properties, "AP_DESC")) ?? Number(Text(properties, "APERTURE"));
            string? lens = null;
            if (Text(properties, "LENSFRANGE") is { } focal && Text(properties, "LENSARANGE") is { } apertures)
            {
                double[] focalLengths = [.. focal.Split(" to ").Select(value => Number(value)!.Value)];
                lens = LensText(focalLengths[0], focalLengths[^1], Number(apertures.Split(" to ")[0])!.Value);
            }
            return new ShotValues(Text(properties, "CAMMODEL"), lens, Round(exposure, 9), Round(aperture, 1),
                long.TryParse(Text(properties, "ISO"), CultureInfo.InvariantCulture, out long iso) ? iso : null);
        }

        public static ShotValues From(TiffFile dng)
        {
            TiffDirectory first = dng.Directories[0];
            TiffDirectory exif = first.ExifDirectory!;
            string? lens = first.Find(TiffTag.LensInfo)?.Numbers is { } info ? LensText(info[0], info[1], info[2]) : null;
            return new ShotValues(first.Find(TiffTag.Model)?.Text, lens,
                Round(exif.Find(TiffTag.ExposureTime)?.Number, 9), Round(exif.Find(TiffTag.FNumber)?.Number, 1),
                exif.Find(TiffTag.PhotographicSensitivity)?.Integers[0]);
        }

        private static string LensText(double shortest, double longest, double largestAperture) =>
            FormattableString.Invariant($"{shortest:0.0}-{longest:0.0} F{largestAperture:0.0}");

        private static string? Text(PropertyList properties, string name) =>
            properties[name]?.Trim() is { Length: > 0 } text ? text : null;

        private static double? Number(string? text) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;

        private static double? Fraction(string? text) =>
            text?.Split('/') is [var numerator, var denominator] && Number(numerator) is { } n && Number(denominator) is { } d
                ? n / d
                : Number(text);

        private static double? Round(double? value, int digits) => value is { } v ? Math.Round(v, digits) : null;
    }
}
