using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Batch;
using Xunit;

namespace MerrillConverter.Core.Tests.Conversion;

/// <summary>
/// Writing of a target file under a temporary name with a stand-in writer
/// (WP-5.2; SRS-JOB-008, SRS-JOB-012, SRS-JOB-016, SRS-JOB-017). The file
/// tests with the real conversion follow in TC-F-07, TC-F-11 to TC-F-13.
/// </summary>
public class SafeFileWriterTests
{
    private static readonly byte[] NewContent = [.. Enumerable.Range(0, 300_000).Select(i => (byte)i)];
    private static readonly byte[] OldContent = [1, 2, 3];

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    // The file appears under its final name with its whole content; missing
    // directories are created (SRS-JOB-008); no temporary file remains.
    [Fact]
    public void Write_TargetDirectoryMissing_CreatesItAndWritesFile()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "Out", "Holiday", "A", "SDIM0001.dng");

        SafeFileWriter.Write(target, WriteInParts, TestToken);

        Assert.Equal(NewContent, File.ReadAllBytes(target));
        Assert.Equal([Path.Combine("Out", "Holiday", "A", "SDIM0001.dng")], folder.AllFiles());
    }

    // A name is valid up to 255 characters; the temporary name, which is
    // longer, must not make it fail.
    [Theory]
    [InlineData(218)]
    [InlineData(219)]
    [InlineData(255)]
    public void Write_LongName_IsWritten(int length)
    {
        using var folder = new TemporaryFolder();
        string name = new string('a', length - 4) + ".dng";
        string[] duringWriting = [];

        SafeFileWriter.Write(
            Path.Combine(folder.Path, name),
            stream =>
            {
                duringWriting = folder.AllFiles();
                WriteInParts(stream);
            },
            TestToken);

        string temporary = Assert.Single(duringWriting);
        Assert.InRange(temporary.Length, 1, 255);
        Assert.EndsWith(SafeFileWriter.TemporaryExtension, temporary, StringComparison.Ordinal);
        Assert.Equal([name], folder.AllFiles());
        Assert.Equal(NewContent, File.ReadAllBytes(Path.Combine(folder.Path, name)));
    }

    // While the content is written, it lies in a temporary file in the target
    // directory; no file exists under the final name yet (SRS-JOB-012).
    [Fact]
    public void Write_DuringWriting_OnlyTemporaryFileExists()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");
        string[] duringWriting = [];

        SafeFileWriter.Write(
            target,
            stream =>
            {
                stream.Write(NewContent, 0, 1000);
                stream.Flush();
                duringWriting = folder.AllFiles();
                stream.Write(NewContent, 1000, NewContent.Length - 1000);
            },
            TestToken);

        string temporary = Assert.Single(duringWriting);
        Assert.StartsWith("SDIM0001.dng.", temporary, StringComparison.Ordinal);
        Assert.EndsWith(SafeFileWriter.TemporaryExtension, temporary, StringComparison.Ordinal);
        Assert.Equal(["SDIM0001.dng"], folder.AllFiles());
    }

    // An existing target file stays unchanged while the new file is written
    // and is replaced only by the complete file (SRS-JOB-012, rule "overwrite").
    [Fact]
    public void Write_TargetExists_ReplacedOnlyByCompleteFile()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");
        File.WriteAllBytes(target, OldContent);
        byte[] duringWriting = [];

        SafeFileWriter.Write(
            target,
            stream =>
            {
                stream.Write(NewContent, 0, 1000);
                duringWriting = File.ReadAllBytes(target);
                stream.Write(NewContent, 1000, NewContent.Length - 1000);
            },
            TestToken);

        Assert.Equal(OldContent, duringWriting);
        Assert.Equal(NewContent, File.ReadAllBytes(target));
        Assert.Equal(["SDIM0001.dng"], folder.AllFiles());
    }

    // TC-U-116: a file that appears while the new one is written stays
    // unchanged with the rules "skip" and "rename" (SRS-JOB-010).
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void TC_U_116_FileAppearsDuringWriting_IsNotReplaced(int otherPaths)
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");
        string[] others = [.. Enumerable.Range(1, otherPaths).Select(n => Path.Combine(folder.Path, $"SDIM0001 ({n}).dng"))];
        string[] existing = [target, .. others.SkipLast(1)];

        string? written = SafeFileWriter.Write(
            new TargetFile(target, ReplacesExisting: false, otherPaths == 0 ? null : others),
            stream =>
            {
                WriteInParts(stream);
                foreach (string path in existing) File.WriteAllBytes(path, OldContent);
            },
            TestToken);

        Assert.Equal(others.LastOrDefault(), written);
        Assert.All(existing, path => Assert.Equal(OldContent, File.ReadAllBytes(path)));
        if (written is not null) Assert.Equal(NewContent, File.ReadAllBytes(written));
        Assert.Equal(existing.Length + (written is null ? 0 : 1), folder.AllFiles().Length);
    }

    // TC-U-116: nothing is in the way, so the file gets its name.
    [Fact]
    public void TC_U_116_NoFileAppears_IsWrittenUnderItsName()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");

        Assert.Equal(target, SafeFileWriter.Write(new TargetFile(target, ReplacesExisting: false), WriteInParts, TestToken));

        Assert.Equal(NewContent, File.ReadAllBytes(target));
        Assert.Equal(["SDIM0001.dng"], folder.AllFiles());
    }

    // TC-U-116: a directory with the name is no DNG file that could be
    // skipped; the failure is reported.
    [Fact]
    public void TC_U_116_FinalNameIsDirectory_IsWriteFailed()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");
        Directory.CreateDirectory(target);

        var exception = Assert.Throws<ConversionException>(
            () => SafeFileWriter.Write(new TargetFile(target, ReplacesExisting: false), WriteInParts, TestToken));

        Assert.Equal(CauseCode.WriteFailed, exception.Cause);
        Assert.Empty(folder.AllFiles());
    }

    // An exception of the writer in the middle of the file is passed on; the
    // partly written file is deleted; an existing file stays (SRS-JOB-016).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Write_ExceptionInMiddle_PassedOnAndNoPartlyWrittenFileRemains(bool targetExists)
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "Out", "SDIM0001.dng");
        if (targetExists)
        {
            folder.CreateFile(Path.Combine("Out", "SDIM0001.dng"), "old");
        }

        var exception = Assert.Throws<InvalidOperationException>(() => SafeFileWriter.Write(
            target,
            stream =>
            {
                stream.Write(NewContent, 0, 100_000);
                throw new InvalidOperationException("Broken in the middle.");
            },
            TestToken));

        Assert.Equal("Broken in the middle.", exception.Message);
        AssertOnlyOldFileRemains(folder, targetExists);
    }

    // An error of the file system while the content is written (for example
    // a full disk) is the failure to write with the message of Windows
    // (SRS-JOB-016, SRS-JOB-020).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Write_IoErrorInMiddle_IsWriteFailedWithMessage(bool targetExists)
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "Out", "SDIM0001.dng");
        if (targetExists)
        {
            folder.CreateFile(Path.Combine("Out", "SDIM0001.dng"), "old");
        }

        var exception = Assert.Throws<ConversionException>(() => SafeFileWriter.Write(
            target,
            stream =>
            {
                stream.Write(NewContent, 0, 100_000);
                throw new IOException("There is not enough space on the disk.");
            },
            TestToken));

        Assert.Equal(CauseCode.WriteFailed, exception.Cause);
        Assert.Equal("There is not enough space on the disk.", exception.Message);
        Assert.IsType<IOException>(exception.InnerException);
        AssertOnlyOldFileRemains(folder, targetExists);
    }

    // A cancel in the middle of the file: the partly written file is deleted;
    // an existing file stays (SRS-JOB-017).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Write_CancelInMiddle_NoPartlyWrittenFileRemains(bool targetExists)
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "Out", "SDIM0001.dng");
        if (targetExists)
        {
            folder.CreateFile(Path.Combine("Out", "SDIM0001.dng"), "old");
        }

        using var cancellation = new CancellationTokenSource();

        Assert.Throws<OperationCanceledException>(() => SafeFileWriter.Write(
            target,
            stream =>
            {
                stream.Write(NewContent, 0, 100_000);
                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            },
            cancellation.Token));

        AssertOnlyOldFileRemains(folder, targetExists);
    }

    // TC-U-118: a cancel ends the writing also when the writer does not check
    // the signal itself; no partly written file remains (SRS-JOB-017).
    [Fact]
    public void TC_U_118_CancelBetweenTwoWrites_TheNextWriteEnds()
    {
        using var folder = new TemporaryFolder();
        using var cancellation = new CancellationTokenSource();
        bool wentOn = false;

        Assert.Throws<OperationCanceledException>(() => SafeFileWriter.Write(
            Path.Combine(folder.Path, "SDIM0001.dng"),
            stream =>
            {
                stream.Write(NewContent);
                cancellation.Cancel();
                stream.Write(NewContent);
                wentOn = true;
            },
            cancellation.Token));

        Assert.False(wentOn);
        Assert.Empty(folder.AllFiles());
    }

    // TC-U-118: a file longer than several parts gets its whole content.
    [Fact]
    public void TC_U_118_FileOfSeveralParts_HasItsWholeContent()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");
        byte[] content = new byte[2 * SafeFileWriter.PartLength + 12_345];
        new Random(1).NextBytes(content);

        SafeFileWriter.Write(
            target,
            stream =>
            {
                stream.Write(content, 0, 1000);
                stream.Write(content, 1000, content.Length - 1000);
            },
            TestToken);

        Assert.True(content.AsSpan().SequenceEqual(File.ReadAllBytes(target)));
        Assert.Equal(["SDIM0001.dng"], folder.AllFiles());
    }

    // A cancel after the content is written but before the renaming: the file
    // is not completed (SRS-JOB-017).
    [Fact]
    public void Write_CancelAfterContent_FileIsNotRenamed()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");
        using var cancellation = new CancellationTokenSource();

        Assert.Throws<OperationCanceledException>(() => SafeFileWriter.Write(
            target,
            stream =>
            {
                stream.Write(NewContent);
                cancellation.Cancel();
            },
            cancellation.Token));

        Assert.Empty(folder.AllFiles());
    }

    // Cancelled before the start: nothing is created, not even the directory.
    [Fact]
    public void Write_CancelledBeforeStart_CreatesNothing()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "Out", "SDIM0001.dng");
        bool called = false;

        Assert.Throws<OperationCanceledException>(() => SafeFileWriter.Write(
            target,
            _ => called = true,
            new CancellationToken(canceled: true)));

        Assert.False(called);
        Assert.Empty(Directory.GetFileSystemEntries(folder.Path));
    }

    // The target directory cannot be created because a file has its name:
    // the failure to write with the message of Windows (SRS-JOB-016).
    [Fact]
    public void Write_TargetDirectoryCannotBeCreated_IsWriteFailedWithMessage()
    {
        using var folder = new TemporaryFolder();
        folder.CreateFile("Out", "a file, not a directory");
        bool called = false;

        var exception = Assert.Throws<ConversionException>(() => SafeFileWriter.Write(
            Path.Combine(folder.Path, "Out", "Holiday", "SDIM0001.dng"),
            _ => called = true,
            TestToken));

        Assert.Equal(CauseCode.WriteFailed, exception.Cause);
        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        Assert.False(called);
        Assert.Equal(["Out"], folder.AllFiles());
    }

    // The final name cannot be taken because a directory has it: the failure
    // to write with the message of Windows; the temporary file is deleted.
    [Fact]
    public void Write_FinalNameIsDirectory_IsWriteFailedAndNoFileRemains()
    {
        using var folder = new TemporaryFolder();
        string target = Path.Combine(folder.Path, "SDIM0001.dng");
        Directory.CreateDirectory(target);

        var exception = Assert.Throws<ConversionException>(() => SafeFileWriter.Write(target, WriteInParts, TestToken));

        Assert.Equal(CauseCode.WriteFailed, exception.Cause);
        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
        Assert.Empty(folder.AllFiles());
        Assert.True(Directory.Exists(target));
    }

    private static void WriteInParts(Stream stream)
    {
        for (int offset = 0; offset < NewContent.Length; offset += 65536)
        {
            stream.Write(NewContent, offset, Math.Min(65536, NewContent.Length - offset));
        }
    }

    private static void AssertOnlyOldFileRemains(TemporaryFolder folder, bool targetExists)
    {
        if (targetExists)
        {
            Assert.Equal([Path.Combine("Out", "SDIM0001.dng")], folder.AllFiles());
            Assert.Equal("old", File.ReadAllText(Path.Combine(folder.Path, "Out", "SDIM0001.dng")));
        }
        else
        {
            Assert.Empty(folder.AllFiles());
        }
    }
}
