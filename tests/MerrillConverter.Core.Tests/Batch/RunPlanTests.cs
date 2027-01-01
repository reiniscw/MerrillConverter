using MerrillConverter.Core.Batch;
using Xunit;

namespace MerrillConverter.Core.Tests.Batch;

/// <summary>Target paths and the rule for existing target files (WP-5.4; SRS-JOB-004 to SRS-JOB-011).</summary>
public class RunPlanTests
{
    private const string Target = @"D:\Out";

    // TC-U-72: without a target directory the DNG file lies beside its X3F
    // file, however it was added (SRS-JOB-004, SRS-JOB-009).
    [Theory]
    [InlineData(@"C:\Photos\SDIM0001.X3F", null, @"C:\Photos\SDIM0001.dng")]
    [InlineData(@"C:\Photos\Holiday\SDIM0002.x3f", @"C:\Photos\Holiday", @"C:\Photos\Holiday\SDIM0002.dng")]
    [InlineData(@"C:\Photos\Holiday\A\B\C\SDIM0003.X3f", @"C:\Photos\Holiday", @"C:\Photos\Holiday\A\B\C\SDIM0003.dng")]
    [InlineData(@"E:\DCIM\100SIGMA\SDIM0004.X3F", @"E:\", @"E:\DCIM\100SIGMA\SDIM0004.dng")]
    public void TC_U_72_NoTargetDirectory_BesideX3fFile(string source, string? addedDirectory, string expected)
    {
        Assert.Equal(expected, RunPlan.GetTargetPath(new FileListEntry(source, addedDirectory), null));
    }

    // TC-U-72: an individually added file goes directly into the target
    // directory (SRS-JOB-005).
    [Theory]
    [InlineData(@"C:\Photos\Holiday\SDIM0001.X3F")]
    [InlineData(@"E:\SDIM0001.x3f")]
    public void TC_U_72_IndividualFile_DirectlyInTargetDirectory(string source)
    {
        Assert.Equal(@"D:\Out\SDIM0001.dng", RunPlan.GetTargetPath(new FileListEntry(source, null), Target));
        Assert.Equal(@"D:\Out\SDIM0001.dng", RunPlan.GetTargetPath(new FileListEntry(source, null), Target + @"\"));
    }

    // TC-U-72: a file of an added directory goes to the target directory +
    // name of the added directory + its relative path, at the top level and
    // three levels down (SRS-JOB-006, SRS-JOB-009).
    [Theory]
    [InlineData(@"C:\Photos\Holiday\SDIM0001.X3F", @"D:\Out\Holiday\SDIM0001.dng")]
    [InlineData(@"C:\Photos\Holiday\A\B\C\SDIM0002.x3f", @"D:\Out\Holiday\A\B\C\SDIM0002.dng")]
    public void TC_U_72_FileOfAddedDirectory_UnderNameOfDirectoryAndRelativePath(string source, string expected)
    {
        Assert.Equal(expected, RunPlan.GetTargetPath(new FileListEntry(source, @"C:\Photos\Holiday"), Target));
    }

    // TC-U-72: the added directory is the root of a drive, which has no name:
    // the relative path follows the target directory directly (SRS-JOB-007).
    [Theory]
    [InlineData(@"E:\SDIM0001.X3F", @"D:\Out\SDIM0001.dng")]
    [InlineData(@"E:\DCIM\100SIGMA\SDIM0002.X3F", @"D:\Out\DCIM\100SIGMA\SDIM0002.dng")]
    [InlineData(@"E:\DCIM\100SIGMA\A\B\SDIM0003.X3F", @"D:\Out\DCIM\100SIGMA\A\B\SDIM0003.dng")]
    public void TC_U_72_AddedDirectoryIsDriveRoot_RelativePathDirectlyInTargetDirectory(string source, string expected)
    {
        Assert.Equal(expected, RunPlan.GetTargetPath(new FileListEntry(source, @"E:\"), Target));
    }

    // TC-U-72: the name is that of the X3F file with the extension ".dng"
    // (SRS-JOB-009), also for names with further dots.
    [Theory]
    [InlineData(@"C:\Photos\SDIM0001.X3F", @"D:\Out\SDIM0001.dng")]
    [InlineData(@"C:\Photos\Trip.2024.sdim0001.x3f", @"D:\Out\Trip.2024.sdim0001.dng")]
    public void TC_U_72_NameOfX3fFileWithExtensionDng(string source, string expected)
    {
        Assert.Equal(expected, RunPlan.GetTargetPath(new FileListEntry(source, null), Target));
    }

    // TC-U-72: the planned run uses these target paths when no target file
    // exists, in the order of the file list.
    [Fact]
    public void TC_U_72_PlanWithoutExistingFiles_UsesTargetPaths()
    {
        FileListEntry[] files =
        [
            new(@"C:\Photos\SDIM0001.X3F", null),
            new(@"C:\Photos\Holiday\A\SDIM0002.X3F", @"C:\Photos\Holiday"),
            new(@"E:\DCIM\SDIM0003.X3F", @"E:\"),
        ];

        RunPlan plan = RunPlan.Create(files, Target, ExistingTargetFileRule.Skip, _ => false);

        Assert.Equal(
            [
                new PlannedFile(@"C:\Photos\SDIM0001.X3F", @"D:\Out\SDIM0001.dng", false, null),
                new PlannedFile(@"C:\Photos\Holiday\A\SDIM0002.X3F", @"D:\Out\Holiday\A\SDIM0002.dng", false, null),
                new PlannedFile(@"E:\DCIM\SDIM0003.X3F", @"D:\Out\DCIM\SDIM0003.dng", false, null),
            ],
            plan.Files);
    }

    // TC-U-73: each rule with: no file present; the file present; the file and
    // "(1)" present; the file, "(1)" and "(3)" present (SRS-JOB-010).
    [Theory]
    [InlineData(ExistingTargetFileRule.Skip, "", false, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Skip, "SDIM0128.dng", true, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Skip, "SDIM0128.dng|SDIM0128 (1).dng", true, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Skip, "SDIM0128.dng|SDIM0128 (1).dng|SDIM0128 (3).dng", true, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Overwrite, "", false, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Overwrite, "SDIM0128.dng", false, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Overwrite, "SDIM0128.dng|SDIM0128 (1).dng", false, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Overwrite, "SDIM0128.dng|SDIM0128 (1).dng|SDIM0128 (3).dng", false, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Rename, "", false, "SDIM0128.dng")]
    [InlineData(ExistingTargetFileRule.Rename, "SDIM0128.dng", false, "SDIM0128 (1).dng")]
    [InlineData(ExistingTargetFileRule.Rename, "SDIM0128.dng|SDIM0128 (1).dng", false, "SDIM0128 (2).dng")]
    [InlineData(ExistingTargetFileRule.Rename, "SDIM0128.dng|SDIM0128 (1).dng|SDIM0128 (3).dng", false, "SDIM0128 (2).dng")]
    public void TC_U_73_RuleForExistingTargetFile(ExistingTargetFileRule rule, string present, bool skipped, string expectedName)
    {
        var existing = new HashSet<string>(
            present.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(name => Path.Combine(Target, name)),
            StringComparer.OrdinalIgnoreCase);

        RunPlan plan = RunPlan.Create([new FileListEntry(@"C:\Photos\SDIM0128.X3F", null)], Target, rule, existing.Contains);

        PlannedFile file = Assert.Single(plan.Files);
        Assert.Equal(skipped, file.IsSkipped);
        Assert.Equal(Path.Combine(Target, expectedName), file.TargetPath);
        Assert.Null(file.PrecedingFile);
    }

    // TC-U-73: the existing files are looked up in the file system when the
    // plan is made without a stand-in; capitalisation does not matter.
    [Fact]
    public void TC_U_73_RenameWithFileSystem_SmallestFreeNumber()
    {
        using var folder = new TemporaryFolder();
        folder.CreateFile(Path.Combine("Out", "SDIM0128.DNG"));
        folder.CreateFile(Path.Combine("Out", "SDIM0128 (1).dng"));
        folder.CreateFile(Path.Combine("Out", "SDIM0128 (3).dng"));
        string target = Path.Combine(folder.Path, "Out");

        RunPlan plan = RunPlan.Create([new FileListEntry(@"C:\Photos\SDIM0128.X3F", null)], target, ExistingTargetFileRule.Rename);

        Assert.Equal(Path.Combine(target, "SDIM0128 (2).dng"), Assert.Single(plan.Files).TargetPath);
    }

    // TC-U-74 (plan): three files with the same target file under each rule.
    // The first in the file list is written under the name; for the others
    // the file counts as existing (SRS-JOB-011, OP-99).
    [Fact]
    public void TC_U_74_PlanThreeFilesWithSameTarget_Skip()
    {
        RunPlan plan = RunPlan.Create(ThreeFilesWithSameTarget, Target, ExistingTargetFileRule.Skip, _ => false);

        Assert.Equal(
            [
                new PlannedFile(ThreeFilesWithSameTarget[0].SourcePath, @"D:\Out\SDIM0001.dng", false, null),
                new PlannedFile(ThreeFilesWithSameTarget[1].SourcePath, @"D:\Out\SDIM0001.dng", true, null),
                new PlannedFile(ThreeFilesWithSameTarget[2].SourcePath, @"D:\Out\SDIM0001.dng", true, null),
            ],
            plan.Files);
    }

    [Fact]
    public void TC_U_74_PlanThreeFilesWithSameTarget_Overwrite()
    {
        RunPlan plan = RunPlan.Create(ThreeFilesWithSameTarget, Target, ExistingTargetFileRule.Overwrite, _ => false);

        // Each later file replaces the file of the one before it, after that
        // one has ended.
        Assert.Equal(
            [
                new PlannedFile(ThreeFilesWithSameTarget[0].SourcePath, @"D:\Out\SDIM0001.dng", false, null),
                new PlannedFile(ThreeFilesWithSameTarget[1].SourcePath, @"D:\Out\SDIM0001.dng", false, 0),
                new PlannedFile(ThreeFilesWithSameTarget[2].SourcePath, @"D:\Out\SDIM0001.dng", false, 1),
            ],
            plan.Files);
    }

    [Fact]
    public void TC_U_74_PlanThreeFilesWithSameTarget_Rename()
    {
        RunPlan plan = RunPlan.Create(ThreeFilesWithSameTarget, Target, ExistingTargetFileRule.Rename, _ => false);

        Assert.Equal(
            [
                new PlannedFile(ThreeFilesWithSameTarget[0].SourcePath, @"D:\Out\SDIM0001.dng", false, null),
                new PlannedFile(ThreeFilesWithSameTarget[1].SourcePath, @"D:\Out\SDIM0001 (1).dng", false, null),
                new PlannedFile(ThreeFilesWithSameTarget[2].SourcePath, @"D:\Out\SDIM0001 (2).dng", false, null),
            ],
            plan.Files);
    }

    // TC-U-74 (plan): with the target file present before the run, the first
    // file finds it as well.
    [Fact]
    public void TC_U_74_PlanThreeFilesWithSameTarget_TargetPresent_Rename()
    {
        RunPlan plan = RunPlan.Create(
            ThreeFilesWithSameTarget,
            Target,
            ExistingTargetFileRule.Rename,
            path => string.Equals(path, @"D:\Out\SDIM0001.dng", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(
            [@"D:\Out\SDIM0001 (1).dng", @"D:\Out\SDIM0001 (2).dng", @"D:\Out\SDIM0001 (3).dng"],
            plan.Files.Select(f => f.TargetPath));
    }

    // TC-U-74 (plan): the same target file in another capitalisation is the
    // same file on Windows.
    [Fact]
    public void TC_U_74_SameTargetInOtherCapitalisation_CountsAsExisting()
    {
        FileListEntry[] files = [new(@"C:\A\SDIM0001.X3F", null), new(@"C:\B\sdim0001.x3f", null)];

        RunPlan plan = RunPlan.Create(files, Target, ExistingTargetFileRule.Skip, _ => false);

        Assert.Equal([false, true], plan.Files.Select(f => f.IsSkipped));
    }

    internal static FileListEntry[] ThreeFilesWithSameTarget { get; } =
    [
        new(@"C:\Photos\A\SDIM0001.X3F", null),
        new(@"C:\Photos\B\SDIM0001.x3f", null),
        new(@"C:\Photos\C\SDIM0001.X3F", null),
    ];
}
