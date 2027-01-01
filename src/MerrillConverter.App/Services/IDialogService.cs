namespace MerrillConverter.App.Services;

/// <summary>
/// The dialogs of the main window (section 5.3 of the architecture
/// documentation): file dialog, directory dialog, confirmation and message.
/// A test replaces them with a stand-in.
/// </summary>
public interface IDialogService
{
    /// <summary>Lets the user choose files (SRS-UI-002).</summary>
    /// <param name="title">The title of the dialog.</param>
    /// <param name="filter">The file filter, in the form of <c>Microsoft.Win32.FileDialog.Filter</c>.</param>
    /// <returns>The full paths of the chosen files; empty when the user cancels.</returns>
    IReadOnlyList<string> ChooseFiles(string title, string filter);

    /// <summary>Lets the user choose a directory (SRS-UI-002, SRS-UI-008).</summary>
    /// <param name="title">The title of the dialog.</param>
    /// <returns>The full path of the chosen directory; <see langword="null"/> when the user cancels.</returns>
    string? ChooseDirectory(string title);

    /// <summary>Asks the user a question with two answers (SRS-UI-014).</summary>
    /// <param name="title">The question in a few words.</param>
    /// <param name="message">The question with what it is about.</param>
    /// <param name="accept">The answer that agrees.</param>
    /// <param name="decline">The answer that leaves everything as it is; closing the question counts as this one.</param>
    /// <returns>Whether the user agreed.</returns>
    bool Confirm(string title, string message, string accept, string decline);

    /// <summary>Tells the user something, for example that a change of the language takes effect at the next start (SRS-UI-017).</summary>
    void ShowMessage(string message);
}
