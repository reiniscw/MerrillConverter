using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using MerrillConverter.Core;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Files;
using Xunit;

namespace MerrillConverter.App.Tests.Files;

/// <summary>
/// Failures to write the DNG in a run with the real conversion, caused by a
/// file lock and by the access rights of Windows (WP-5.6; TC-F-12 of section
/// 6.4 of the test concept). The test files are only read.
/// </summary>
/// <remarks>The colour noise reduction is switched off to keep the conversions short.</remarks>
public class TargetFileTests
{
    private static readonly ConversionOptions Options = new() { ColorNoiseReduction = false };

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    // TC-F-12: the target file of the first file exists and is held open by
    // another program without sharing; the rule is "overwrite". The first file
    // fails with the cause of a failure to write and the message of Windows;
    // the existing file is unchanged; no partly written file remains; the
    // other file of the run is converted (SRS-JOB-016).
    [Fact]
    public async Task TC_F_12_TargetFileHeldOpenWithoutSharing_FailsAsWriteFailed_LeavesItUnchanged_OtherFileIsConverted()
    {
        string first = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        string second = TestFiles.Require(TestFiles.AcceptanceTestSet[1]);
        using var folder = new TemporaryFolder();
        string targetDirectory = Path.Combine(folder.Path, "target");
        Directory.CreateDirectory(targetDirectory);
        string existing = Path.Combine(targetDirectory, Path.GetFileNameWithoutExtension(first) + RunPlan.DngExtension);
        File.WriteAllBytes(existing, [.. Enumerable.Range(0, 4096).Select(i => (byte)i)]);
        File.SetLastWriteTimeUtc(existing, new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var before = State(existing);

        var fileList = new FileList();
        fileList.AddFiles([first, second]);
        RunPlan plan = RunPlan.Create(fileList.Entries, targetDirectory, ExistingTargetFileRule.Overwrite);
        Assert.Equal(existing, plan.Files[0].TargetPath);

        IReadOnlyList<ConversionResult> results;
        using (new FileStream(existing, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            results = await ExecuteAsync(plan);
        }

        AssertWriteFailed(results[0]);
        Assert.Equal(ResultStatus.Converted, results[1].Status);
        Assert.Equal(before, State(existing));
        Assert.Equal(
            new[] { existing, plan.Files[1].TargetPath }.Order(StringComparer.OrdinalIgnoreCase),
            Directory.EnumerateFiles(targetDirectory, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase));
    }

    // TC-F-12: a run into a target directory in which the user has no right to
    // create files or directories. The file that goes directly into it fails
    // with the cause of a failure to write and the message of Windows; no
    // partly written file remains. The other file of the run was added with
    // its directory; its target lies in a subdirectory that existed before the
    // right was taken away and that stays writable, so it is converted
    // (SRS-JOB-016).
    [Fact]
    public async Task TC_F_12_TargetDirectoryWithoutTheRightToWrite_FailsAsWriteFailed_OtherFileIsConverted()
    {
        string first = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        string second = TestFiles.Require(TestFiles.AcceptanceTestSet[1]);
        using var folder = new TemporaryFolder();

        // The second file in a directory of its own, added with the directory.
        string addedDirectory = Path.Combine(folder.Path, "Photos");
        string copy = Path.Combine(addedDirectory, "Trip", Path.GetFileName(second));
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(second, copy);
        File.SetAttributes(copy, FileAttributes.Normal);

        var fileList = new FileList();
        fileList.AddFiles([first]);
        fileList.AddDirectory(addedDirectory, includeSubdirectories: true);
        string targetDirectory = Path.Combine(folder.Path, "target");
        RunPlan plan = RunPlan.Create(fileList.Entries, targetDirectory, ExistingTargetFileRule.Skip);
        Assert.Equal(targetDirectory, Path.GetDirectoryName(plan.Files[0].TargetPath));
        Assert.Equal(Path.Combine(targetDirectory, "Photos", "Trip"), Path.GetDirectoryName(plan.Files[1].TargetPath));
        Directory.CreateDirectory(Path.Combine(targetDirectory, "Photos"));

        IReadOnlyList<ConversionResult> results;
        var directory = new DirectoryInfo(targetDirectory);
        var rule = new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!,
            FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories,
            InheritanceFlags.None,
            PropagationFlags.None,
            AccessControlType.Deny);
        DirectorySecurity security = directory.GetAccessControl();
        security.AddAccessRule(rule);
        directory.SetAccessControl(security);
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(targetDirectory, "probe.txt"), "probe"));

            results = await ExecuteAsync(plan);
        }
        finally
        {
            security.RemoveAccessRule(rule);
            directory.SetAccessControl(security);
        }

        AssertWriteFailed(results[0]);
        Assert.Equal(ResultStatus.Converted, results[1].Status);
        Assert.Equal(
            [plan.Files[1].TargetPath],
            Directory.EnumerateFiles(targetDirectory, "*", SearchOption.AllDirectories));
    }

    private static Task<IReadOnlyList<ConversionResult>> ExecuteAsync(RunPlan plan) =>
        new ConversionRun(new FileConverter())
            .ExecuteAsync(plan, Options, parallelConversions: 2, TestToken)
            .WaitAsync(TimeSpan.FromMinutes(5), TestToken);

    /// <summary>"Failed" with the cause of a failure to write and the message of Windows.</summary>
    private static void AssertWriteFailed(ConversionResult result)
    {
        Assert.Equal(ResultStatus.Failed, result.Status);
        Assert.Equal(CauseCode.WriteFailed, result.Cause);
        Assert.False(string.IsNullOrWhiteSpace(result.CauseMessage));
    }

    /// <summary>Checksum of the content, size and time of last change of a file.</summary>
    private static (string Checksum, long Size, DateTime LastWriteTime) State(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return (Convert.ToHexString(SHA256.HashData(stream)), new FileInfo(path).Length, File.GetLastWriteTimeUtc(path));
    }
}
