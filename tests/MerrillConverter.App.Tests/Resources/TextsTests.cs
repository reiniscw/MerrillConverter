using System.Collections;
using System.Globalization;
using System.IO;
using System.Resources;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.Core;
using Xunit;

namespace MerrillConverter.App.Tests.Resources;

/// <summary>The tests that set <see cref="Texts.Language"/> run one after the other.</summary>
[CollectionDefinition(nameof(LanguageCollection), DisableParallelization = true)]
public sealed class LanguageCollection
{
}

[Collection(nameof(LanguageCollection))]
public class TextsTests
{
    // TC-U-87: without a stored language, German for the Windows display
    // language German and Austrian German, English for English and French
    // (SRS-UI-016).
    [Theory]
    [InlineData("de-DE", UiLanguage.German)]
    [InlineData("de-AT", UiLanguage.German)]
    [InlineData("en-US", UiLanguage.English)]
    [InlineData("fr-FR", UiLanguage.English)]
    public void TC_U_87_NoStoredLanguage_FollowsWindowsDisplayLanguage(string displayLanguage, UiLanguage expected)
    {
        Assert.Equal(expected, Texts.ChooseLanguage(null, CultureInfo.GetCultureInfo(displayLanguage)));
    }

    // TC-U-87: the stored language wins over the Windows display language.
    [Theory]
    [InlineData("de-DE", UiLanguage.English)]
    [InlineData("de-AT", UiLanguage.English)]
    [InlineData("en-US", UiLanguage.German)]
    [InlineData("fr-FR", UiLanguage.German)]
    [InlineData("de-DE", UiLanguage.German)]
    [InlineData("en-US", UiLanguage.English)]
    public void TC_U_87_StoredLanguage_Wins(string displayLanguage, UiLanguage stored)
    {
        Assert.Equal(stored, Texts.ChooseLanguage(stored, CultureInfo.GetCultureInfo(displayLanguage)));
    }

    // TC-U-87: the same with the language read from a settings file, as at the
    // start of the application.
    [Theory]
    [InlineData("""{ "language": "en" }""", "de-AT", UiLanguage.English)]
    [InlineData("""{ "language": "de" }""", "fr-FR", UiLanguage.German)]
    [InlineData("""{ "includeSubdirectories": true }""", "de-AT", UiLanguage.German)]
    [InlineData("""{ "includeSubdirectories": true }""", "fr-FR", UiLanguage.English)]
    public void TC_U_87_LanguageFromSettingsFile_OrWindowsDisplayLanguage(string settingsFile, string displayLanguage, UiLanguage expected)
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(Path.Combine(folder.Path, SettingsStore.FileName), settingsFile);

        AppSettings settings = new SettingsStore(folder.Path).Load();

        Assert.Equal(expected, Texts.ChooseLanguage(settings.Language, CultureInfo.GetCultureInfo(displayLanguage)));
    }

    // TC-U-89: the German and the English resources hold the same keys and no
    // empty text (SRS-UI-015).
    [Fact]
    public void TC_U_89_GermanAndEnglishResources_HoldSameKeysAndNoEmptyText()
    {
        Dictionary<string, string> english = ReadResources(CultureInfo.InvariantCulture);
        Dictionary<string, string> german = ReadResources(CultureInfo.GetCultureInfo("de"));

        Assert.NotEmpty(english);
        Assert.Equal(english.Keys.Order(StringComparer.Ordinal), german.Keys.Order(StringComparer.Ordinal));
        Assert.All(english, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Value), $"English text '{entry.Key}' is empty."));
        Assert.All(german, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Value), $"German text '{entry.Key}' is empty."));
    }

    // TC-U-89: every cause code, note code and result of the library has a
    // text of its own in both languages (SRS-UI-015, SRS-JOB-020).
    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.German)]
    public void TC_U_89_EveryCodeOfLibrary_HasTextInLanguage(UiLanguage language)
    {
        Dictionary<string, string> resources = ReadResources(
            language == UiLanguage.German ? CultureInfo.GetCultureInfo("de") : CultureInfo.InvariantCulture);
        UiLanguage previous = Texts.Language;
        try
        {
            Texts.Language = language;

            string[] causes = [.. Enum.GetValues<CauseCode>().Select(c => Texts.ForCause(c))];
            string[] notes = [.. Enum.GetValues<NoteCode>().Select(Texts.ForNote)];
            string[] results = [.. Enum.GetValues<ResultStatus>().Select(Texts.ForStatus)];

            foreach (CauseCode cause in Enum.GetValues<CauseCode>())
            {
                Assert.Equal(resources[Texts.KeyOf(cause)], Texts.ForCause(cause));
            }

            foreach (NoteCode note in Enum.GetValues<NoteCode>())
            {
                Assert.Equal(resources[Texts.KeyOf(note)], Texts.ForNote(note));
            }

            foreach (ResultStatus status in Enum.GetValues<ResultStatus>())
            {
                Assert.Equal(resources[Texts.KeyOf(status)], Texts.ForStatus(status));
            }

            Assert.All(causes.Concat(notes).Concat(results), text => Assert.False(string.IsNullOrWhiteSpace(text)));
            Assert.Equal(causes.Length, causes.Distinct().Count());
            Assert.Equal(notes.Length, notes.Distinct().Count());
            Assert.Equal(results.Length, results.Distinct().Count());
        }
        finally
        {
            Texts.Language = previous;
        }
    }

    // The texts follow the language that is set (the language can be set by a test).
    [Fact]
    public void Get_FollowsLanguageThatIsSet()
    {
        UiLanguage previous = Texts.Language;
        try
        {
            Texts.Language = UiLanguage.German;
            Assert.Equal("Konvertiert", Texts.ForStatus(ResultStatus.Converted));
            Assert.Equal("Keine X3F-Datei", Texts.ForCause(CauseCode.NotAnX3fFile));
            Assert.Equal("ISO-Werte nicht verfügbar", Texts.ForNote(NoteCode.IsoValuesNotAvailable));

            Texts.Language = UiLanguage.English;
            Assert.Equal("Converted", Texts.ForStatus(ResultStatus.Converted));
            Assert.Equal("Not an X3F file", Texts.ForCause(CauseCode.NotAnX3fFile));
            Assert.Equal("ISO values not available", Texts.ForNote(NoteCode.IsoValuesNotAvailable));
        }
        finally
        {
            Texts.Language = previous;
        }
    }

    // A cause that carries a message shows it after the cause (SRS-JOB-020).
    [Theory]
    [InlineData(UiLanguage.English, CauseCode.WriteFailed, "DNG file cannot be written: There is not enough space on the disk.")]
    [InlineData(UiLanguage.German, CauseCode.WriteFailed, "DNG-Datei kann nicht geschrieben werden: There is not enough space on the disk.")]
    [InlineData(UiLanguage.English, CauseCode.SourceFileNotReadable, "Source file cannot be opened or read: There is not enough space on the disk.")]
    [InlineData(UiLanguage.German, CauseCode.SourceFileNotReadable, "Quelldatei kann nicht geöffnet oder gelesen werden: There is not enough space on the disk.")]
    [InlineData(UiLanguage.English, CauseCode.UnexpectedError, "Unexpected error: There is not enough space on the disk.")]
    [InlineData(UiLanguage.German, CauseCode.UnexpectedError, "Unerwarteter Fehler: There is not enough space on the disk.")]
    public void ForCause_WithMessage_ShowsMessageAfterCause(UiLanguage language, CauseCode cause, string expected)
    {
        UiLanguage previous = Texts.Language;
        try
        {
            Texts.Language = language;

            Assert.Equal(expected, Texts.ForCause(cause, " There is not enough space on the disk. "));
        }
        finally
        {
            Texts.Language = previous;
        }
    }

    // The message of the library for a missing part of the file is technical
    // and English; it is not shown, the cause names what is missing.
    [Fact]
    public void ForCause_MessageOfOtherCause_IsNotShown()
    {
        UiLanguage previous = Texts.Language;
        try
        {
            Texts.Language = UiLanguage.German;

            Assert.Equal("Farbmatrix fehlt oder ist nicht lesbar", Texts.ForCause(CauseCode.ColorMatrixMissing, "WhiteBalanceColorCorrections not found"));
            Assert.Equal("DNG-Datei kann nicht geschrieben werden", Texts.ForCause(CauseCode.WriteFailed, null));
            Assert.Equal("DNG-Datei kann nicht geschrieben werden", Texts.ForCause(CauseCode.WriteFailed, " "));
        }
        finally
        {
            Texts.Language = previous;
        }
    }

    [Fact]
    public void Get_UnknownKey_Throws()
    {
        Assert.Throws<KeyNotFoundException>(() => Texts.Get("No_Such_Text"));
    }

    // XAML gets a text through the markup extension.
    [Fact]
    public void TextExtension_ProvidesTextInLanguageThatIsSet()
    {
        UiLanguage previous = Texts.Language;
        try
        {
            Texts.Language = UiLanguage.German;

            Assert.Equal("Alle konvertieren", new TextExtension("Command_Start").ProvideValue(null!));
        }
        finally
        {
            Texts.Language = previous;
        }
    }

    // The texts of one language exactly as its resource file holds them,
    // without falling back to the other language.
    private static Dictionary<string, string> ReadResources(CultureInfo culture)
    {
        ResourceSet? set = Texts.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        Assert.NotNull(set);
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (DictionaryEntry entry in set)
        {
            texts.Add((string)entry.Key, entry.Value as string ?? string.Empty);
        }

        return texts;
    }
}
