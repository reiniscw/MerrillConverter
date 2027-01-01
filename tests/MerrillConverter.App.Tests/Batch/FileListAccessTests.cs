using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using MerrillConverter.Core.Batch;
using Xunit;

namespace MerrillConverter.App.Tests.Batch;

/// <summary>
/// The file list with hidden and system entries and with directories whose
/// listing is denied by the access rights of Windows (SRS-JOB-001,
/// SRS-JOB-002). In this project because the access rights are a
/// Windows-only programming interface (section 8 of the test concept).
/// </summary>
public class FileListAccessTests
{
    // TC-U-70: with the option, a directory that holds a hidden X3F file, an
    // X3F file of the system, a hidden subdirectory, a subdirectory of the
    // system and a subdirectory without the right of access, each with X3F
    // files: these files are passed over without an exception (and so without
    // a message of the application); the other files are listed.
    [Fact]
    public void TC_U_70_HiddenSystemAndInaccessibleEntries_ArePassedOverSilently_OtherFilesAreListed()
    {
        using var folder = new TemporaryFolder();
        string album = CreateDirectoryWithFile(folder.Path, "Album");
        File.SetAttributes(CreateFile(album, "hidden.x3f"), FileAttributes.Hidden);
        File.SetAttributes(CreateFile(album, "system.x3f"), FileAttributes.System);
        File.SetAttributes(CreateDirectoryWithFile(album, "HiddenFolder"), FileAttributes.Directory | FileAttributes.Hidden);
        File.SetAttributes(CreateDirectoryWithFile(album, "SystemFolder"), FileAttributes.Directory | FileAttributes.System);
        string denied = CreateDirectoryWithFile(album, "DeniedFolder");
        CreateDirectoryWithFile(album, "Open");
        var list = new FileList();

        IReadOnlyList<FileListEntry> added = WithListingDenied(denied, () => list.AddDirectory(album, includeSubdirectories: true));

        Assert.Equal(
            [Path.Combine(album, "Album.x3f"), Path.Combine(album, "Open", "Open.x3f")],
            added.Select(entry => entry.SourcePath));
        Assert.Equal(added, list.Entries);
    }

    // The added directory itself cannot be listed: nothing is added, and the
    // caller gets the exception that the contract of AddDirectory names (the
    // application shows its message then, TC-U-93).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AddDirectory_ListingOfAddedDirectoryDenied_Throws_AddsNothing(bool includeSubdirectories)
    {
        using var folder = new TemporaryFolder();
        string denied = CreateDirectoryWithFile(folder.Path, "Denied");
        var list = new FileList();

        WithListingDenied(denied, () =>
            Assert.Throws<UnauthorizedAccessException>(() => list.AddDirectory(denied, includeSubdirectories)));

        Assert.Empty(list.Entries);
    }

    /// <summary>Creates a directory with one X3F file named after it.</summary>
    private static string CreateDirectoryWithFile(string parent, string name)
    {
        string directory = Path.Combine(parent, name);
        Directory.CreateDirectory(directory);
        CreateFile(directory, name + ".x3f");
        return directory;
    }

    private static string CreateFile(string directory, string name)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllBytes(path, [1, 2, 3]);
        return path;
    }

    /// <summary>Runs an action while the current user may not list the directory; the rule is removed again afterwards.</summary>
    private static T WithListingDenied<T>(string path, Func<T> action)
    {
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        var directory = new DirectoryInfo(path);
        DirectorySecurity security = directory.GetAccessControl();
        security.AddAccessRule(rule);
        directory.SetAccessControl(security);
        try
        {
            return action();
        }
        finally
        {
            security.RemoveAccessRule(rule);
            directory.SetAccessControl(security);
        }
    }
}
