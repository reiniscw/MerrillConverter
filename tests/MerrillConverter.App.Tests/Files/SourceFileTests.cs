using System.IO;
using System.Security.Cryptography;
using MerrillConverter.Core;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Files;
using Xunit;

namespace MerrillConverter.App.Tests.Files;

/// <summary>
/// File tests of the conversion that use file locks and access rights of
/// Windows (WP-2.13; section 6.4 of the test concept). They work on copies of
/// a test file in a temporary folder; the test data are only read.
/// </summary>
public class SourceFileTests
{
    /// <summary>Converts a source file into <c>&lt;folder&gt;/out/&lt;name&gt;.dng</c>.</summary>
    private static ConversionResult ConvertIntoFolder(string source, TemporaryFolder folder) =>
        new FileConverter().Convert(source, TargetPath(source, folder), new ConversionOptions(), null, TestContext.Current.CancellationToken);

    private static string TargetPath(string source, TemporaryFolder folder) =>
        Path.Combine(folder.Path, "out", Path.GetFileNameWithoutExtension(source) + ".dng");

    [Fact]
    public void TC_F_08_SourceFileMarkedReadOnly_IsConvertedAndStaysUnchanged()
    {
        using var folder = new TemporaryFolder();
        string source = CopyOfTestFile(folder);
        File.SetAttributes(source, FileAttributes.ReadOnly);
        try
        {
            var before = State(source);

            var result = ConvertIntoFolder(source, folder);

            Assert.Equal(ResultStatus.Converted, result.Status);
            Assert.True(File.Exists(TargetPath(source, folder)));
            Assert.Equal(before, State(source));
            Assert.True(File.GetAttributes(source).HasFlag(FileAttributes.ReadOnly));
        }
        finally
        {
            File.SetAttributes(source, FileAttributes.Normal);
        }
    }

    [Fact]
    public void TC_F_08_SourceFileHeldOpenForReadingByAnotherProgram_IsConvertedAndStaysUnchanged()
    {
        using var folder = new TemporaryFolder();
        string source = CopyOfTestFile(folder);
        var before = State(source);

        ConversionResult result;
        using (new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            result = ConvertIntoFolder(source, folder);
        }

        Assert.Equal(ResultStatus.Converted, result.Status);
        Assert.True(File.Exists(TargetPath(source, folder)));
        Assert.Equal(before, State(source));
    }

    [Fact]
    public void TC_F_16_SourceFileThatDoesNotExist_FailsAsNotReadable()
    {
        using var folder = new TemporaryFolder();
        string source = Path.Combine(folder.Path, "SDIM0001.X3F");

        AssertNotReadable(source, folder);
    }

    [Fact]
    public void TC_F_16_SourceFileHeldOpenWithoutSharingByAnotherProgram_FailsAsNotReadable()
    {
        using var folder = new TemporaryFolder();
        string source = CopyOfTestFile(folder);

        using (new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            AssertNotReadable(source, folder);
        }
    }

    /// <summary>
    /// The result "failed" with the cause "source file not readable" and the
    /// message of Windows; no exception leaves the library (an exception
    /// would fail the test) and no file remains in the target folder.
    /// </summary>
    private static void AssertNotReadable(string source, TemporaryFolder folder)
    {
        var result = ConvertIntoFolder(source, folder);

        Assert.Equal(ResultStatus.Failed, result.Status);
        Assert.Equal(CauseCode.SourceFileNotReadable, result.Cause);
        Assert.False(string.IsNullOrWhiteSpace(result.CauseMessage));
        string targetFolder = Path.GetDirectoryName(TargetPath(source, folder))!;
        Assert.False(Directory.Exists(targetFolder) && Directory.EnumerateFileSystemEntries(targetFolder).Any());
    }

    /// <summary>A copy of the first file of the acceptance test set in <paramref name="folder"/>.</summary>
    private static string CopyOfTestFile(TemporaryFolder folder)
    {
        string testFile = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        string copy = Path.Combine(folder.Path, Path.GetFileName(testFile));
        File.Copy(testFile, copy);
        File.SetAttributes(copy, FileAttributes.Normal);
        return copy;
    }

    /// <summary>Checksum of the content, size and time of last change of a file.</summary>
    private static (string Checksum, long Size, DateTime LastWriteTime) State(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return (Convert.ToHexString(SHA256.HashData(stream)), new FileInfo(path).Length, File.GetLastWriteTimeUtc(path));
    }
}
