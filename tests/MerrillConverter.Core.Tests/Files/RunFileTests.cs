using System.Security.Cryptography;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Batch;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// File tests of the run and of the safe writing with the real conversion
/// (WP-5.2, WP-5.6; section 6.4 of the test concept). TC-F-12 and TC-F-15 use
/// file locks, access rights and the system information of Windows and lie in
/// the test project of the application; TC-F-13 is in
/// <see cref="RunCancelFileTests"/>.
/// </summary>
/// <remarks>
/// The colour noise reduction is switched off: no test case here demands the
/// default options, and without it a conversion is several seconds shorter.
/// </remarks>
public class RunFileTests
{
    private static readonly ConversionOptions Options = new() { ColorNoiseReduction = false };

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    /// <summary>The defective files of TC-F-07.</summary>
    public enum DefectiveFile
    {
        CutOffAtAQuarter,
        CutOffAtHalf,
        CutOff100BytesBeforeItsEnd,
        ThreeBytes,
        DamagedRawImage,
    }

    // TC-F-07: a defective file fails with a cause that names what is missing
    // or cannot be read; no exception leaves the library (it would fail the
    // test) and no file remains in the target folder (SRS-X3F-009,
    // SRS-JOB-015, SRS-JOB-016).
    [Theory]
    [InlineData(DefectiveFile.CutOffAtAQuarter, CauseCode.FileHeaderMissing)]
    [InlineData(DefectiveFile.CutOffAtHalf, CauseCode.FileHeaderMissing)]
    [InlineData(DefectiveFile.CutOff100BytesBeforeItsEnd, CauseCode.FileHeaderMissing)]
    [InlineData(DefectiveFile.ThreeBytes, CauseCode.NotAnX3fFile)]
    [InlineData(DefectiveFile.DamagedRawImage, CauseCode.RawImageMissing)]
    public void TC_F_07_DefectiveFile_FailsWithItsCause_AndLeavesNoFileInTheTargetFolder(DefectiveFile defect, CauseCode expected)
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        long length = new FileInfo(source).Length;
        using var files = new DefectiveFiles();
        string defective = defect switch
        {
            DefectiveFile.CutOffAtAQuarter => files.CutOff(source, length / 4),
            DefectiveFile.CutOffAtHalf => files.CutOff(source, length / 2),
            DefectiveFile.CutOff100BytesBeforeItsEnd => files.CutOff(source, length - 100),
            DefectiveFile.ThreeBytes => files.CutOff(source, 3),
            _ => files.WithDamagedRawImage(source),
        };
        string targetFolder = Path.Combine(files.Folder, "target");
        string target = Path.Combine(targetFolder, Path.GetFileNameWithoutExtension(defective) + RunPlan.DngExtension);

        ConversionResult result = new FileConverter().Convert(defective, target, Options, null, TestToken);

        Assert.Equal(ResultStatus.Failed, result.Status);
        Assert.Equal(expected, result.Cause);
        Assert.False(string.IsNullOrWhiteSpace(result.CauseMessage));
        Assert.Empty(result.Notes);
        Assert.False(Directory.Exists(targetFolder) && Directory.EnumerateFileSystemEntries(targetFolder).Any(),
            $"The target folder holds: {string.Join(", ", Directory.Exists(targetFolder) ? Directory.EnumerateFileSystemEntries(targetFolder) : [])}");
    }

    // TC-F-22: the result "converted" names the DNG file that was written,
    // for "rename" the one with the number (SRS-JOB-023).
    [Fact]
    public async Task TC_F_22_Converted_NamesTheWrittenDngFile()
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        using var files = new DefectiveFiles();
        string name = Path.GetFileNameWithoutExtension(source), target = Path.Combine(files.Folder, name + RunPlan.DngExtension);
        (ExistingTargetFileRule Rule, ResultStatus Status, string File)[] steps =
        [
            (ExistingTargetFileRule.Skip, ResultStatus.Converted, target),
            (ExistingTargetFileRule.Skip, ResultStatus.Skipped, target),
            (ExistingTargetFileRule.Overwrite, ResultStatus.Converted, target),
            (ExistingTargetFileRule.Rename, ResultStatus.Converted, Path.Combine(files.Folder, name + " (1)" + RunPlan.DngExtension)),
        ];

        foreach (var (rule, status, file) in steps)
        {
            DateTime before = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue;
            RunPlan plan = RunPlan.Create([new FileListEntry(source, null)], files.Folder, rule);
            ConversionResult result = Assert.Single(await new ConversionRun(new FileConverter()).ExecuteAsync(plan, Options, 1, TestToken));

            Assert.Equal(status, result.Status);
            Assert.Equal(status == ResultStatus.Converted ? file : null, result.WrittenFile);
            Assert.Equal(status == ResultStatus.Skipped ? file : null, result.ExistingFile);
            Assert.True(File.Exists(file));
            Assert.Equal(status == ResultStatus.Converted, File.GetLastWriteTimeUtc(file) > before);
        }

        Assert.Equal(2, Directory.GetFiles(files.Folder, "*.dng").Length);
    }

    // TC-F-25: the drive does not report the existing DNG files when the run is
    // planned. They are replaced only with the rule "overwrite" (SRS-JOB-010).
    [Theory]
    [InlineData(ExistingTargetFileRule.Skip)]
    [InlineData(ExistingTargetFileRule.Overwrite)]
    [InlineData(ExistingTargetFileRule.Rename)]
    public async Task TC_F_25_ExistingFilesNotReportedAtTheStart_AreReplacedOnlyWithOverwrite(ExistingTargetFileRule rule)
    {
        string source = TestFiles.Require(TestFiles.AcceptanceTestSet[0]);
        using var files = new DefectiveFiles();
        string name = Path.GetFileNameWithoutExtension(source);
        string PathOf(string suffix) => Path.Combine(files.Folder, name + suffix + RunPlan.DngExtension);
        string[] existing = [PathOf(""), PathOf(" (1)")];
        foreach (string path in existing) File.WriteAllText(path, "edited");

        RunPlan plan = RunPlan.Create([new FileListEntry(source, null)], files.Folder, rule, _ => false);
        ConversionResult result = Assert.Single(await new ConversionRun(new FileConverter()).ExecuteAsync(plan, Options, 1, TestToken));

        string? written = rule switch
        {
            ExistingTargetFileRule.Overwrite => existing[0],
            ExistingTargetFileRule.Rename => PathOf(" (2)"),
            _ => null,
        };
        Assert.Equal(written is null ? ResultStatus.Skipped : ResultStatus.Converted, result.Status);
        Assert.Equal(written, result.WrittenFile);
        Assert.Equal(written is null ? existing[0] : null, result.ExistingFile);
        Assert.All(existing.Where(path => path != written), path => Assert.Equal("edited", File.ReadAllText(path)));
        if (written is not null) CompleteDng.Check(written, decodeRawImage: false);
        Assert.Equal(existing.Length + (rule == ExistingTargetFileRule.Rename ? 1 : 0), Directory.GetFiles(files.Folder).Length);
    }

    // TC-F-10: a run with all test files, added with their directory and its
    // subdirectories, a file that is not an X3F file under the name ".x3f"
    // and a cut-off file, into a target directory that does not exist. The
    // target directory and the subdirectories are created; every test file is
    // "converted" at its target path; the two defective files are "failed"
    // with their cause; the run completes (SRS-JOB-008, SRS-JOB-013,
    // SRS-JOB-015).
    [Fact]
    public async Task TC_F_10_RunWithAllTestFilesAndTwoDefectiveFiles_IntoTargetDirectoryThatDoesNotExist_Completes()
    {
        TestFiles.SkipUnlessPresent();
        string testData = Path.TrimEndingDirectorySeparator(TestFiles.TestDataFolder!);
        var testFiles = new HashSet<string>(TestFiles.All.Select(TestFiles.FullPath), StringComparer.OrdinalIgnoreCase);
        using var files = new DefectiveFiles();
        string notX3f = Path.Combine(files.Folder, "NOTANX3F.x3f");
        File.WriteAllText(notX3f, "This file is not an X3F file.");
        string source = TestFiles.FullPath(TestFiles.AcceptanceTestSet[0]);
        string cutOff = files.CutOff(source, new FileInfo(source).Length / 2);
        string targetDirectory = Path.Combine(files.Folder, "target", "converted");

        // The test files with their directory and its subdirectories; the
        // folder of the reference DNGs holds no test file.
        var fileList = new FileList();
        fileList.AddDirectory(testData, includeSubdirectories: true);
        fileList.Remove([.. fileList.Entries.Where(entry => !testFiles.Contains(entry.SourcePath))]);
        Assert.Equal(testFiles.Order(StringComparer.OrdinalIgnoreCase), fileList.Entries.Select(entry => entry.SourcePath).Order(StringComparer.OrdinalIgnoreCase));
        fileList.AddFiles([notX3f, cutOff]);
        IReadOnlyList<FileListEntry> entries = fileList.Entries;

        RunPlan plan = RunPlan.Create(entries, targetDirectory, ExistingTargetFileRule.Skip);
        Assert.False(Directory.Exists(Path.Combine(files.Folder, "target")));
        var run = new ConversionRun(new FileConverter());
        var completed = new List<int>();
        run.FileCompleted += (_, e) => completed.Add(e.Index);

        IReadOnlyList<ConversionResult> results = await run
            .ExecuteAsync(plan, Options, parallelConversions: Math.Min(Environment.ProcessorCount, 4), TestToken)
            .WaitAsync(TimeSpan.FromMinutes(20), TestToken);

        // The run has completed: every file has exactly one result.
        Assert.Equal(entries.Count, results.Count);
        Assert.Equal(Enumerable.Range(0, entries.Count), completed.Order());

        var written = new List<string>();
        for (int i = 0; i < entries.Count; i++)
        {
            string sourcePath = entries[i].SourcePath;
            string targetPath = plan.Files[i].TargetPath;
            if (testFiles.Contains(sourcePath))
            {
                // Target directory + name of the added directory + relative path (SRS-JOB-006).
                string relative = Path.GetRelativePath(testData, sourcePath);
                Assert.Equal(
                    Path.Combine(targetDirectory, Path.GetFileName(testData), Path.ChangeExtension(relative, RunPlan.DngExtension)),
                    targetPath);
                Assert.True(results[i].Status == ResultStatus.Converted,
                    $"{relative}: {results[i].Status} {results[i].Cause} {results[i].CauseMessage}");
                Assert.True(File.Exists(targetPath), $"{targetPath} is missing.");
                CompleteDng.Check(targetPath);
                written.Add(targetPath);
            }
            else
            {
                Assert.Equal(ResultStatus.Failed, results[i].Status);
                Assert.Equal(sourcePath == notX3f ? CauseCode.NotAnX3fFile : CauseCode.FileHeaderMissing, results[i].Cause);
                Assert.False(File.Exists(targetPath));
            }
        }

        // The target directory and its subdirectories were created; nothing
        // else lies in them, no temporary file and no partly written file.
        Assert.Equal(testFiles.Count, written.Count);
        Assert.Equal(
            written.Order(StringComparer.OrdinalIgnoreCase),
            Directory.EnumerateFiles(targetDirectory, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase));
    }

    // TC-F-11: the target folder is observed until the run ends; then the run
    // is repeated with the rule "overwrite" over the DNG files of the first
    // run. At no time does a file under a final name exist that is not a
    // complete DNG; with "overwrite" the old file stays complete until the new
    // one replaces it; no temporary file is left (SRS-JOB-012).
    [Fact]
    public async Task TC_F_11_ObservedTargetFolder_HoldsOnlyCompleteDngsUnderFinalNames_AlsoWhenOverwriting()
    {
        TestFiles.SkipUnlessPresent();
        using var folder = new TemporaryFolder();
        string targetDirectory = Path.Combine(folder.Path, "target");
        var fileList = new FileList();
        fileList.AddFiles([TestFiles.FullPath(TestFiles.AcceptanceTestSet[0]), TestFiles.FullPath(TestFiles.AcceptanceTestSet[1])]);
        string[] finalNames = [.. fileList.Entries.Select(entry => Path.GetFileNameWithoutExtension(entry.SourcePath) + RunPlan.DngExtension)];

        // First run: new files. A file under its final name is read and
        // checked as soon as the observer sees it.
        RunPlan firstPlan = RunPlan.Create(fileList.Entries, targetDirectory, ExistingTargetFileRule.Skip);
        TargetFolderObserver first = await ObserveRunAsync(firstPlan, Options, targetDirectory, readNewFinalFiles: true, mustAlwaysExist: []);

        Assert.Empty(first.Violations);
        Assert.True(first.TemporaryFilesSeen > 0, "The observer has not seen a file while it was written.");
        Dictionary<string, FileState> afterFirst = Snapshot(targetDirectory);
        Assert.Equal(finalNames.Order(StringComparer.OrdinalIgnoreCase), afterFirst.Keys.Order(StringComparer.OrdinalIgnoreCase));
        foreach (string name in finalNames)
        {
            Assert.Equal(new[] { afterFirst[name] }, first.StatesSeen[name]);
            CompleteDng.Check(Path.Combine(targetDirectory, name), decodeRawImage: true);
        }

        // The old files get a time of last change of their own, so that the
        // observer can tell them from the new ones.
        var oldTime = new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var oldChecksums = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in finalNames)
        {
            File.SetLastWriteTimeUtc(Path.Combine(targetDirectory, name), oldTime);
            oldChecksums[name] = Checksum(Path.Combine(targetDirectory, name));
        }
        Dictionary<string, FileState> old = Snapshot(targetDirectory);

        // Second run: "overwrite" with other options, so that the new DNG
        // files differ from the old ones. The observer does not open the
        // files: an open handle on the old file would prevent its replacement
        // (that is the case of TC-F-12).
        RunPlan secondPlan = RunPlan.Create(fileList.Entries, targetDirectory, ExistingTargetFileRule.Overwrite);
        Assert.All(secondPlan.Files, file => Assert.False(file.IsSkipped));
        TargetFolderObserver second = await ObserveRunAsync(
            secondPlan, Options with { DarkToneDesaturation = false }, targetDirectory, readNewFinalFiles: false, mustAlwaysExist: finalNames);

        Assert.Empty(second.Violations);
        Assert.True(second.TemporaryFilesSeen > 0, "The observer has not seen a file while it was written.");
        Dictionary<string, FileState> afterSecond = Snapshot(targetDirectory);
        Assert.Equal(finalNames.Order(StringComparer.OrdinalIgnoreCase), afterSecond.Keys.Order(StringComparer.OrdinalIgnoreCase));
        foreach (string name in finalNames)
        {
            // The final name held the old file and then the new one, nothing else.
            Assert.NotEqual(old[name], afterSecond[name]);
            Assert.Subset(new HashSet<FileState> { old[name], afterSecond[name] }, second.StatesSeen[name]);
            Assert.Contains(old[name], second.StatesSeen[name]);
            Assert.NotEqual(oldChecksums[name], Checksum(Path.Combine(targetDirectory, name)));
            CompleteDng.Check(Path.Combine(targetDirectory, name), decodeRawImage: true);
        }
    }

    /// <summary>Executes a run while an observer watches the target folder; all files must be converted.</summary>
    private static async Task<TargetFolderObserver> ObserveRunAsync(
        RunPlan plan, ConversionOptions options, string targetDirectory, bool readNewFinalFiles, IReadOnlyList<string> mustAlwaysExist)
    {
        var observer = new TargetFolderObserver(targetDirectory, readNewFinalFiles, mustAlwaysExist);
        IReadOnlyList<ConversionResult> results;
        try
        {
            results = await new ConversionRun(new FileConverter())
                .ExecuteAsync(plan, options, parallelConversions: 2, TestToken)
                .WaitAsync(TimeSpan.FromMinutes(5), TestToken);
        }
        finally
        {
            observer.Stop();
        }

        Assert.All(results, result => Assert.Equal(ResultStatus.Converted, result.Status));
        Assert.True(observer.Rounds > 0);
        return observer;
    }

    /// <summary>Name, size and time of last change of the files of a folder, from its directory entries.</summary>
    private static Dictionary<string, FileState> Snapshot(string folder) =>
        new DirectoryInfo(folder).GetFiles().ToDictionary(file => file.Name, FileState.Of, StringComparer.OrdinalIgnoreCase);

    private static string Checksum(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    /// <summary>Size and time of last change of a file as its directory entry tells them.</summary>
    private readonly record struct FileState(long Length, DateTime LastWriteTimeUtc)
    {
        public static FileState Of(FileInfo file) => new(file.Length, file.LastWriteTimeUtc);
    }

    /// <summary>
    /// Watches a target folder on a thread of its own, as often as it can,
    /// until it is stopped. It reads the directory entries only; with
    /// <c>readNewFinalFiles</c> it also reads every file under a final name
    /// once, when it first sees it, and checks that it is a complete DNG.
    /// </summary>
    private sealed class TargetFolderObserver
    {
        private readonly string _folder;
        private readonly bool _readNewFinalFiles;
        private readonly IReadOnlyList<string> _mustAlwaysExist;
        private readonly Thread _thread;
        private readonly HashSet<string> _temporaryFiles = new(StringComparer.OrdinalIgnoreCase);
        private volatile bool _stop;

        public TargetFolderObserver(string folder, bool readNewFinalFiles, IReadOnlyList<string> mustAlwaysExist)
        {
            _folder = folder;
            _readNewFinalFiles = readNewFinalFiles;
            _mustAlwaysExist = mustAlwaysExist;
            _thread = new Thread(Observe) { IsBackground = true, Name = "Target folder observer" };
            _thread.Start();
        }

        /// <summary>Every state seen per final name.</summary>
        public Dictionary<string, HashSet<FileState>> StatesSeen { get; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>What was found wrong.</summary>
        public List<string> Violations { get; } = [];

        /// <summary>The number of temporary files seen.</summary>
        public int TemporaryFilesSeen => _temporaryFiles.Count;

        /// <summary>The number of times the folder was looked at.</summary>
        public int Rounds { get; private set; }

        /// <summary>Stops the observation and looks a last time, at the folder as the run has left it.</summary>
        public void Stop()
        {
            _stop = true;
            _thread.Join();
            Look();
            Rounds++;
        }

        private void Observe()
        {
            while (!_stop)
            {
                try
                {
                    Look();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // The folder changed while it was read; look again.
                    continue;
                }

                Rounds++;
                Thread.Sleep(1);
            }
        }

        private void Look()
        {
            FileInfo[] files = Directory.Exists(_folder) ? new DirectoryInfo(_folder).GetFiles("*", SearchOption.AllDirectories) : [];
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (FileInfo file in files)
            {
                string name = Path.GetRelativePath(_folder, file.FullName);
                if (name.EndsWith(SafeFileWriter.TemporaryExtension, StringComparison.OrdinalIgnoreCase))
                {
                    _temporaryFiles.Add(name);
                    continue;
                }

                if (!name.EndsWith(RunPlan.DngExtension, StringComparison.OrdinalIgnoreCase))
                {
                    Violations.Add($"Unexpected file {name}.");
                    continue;
                }

                present.Add(name);
                if (!StatesSeen.TryGetValue(name, out HashSet<FileState>? states))
                {
                    StatesSeen[name] = states = [];
                    if (_readNewFinalFiles)
                    {
                        CheckComplete(file.FullName, name);
                    }
                }
                states.Add(FileState.Of(file));
            }

            foreach (string name in _mustAlwaysExist.Where(name => !present.Contains(name)))
            {
                Violations.Add($"{name} did not exist at one moment.");
            }
        }

        private void CheckComplete(string path, string name)
        {
            try
            {
                byte[] bytes;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bytes = new byte[stream.Length];
                    stream.ReadExactly(bytes);
                }

                CompleteDng.Check(bytes);
            }
            catch (Exception ex)
            {
                Violations.Add($"{name} was not a complete DNG when it appeared: {ex.Message}");
            }
        }
    }
}
