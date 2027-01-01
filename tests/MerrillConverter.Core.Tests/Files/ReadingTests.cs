using System.Security.Cryptography;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>File tests of the reading of X3F files (WP-1.5).</summary>
public class ReadingTests
{
    /// <summary>Size of the stored image in full resolution (SRS section 1.2).</summary>
    private const int StoredWidth = 4928, StoredHeight = 3264;

    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_01_ReadEveryTestFile(string testFile)
    {
        string path = TestFiles.Require(testFile);

        var content = X3fReader.Read(path, TestContext.Current.CancellationToken);

        var header = content.Header;
        Assert.Contains((header.VersionMajor, header.VersionMinor), new[] { (2, 3), (3, 0) });
        Assert.Contains(header.Rotation, new uint[] { 0, 90, 180, 270 });
        Assert.NotEmpty(header.WhiteBalance);
        Assert.NotEmpty(header.ColorMode);

        Assert.NotNull(content.Properties["CAMMODEL"]);
        Assert.NotNull(content.Properties["ISO"]);

        var cameraData = content.CameraData;
        Assert.NotNull(cameraData.GetIntegers("KeepImageArea", 4));
        Assert.NotNull(cameraData.GetFloatsForWhiteBalance("WhiteBalanceGains", header.WhiteBalance, 3));
        Assert.NotNull(cameraData.GetFloatsForWhiteBalance("WhiteBalanceGains", "Overcast", 3));
        Assert.NotEmpty(cameraData.PropertyLists["IncludeBlocks"].Names);

        var image = content.RawImage;
        Assert.Equal((StoredWidth, StoredHeight), (image.Width, image.Height));
        Assert.Equal(StoredWidth * StoredHeight * 3, image.Data.Length);
    }

    [Fact]
    public void TestFiles_AcceptanceTestSetIsAmongTheTestFiles()
    {
        TestFiles.SkipUnlessPresent();

        Assert.Subset(TestFiles.All.ToHashSet(StringComparer.OrdinalIgnoreCase), TestFiles.AcceptanceTestSet.ToHashSet(StringComparer.OrdinalIgnoreCase));
        Assert.DoesNotContain(TestFiles.All, file => file.StartsWith("Reference/", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task TC_F_24_AcceptanceTestSetHasItsRecordedChecksums()
    {
        // The files belong to the repository. When they are missing there, all
        // other tests with real files are skipped; this one must fail then.
        if (TestFiles.IsFolderSetByEnvironment) TestFiles.SkipUnlessPresent();

        Assert.Equal(7, TestFiles.Checksums.Count);
        Assert.All(TestFiles.Checksums.Keys, file => Assert.True(File.Exists(TestFiles.FullPath(file)), $"{file} is missing."));
        foreach (var (file, checksum) in TestFiles.Checksums)
        {
            await using var stream = File.OpenRead(TestFiles.FullPath(file));
            byte[] hash = await SHA256.HashDataAsync(stream, TestContext.Current.CancellationToken);
            Assert.True(checksum == Convert.ToHexStringLower(hash), $"{file} does not have its recorded SHA-256 checksum.");
        }
    }

    [Fact]
    public void TestFiles_ReferenceDngsAreFoundForEveryTestFile()
    {
        TestFiles.SkipUnlessPresent();

        foreach (string file in TestFiles.All)
            foreach (string optionSet in new[] { "R1", "R2", "R3" })
                Assert.True(File.Exists(TestFiles.RequireReferenceDng(optionSet, file)));
    }

    [Fact]
    public void ReadShotData_TestFile_GivesTheSamePropertyListAsTheFullReading()
    {
        string path = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);

        var shotData = X3fReader.ReadShotData(path);
        var properties = X3fReader.Read(path, TestContext.Current.CancellationToken).Properties;

        Assert.Equal(properties.Names, shotData.Names);
        Assert.All(properties.Names, name => Assert.Equal(properties[name], shotData[name]));
    }

    [Fact]
    public void Read_TestFile_OpensItForReadingOnly()
    {
        // Another program that holds the file open for reading without
        // permitting writes does not stop the reading (SRS-X3F-012).
        string path = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        using var other = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.NotNull(X3fReader.ReadShotData(path)["CAMMODEL"]);
    }

    /// <summary>The defective files of section 5.5 of the test concept are derived and recognised as defective.</summary>
    [Fact]
    public void DefectiveFiles_DerivedFromATestFile_AreRecognised()
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        long length = new FileInfo(source).Length;
        string folder;

        using (var files = new DefectiveFiles())
        {
            folder = files.Folder;
            var expected = X3fReader.ReadShotData(source);

            AssertCause(CauseCode.NotAnX3fFile, files.CutOff(source, 3));
            // The directory of the sections at the end of the file is lost.
            AssertCause(CauseCode.FileHeaderMissing, files.CutOff(source, length / 4));
            AssertCause(CauseCode.FileHeaderMissing, files.CutOff(source, length / 2));
            AssertCause(CauseCode.FileHeaderMissing, files.CutOff(source, length - 100));
            AssertCause(CauseCode.CameraNotSupported, files.WithFormatVersion(source, 4, 0));
            AssertCause(CauseCode.CameraNotSupported, files.WithCameraDataType(source, 5));
            AssertCause(CauseCode.CameraNotSupported, files.WithRawImageFormat(source, 0x00010023));

            string damaged = files.WithDamagedRawImage(source);
            AssertCause(CauseCode.RawImageMissing, damaged);
            var shotData = X3fReader.ReadShotData(damaged);
            Assert.All(expected.Names, name => Assert.Equal(expected[name], shotData[name]));

            // Another format version below 4.0 is read like 2.3 and 3.0 (SRS-X3F-004).
            var version22 = X3fReader.Read(files.WithFormatVersion(source, 2, 2), TestContext.Current.CancellationToken).Header;
            Assert.Equal((2, 2), (version22.VersionMajor, version22.VersionMinor));
            Assert.NotEmpty(version22.ColorMode);
        }

        Assert.False(Directory.Exists(folder));
    }

    private static void AssertCause(CauseCode expected, string path)
    {
        var exception = Assert.Throws<ConversionException>(() => X3fReader.Read(path, TestContext.Current.CancellationToken));
        Assert.Equal(expected, exception.Cause);
    }
}
