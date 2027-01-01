using MerrillConverter.Core.Batch;
using Xunit;

namespace MerrillConverter.Core.Tests.Batch;

/// <summary>The file list (WP-5.3; SRS-JOB-001 to SRS-JOB-003, SRS-UI-003).</summary>
public class FileListTests
{
    // TC-U-70: single files; only X3F files in any capitalisation are taken
    // (SRS-JOB-002).
    [Fact]
    public void TC_U_70_SingleFiles_OnlyX3fFilesAreListed()
    {
        using var folder = new TemporaryFolder();
        string[] files =
        [
            folder.CreateFile("a.x3f"),
            folder.CreateFile("b.X3F"),
            folder.CreateFile("c.X3f"),
            folder.CreateFile("d.jpg"),
            folder.CreateFile("e.x3f.bak"),
            folder.CreateFile("f.x3fx"),
            folder.CreateFile("x3f"),
        ];
        var list = new FileList();

        IReadOnlyList<FileListEntry> added = list.AddFiles(files);

        FileListEntry[] expected =
        [
            new(files[0], null),
            new(files[1], null),
            new(files[2], null),
        ];
        Assert.Equal(expected, list.Entries);
        Assert.Equal(expected, added);
    }

    // TC-U-70: a directory with subdirectories, added without the option:
    // the X3F files directly in it only (SRS-JOB-001, SRS-JOB-002).
    [Fact]
    public void TC_U_70_DirectoryWithoutOption_TakesOnlyFilesDirectlyInIt()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        var list = new FileList();

        list.AddDirectory(album, includeSubdirectories: false);

        Assert.Equal(["a.x3f", "b.X3F", "c.X3f"], list.Entries.Select(e => Path.GetRelativePath(album, e.SourcePath)));
        Assert.All(list.Entries, e => Assert.Equal(album, e.AddedDirectory));
    }

    // TC-U-70: the same directory added with the option: also the X3F files of
    // all its subdirectories.
    [Fact]
    public void TC_U_70_DirectoryWithOption_TakesFilesOfAllSubdirectories()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        var list = new FileList();

        IReadOnlyList<FileListEntry> added = list.AddDirectory(album, includeSubdirectories: true);

        string[] expected =
        [
            "a.x3f",
            "b.X3F",
            "c.X3f",
            Path.Combine("Sub", "f.x3f"),
            Path.Combine("Sub", "One", "Two", "g.X3F"),
        ];
        Assert.Equal(expected, list.Entries.Select(e => Path.GetRelativePath(album, e.SourcePath)).Order(StringComparer.OrdinalIgnoreCase));
        Assert.All(list.Entries, e => Assert.Equal(album, e.AddedDirectory));
        Assert.Equal(list.Entries, added);
    }

    // TC-U-70: the option acts at the moment of adding; changing it
    // afterwards, and files that appear in the directory afterwards, change
    // nothing in the list (OP-94).
    [Fact]
    public void TC_U_70_ChangingOptionAfterAdding_ChangesNothing()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        var list = new FileList();
        bool includeSubdirectories = false;

        list.AddDirectory(album, includeSubdirectories);
        FileListEntry[] before = [.. list.Entries];
        includeSubdirectories = true;
        folder.CreateFile(Path.Combine("Album", "later.x3f"));

        Assert.True(includeSubdirectories);
        Assert.Equal(before, list.Entries);
        Assert.Equal(3, list.Entries.Count);
    }

    // TC-U-70: the directory is given with a separator at its end; the entry
    // holds it without.
    [Fact]
    public void TC_U_70_DirectoryWithSeparatorAtEnd_IsHeldWithout()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        var list = new FileList();

        list.AddDirectory(album + Path.DirectorySeparatorChar, includeSubdirectories: false);

        Assert.All(list.Entries, e => Assert.Equal(album, e.AddedDirectory));
    }

    // TC-U-71: a file added individually and then with its directory is
    // listed once; the way it was added first stays valid (SRS-JOB-003).
    [Fact]
    public void TC_U_71_FileIndividuallyThenWithDirectory_IsListedOnceAsIndividual()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        string file = Path.Combine(album, "b.X3F");
        var list = new FileList();

        list.AddFiles([file]);
        IReadOnlyList<FileListEntry> added = list.AddDirectory(album, includeSubdirectories: false);

        Assert.Equal(3, list.Entries.Count);
        Assert.Equal(new FileListEntry(file, null), list.Entries[0]);
        Assert.Equal(2, added.Count);
        Assert.DoesNotContain(added, e => e.SourcePath == file);
        Assert.Equal(
            Path.Combine(@"D:\Out", "b.dng"),
            RunPlan.GetTargetPath(list.Entries[0], @"D:\Out"));
    }

    // TC-U-71: the other way round: added with its directory and then
    // individually, also under another capitalisation of the path.
    [Fact]
    public void TC_U_71_FileWithDirectoryThenIndividually_IsListedOnceWithDirectory()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        string file = Path.Combine(album, "b.X3F");
        var list = new FileList();

        list.AddDirectory(album, includeSubdirectories: false);
        IReadOnlyList<FileListEntry> added = list.AddFiles([file, file.ToUpperInvariant(), file]);

        Assert.Empty(added);
        Assert.Equal(3, list.Entries.Count);
        FileListEntry entry = Assert.Single(list.Entries, e => e.SourcePath == file);
        Assert.Equal(album, entry.AddedDirectory);
        Assert.Equal(
            Path.Combine(@"D:\Out", "Album", "b.dng"),
            RunPlan.GetTargetPath(entry, @"D:\Out"));
    }

    // TC-U-71: a directory added twice, once without and once with the
    // option: the files of the subdirectories are added, the others stay.
    [Fact]
    public void TC_U_71_DirectoryAddedAgain_AddsOnlyNewFiles()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        var list = new FileList();

        list.AddDirectory(album, includeSubdirectories: false);
        IReadOnlyList<FileListEntry> added = list.AddDirectory(album, includeSubdirectories: true);

        Assert.Equal(5, list.Entries.Count);
        Assert.Equal(2, added.Count);
        Assert.Equal(list.Entries.Select(e => e.SourcePath).Distinct(StringComparer.OrdinalIgnoreCase).Count(), list.Entries.Count);
    }

    // TC-U-71: removed files are gone; the others keep their order; a file
    // removed can be added again (SRS-UI-003).
    [Fact]
    public void TC_U_71_RemoveFiles_RemovedFilesAreGone()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        var list = new FileList();
        list.AddDirectory(album, includeSubdirectories: true);
        FileListEntry[] all = [.. list.Entries];

        list.Remove([all[1], all[3], new FileListEntry(Path.Combine(album, "unknown.x3f"), null)]);

        Assert.Equal([all[0], all[2], all[4]], list.Entries);

        list.AddFiles([all[1].SourcePath]);
        Assert.Equal([all[0], all[2], all[4], new FileListEntry(all[1].SourcePath, null)], list.Entries);
    }

    // TC-U-71: the list is empty after emptying, and files can be added again.
    [Fact]
    public void TC_U_71_Clear_ListIsEmpty()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        var list = new FileList();
        list.AddDirectory(album, includeSubdirectories: true);

        list.Clear();

        Assert.Empty(list.Entries);
        Assert.Equal(3, list.AddDirectory(album, includeSubdirectories: false).Count);
    }

    // A directory that does not exist is reported to the caller.
    [Fact]
    public void AddDirectory_MissingDirectory_Throws()
    {
        using var folder = new TemporaryFolder();
        var list = new FileList();

        Assert.Throws<DirectoryNotFoundException>(() => list.AddDirectory(Path.Combine(folder.Path, "missing"), includeSubdirectories: true));
        Assert.Empty(list.Entries);
    }

    // A junction that leads to the directory itself is not followed; the files
    // of the directory and of its other subdirectories are found.
    [Fact]
    public void TC_U_70_JunctionToTheDirectoryItself_IsNotFollowed()
    {
        using var folder = new TemporaryFolder();
        string album = CreateAlbum(folder);
        string junction = Path.Combine(album, "Sub", "Back");
        using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{album}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
        })!)
        {
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }

        try
        {
            Assert.True(File.Exists(Path.Combine(junction, "a.x3f")));
            var list = new FileList();

            list.AddDirectory(album, includeSubdirectories: true);

            Assert.Equal(5, list.Entries.Count);
            Assert.DoesNotContain(list.Entries, entry => entry.SourcePath.Contains("Back", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(junction); // removes the junction, not the directory that it leads to
        }
    }

    // Removing takes about the same time per file for a long list.
    [Fact]
    public void Remove_ManyFiles_IsFast()
    {
        var list = new FileList();
        list.AddFiles(Enumerable.Range(0, 20_000).Select(i => $@"D:\Photos\SDIM{i:00000}.X3F"));
        FileListEntry[] all = [.. list.Entries];
        var watch = System.Diagnostics.Stopwatch.StartNew();

        list.Remove(all.Where((_, i) => i % 2 == 0));

        Assert.Equal(all.Where((_, i) => i % 2 == 1), list.Entries);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"It took {watch.Elapsed}."); // about 10 s with a search per file
    }

    // Album: X3F files in three capitalisations, other files, and X3F files
    // one and three levels down.
    private static string CreateAlbum(TemporaryFolder folder)
    {
        folder.CreateFile(Path.Combine("Album", "a.x3f"));
        folder.CreateFile(Path.Combine("Album", "b.X3F"));
        folder.CreateFile(Path.Combine("Album", "c.X3f"));
        folder.CreateFile(Path.Combine("Album", "d.jpg"));
        folder.CreateFile(Path.Combine("Album", "e.x3f.bak"));
        folder.CreateFile(Path.Combine("Album", "Sub", "f.x3f"));
        folder.CreateFile(Path.Combine("Album", "Sub", "f.txt"));
        folder.CreateFile(Path.Combine("Album", "Sub", "One", "Two", "g.X3F"));
        folder.CreateFile("outside.x3f");
        return Path.Combine(folder.Path, "Album");
    }
}
