using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using MerrillConverter.App.Resources;

namespace MerrillConverter.App.Services;

/// <summary>
/// Opens the help pages that are installed beside the program file, in
/// <c>help\de</c> and <c>help\en</c> (section 7 of the architecture
/// documentation), with the program that Windows opens HTML files with: the
/// default browser of the user (SRS-HLP-002).
/// </summary>
public sealed class HelpService : IHelpService
{
    /// <summary>The name of the folder of the help pages beside the program file.</summary>
    public const string HelpFolder = "help";

    /// <summary>The name of the start page in the folder of each language.</summary>
    public const string StartPage = "index.html";

    private readonly string _programDirectory;

    /// <param name="programDirectory">The directory of the program file.</param>
    public HelpService(string programDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(programDirectory);
        _programDirectory = programDirectory;
    }

    /// <inheritdoc/>
    public string GetStartPage(UiLanguage language) =>
        Path.Combine(_programDirectory, HelpFolder, language == UiLanguage.German ? "de" : "en", StartPage);

    /// <inheritdoc/>
    public bool Open(UiLanguage language)
    {
        try
        {
            using Process? process = Process.Start(new ProcessStartInfo(GetStartPage(language)) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception)
        {
            // The page is missing or no program is set for HTML files; the
            // view model tells the user.
            return false;
        }
    }
}
