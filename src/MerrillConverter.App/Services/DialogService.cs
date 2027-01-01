using System.Media;
using System.Windows;
using MerrillConverter.App.Resources;
using Microsoft.Win32;

namespace MerrillConverter.App.Services;

/// <summary>
/// The file and directory dialogs of Windows and the message window of the
/// application (SRS-UI-052), shown over the main window.
/// </summary>
public sealed class DialogService : IDialogService
{
    private readonly Window _owner;

    /// <param name="owner">The window over which the dialogs are shown.</param>
    public DialogService(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> ChooseFiles(string title, string filter)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = filter,
            Multiselect = true,
            CheckFileExists = true,
        };
        return dialog.ShowDialog(_owner) == true ? dialog.FileNames : [];
    }

    /// <inheritdoc/>
    public string? ChooseDirectory(string title)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
        };
        return dialog.ShowDialog(_owner) == true ? dialog.FolderName : null;
    }

    /// <inheritdoc/>
    public bool Confirm(string title, string message, string accept, string decline) =>
        new MessageWindow(title, message, accept, decline).ShowOver(_owner);

    /// <inheritdoc/>
    public void ShowMessage(string message)
    {
        SystemSounds.Asterisk.Play();
        new MessageWindow(title: null, message, accept: null, Texts.Get("Command_Ok")).ShowOver(_owner);
    }
}
