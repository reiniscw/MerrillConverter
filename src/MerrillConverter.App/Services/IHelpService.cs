using MerrillConverter.App.Resources;

namespace MerrillConverter.App.Services;

/// <summary>
/// Opens the help (SRS-UI-021, SRS-HLP-002). A test replaces it with a
/// stand-in.
/// </summary>
public interface IHelpService
{
    /// <summary>The full path of the start page of the help in a language.</summary>
    string GetStartPage(UiLanguage language);

    /// <summary>Opens the start page of the help in this language in the default browser of the user.</summary>
    /// <returns>
    /// Whether the page was opened; <see langword="false"/> when the page is
    /// missing or no program is set for HTML files.
    /// </returns>
    bool Open(UiLanguage language);
}
