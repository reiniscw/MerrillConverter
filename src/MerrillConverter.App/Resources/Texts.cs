using System.Globalization;
using System.Resources;
using MerrillConverter.Core;

namespace MerrillConverter.App.Resources;

/// <summary>
/// The texts of the user interface in German and English (SRS-UI-015,
/// section 8.6 of the architecture documentation). They lie in
/// <c>Texts.resx</c> (English, the neutral language) and <c>Texts.de.resx</c>
/// (German, satellite assembly).
/// </summary>
/// <remarks>
/// The language is set once at the start of the application and stays fixed
/// until it ends (OP-96); a test sets <see cref="Language"/> itself. A view
/// model gets a text with <see cref="Get"/> or with the methods for the codes
/// of the library; XAML uses <see cref="TextExtension"/>.
/// </remarks>
public static class Texts
{
    /// <summary>The causes whose result carries a message that the text shows (SRS-JOB-020, architecture 8.3).</summary>
    private static readonly HashSet<string> CausesWithMessage =
    [
        nameof(CauseCode.WriteFailed),
        nameof(CauseCode.SourceFileNotReadable),
        nameof(CauseCode.UnexpectedError),
    ];

    /// <summary>The resources of the texts.</summary>
    public static ResourceManager ResourceManager { get; } =
        new("MerrillConverter.App.Resources.Texts", typeof(Texts).Assembly);

    /// <summary>The language of the user interface; English until it is set.</summary>
    public static UiLanguage Language { get; set; } = UiLanguage.English;

    /// <summary>
    /// The language of the user interface at the start: the stored language
    /// or, when none is stored, German when the display language of Windows
    /// is German (in any region), otherwise English (SRS-UI-016).
    /// </summary>
    public static UiLanguage ChooseLanguage(UiLanguage? stored, CultureInfo windowsDisplayLanguage)
    {
        ArgumentNullException.ThrowIfNull(windowsDisplayLanguage);
        if (stored is { } language)
        {
            return language;
        }

        return windowsDisplayLanguage.TwoLetterISOLanguageName == "de" ? UiLanguage.German : UiLanguage.English;
    }

    /// <summary>The culture of the texts of a language.</summary>
    public static CultureInfo CultureOf(UiLanguage language) => language switch
    {
        UiLanguage.German => CultureInfo.GetCultureInfo("de"),
        _ => CultureInfo.GetCultureInfo("en"),
    };

    /// <summary>The text with this key in the language of the user interface.</summary>
    /// <exception cref="KeyNotFoundException">No text has this key.</exception>
    public static string Get(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return ResourceManager.GetString(key, CultureOf(Language))
            ?? throw new KeyNotFoundException($"No text with the key '{key}'.");
    }

    /// <summary>The text of a result (SRS-JOB-018).</summary>
    public static string ForStatus(ResultStatus status) => Get(KeyOf(status));

    /// <summary>
    /// The text of a cause (SRS-JOB-020). For a failure to write, a source file
    /// that cannot be read and an unexpected error, the message of the result
    /// follows the cause when there is one.
    /// </summary>
    public static string ForCause(CauseCode cause, string? message = null)
    {
        string text = Get(KeyOf(cause));
        if (string.IsNullOrWhiteSpace(message) || !CausesWithMessage.Contains(cause.ToString()))
        {
            return text;
        }

        return string.Format(CultureOf(Language), Get("Format_CauseWithMessage"), text, message.Trim());
    }

    /// <summary>The text of a note (SRS-JOB-019, SRS-JOB-020).</summary>
    public static string ForNote(NoteCode note) => Get(KeyOf(note));

    /// <summary>The key of the text of a result.</summary>
    public static string KeyOf(ResultStatus status) => "Result_" + status;

    /// <summary>The key of the text of a cause.</summary>
    public static string KeyOf(CauseCode cause) => "Cause_" + cause;

    /// <summary>The key of the text of a note.</summary>
    public static string KeyOf(NoteCode note) => "Note_" + note;
}
