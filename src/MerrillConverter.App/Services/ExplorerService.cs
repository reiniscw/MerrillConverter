using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace MerrillConverter.App.Services;

/// <summary>Opens the Explorer with the functions of the Windows shell.</summary>
/// <remarks>
/// A file is marked with <c>SHOpenFolderAndSelectItems</c> and not with the
/// command line <c>explorer.exe /select</c>, which splits a path at a comma.
/// The function also uses a window of the directory that is already open.
/// </remarks>
public sealed class ExplorerService : IExplorerService
{
    /// <inheritdoc/>
    public bool ShowFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (SHParseDisplayName(path, IntPtr.Zero, out IntPtr item, 0, out _) < 0)
        {
            return false;
        }

        try
        {
            // Without a list of items the function opens the directory of the item and marks it.
            return SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0) >= 0;
        }
        finally
        {
            Marshal.FreeCoTaskMem(item);
        }
    }

    /// <inheritdoc/>
    public bool OpenDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        // With the separator at the end Windows cannot take a program of the
        // same name, "DNG.exe" beside "DNG", for the directory.
        string directory = Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar;
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHParseDisplayName(string name, IntPtr bindContext, out IntPtr item, uint attributes, out uint foundAttributes);

    [DllImport("shell32.dll")]
    private static extern int SHOpenFolderAndSelectItems(IntPtr directory, uint count, IntPtr items, uint flags);
}
