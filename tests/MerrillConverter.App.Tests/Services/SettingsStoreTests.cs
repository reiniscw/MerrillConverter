using System.IO;
using System.Text.Json;
using MerrillConverter.App.Resources;
using MerrillConverter.App.Services;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;
using Xunit;

namespace MerrillConverter.App.Tests.Services;

public class SettingsStoreTests
{
    // TC-U-80: start with an empty settings folder; the options have the
    // values of a fresh installation (SRS-UI-007, SRS-SET-005).
    [Fact]
    public void TC_U_80_EmptySettingsFolder_GivesValuesOfFreshInstallation()
    {
        using var folder = new TemporaryFolder();

        AppSettings settings = new SettingsStore(folder.Path).Load();

        AssertFreshInstallation(settings);
        Assert.Empty(Directory.GetFileSystemEntries(folder.Path));
    }

    // TC-U-80: the same when the settings folder does not exist yet.
    [Fact]
    public void TC_U_80_MissingSettingsFolder_GivesValuesOfFreshInstallation()
    {
        using var folder = new TemporaryFolder();
        string missing = Path.Combine(folder.Path, "Merrill Converter");

        AppSettings settings = new SettingsStore(missing).Load();

        AssertFreshInstallation(settings);
        Assert.False(Directory.Exists(missing));
    }

    // TC-U-82: a settings file that cannot be read as a whole gives the values
    // of a fresh installation (SRS-SET-005).
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{\n  \"targetDirectory\": \"D:\\\\Photos\",\n  \"includeSubdirectories\": tr")]
    [InlineData("{\n  \"targetDirectory\": \"D:\\\\Photos\",\n  \"includeSubdirectories\": true,\n")]
    [InlineData("This is not JSON.")]
    [InlineData("<settings><includeSubdirectories>true</includeSubdirectories></settings>")]
    [InlineData("[ true, false ]")]
    [InlineData("\"includeSubdirectories\"")]
    [InlineData("null")]
    public void TC_U_82_UnreadableSettingsFile_GivesValuesOfFreshInstallation(string content)
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(Path.Combine(folder.Path, SettingsStore.FileName), content);

        AppSettings settings = new SettingsStore(folder.Path).Load();

        AssertFreshInstallation(settings);
    }

    // TC-U-82: a settings file of bytes that are not text.
    [Fact]
    public void TC_U_82_BinarySettingsFile_GivesValuesOfFreshInstallation()
    {
        using var folder = new TemporaryFolder();
        File.WriteAllBytes(Path.Combine(folder.Path, SettingsStore.FileName), [0x00, 0xFF, 0xFE, 0x7B, 0x81, 0x00, 0xC3]);

        AppSettings settings = new SettingsStore(folder.Path).Load();

        AssertFreshInstallation(settings);
    }

    // TC-U-82: unknown entries are ignored; missing entries take the values of
    // a fresh installation; the entries present are read.
    [Fact]
    public void TC_U_82_UnknownAndMissingEntries_MissingTakeFreshValues()
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(
            Path.Combine(folder.Path, SettingsStore.FileName),
            """
            {
              "fileList": [ "D:\\Photos\\SDIM0001.X3F" ],
              "includeSubdirectories": true,
              "windowWidth": 1200,
              "highlightDesaturation": true,
              "futureSection": { "value": 1 },
              "language": "de"
            }
            """);

        AppSettings settings = new SettingsStore(folder.Path).Load();

        Assert.Equal(
            new AppSettings
            {
                IncludeSubdirectories = true,
                Conversion = new ConversionOptions { HighlightDesaturation = true },
                Language = UiLanguage.German,
            },
            settings);
    }

    // TC-U-82: entries whose value cannot be used take the value of a fresh
    // installation; the other entries are read.
    [Fact]
    public void TC_U_82_UnusableValues_TakeFreshValues()
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(
            Path.Combine(folder.Path, SettingsStore.FileName),
            """
            {
              "targetDirectory": 42,
              "existingTargetFile": "Delete",
              "includeSubdirectories": "yes",
              "colorNoiseReduction": 0,
              "luminanceNoiseReduction": "off",
              "darkToneDesaturation": null,
              "highlightDesaturation": true,
              "additionalBorderCorrection": false,
              "colorModeMatrix": [ true ],
              "blueToneAdjustment": 1,
              "language": "fr"
            }
            """);

        AppSettings settings = new SettingsStore(folder.Path).Load();

        Assert.Equal(
            new AppSettings
            {
                Conversion = new ConversionOptions { HighlightDesaturation = true, AdditionalBorderCorrection = false },
            },
            settings);
    }

    // TC-U-82: the rule for an existing target file is read by its name only.
    [Theory]
    [InlineData("\"Skip\"", ExistingTargetFileRule.Skip)]
    [InlineData("\"Overwrite\"", ExistingTargetFileRule.Overwrite)]
    [InlineData("\"Rename\"", ExistingTargetFileRule.Rename)]
    [InlineData("\"overwrite\"", ExistingTargetFileRule.Skip)]
    [InlineData("\"1\"", ExistingTargetFileRule.Skip)]
    [InlineData("1", ExistingTargetFileRule.Skip)]
    [InlineData("\"\"", ExistingTargetFileRule.Skip)]
    public void TC_U_82_ExistingTargetFileRule_OnlyKnownNamesAreRead(string json, ExistingTargetFileRule expected)
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(Path.Combine(folder.Path, SettingsStore.FileName), "{ \"existingTargetFile\": " + json + " }");

        Assert.Equal(expected, new SettingsStore(folder.Path).Load().ExistingTargetFile);
    }

    // TC-U-82: an empty target directory counts as none.
    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"  \"")]
    [InlineData("null")]
    public void TC_U_82_EmptyTargetDirectory_CountsAsNone(string json)
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(Path.Combine(folder.Path, SettingsStore.FileName), "{ \"targetDirectory\": " + json + " }");

        Assert.Null(new SettingsStore(folder.Path).Load().TargetDirectory);
    }

    // TC-U-98: the settings file of version 0.1.0 has no entries for the
    // luminance noise reduction and the blue tone adjustment; they take the
    // values of a fresh installation, all others are read (SRS-UI-007).
    [Fact]
    public void TC_U_98_SettingsFileOfVersion010_GivesNewOptionsTheirFreshValues()
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(
            Path.Combine(folder.Path, SettingsStore.FileName),
            """
            {
              "targetDirectory": "D:\\Fotos",
              "existingTargetFile": "Rename",
              "includeSubdirectories": true,
              "colorNoiseReduction": false,
              "darkToneDesaturation": false,
              "highlightDesaturation": true,
              "additionalBorderCorrection": false,
              "colorModeMatrix": true,
              "language": "de"
            }
            """);

        AppSettings settings = new SettingsStore(folder.Path).Load();

        Assert.True(settings.Conversion.LuminanceNoiseReduction);
        Assert.True(settings.Conversion.BlueToneAdjustment);
        Assert.Equal(
            new AppSettings
            {
                TargetDirectory = @"D:\Fotos",
                ExistingTargetFile = ExistingTargetFileRule.Rename,
                IncludeSubdirectories = true,
                Conversion = new ConversionOptions
                {
                    ColorNoiseReduction = false,
                    DarkToneDesaturation = false,
                    HighlightDesaturation = true,
                    AdditionalBorderCorrection = false,
                    ColorModeMatrix = true,
                },
                Language = UiLanguage.German,
            },
            settings);
    }

    // TC-U-98: version 0.2.0 stored the blue tone adjustment as off, its
    // value of a fresh installation then; the stored value stays (OP-173).
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TC_U_98_SettingsFileOfVersion020_KeepsTheStoredBlueToneAdjustment(bool stored)
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(
            Path.Combine(folder.Path, SettingsStore.FileName),
            $$"""
            {
              "targetDirectory": null,
              "existingTargetFile": "Skip",
              "includeSubdirectories": true,
              "colorNoiseReduction": true,
              "luminanceNoiseReduction": true,
              "darkToneDesaturation": true,
              "highlightDesaturation": false,
              "additionalBorderCorrection": true,
              "colorModeMatrix": false,
              "blueToneAdjustment": {{(stored ? "true" : "false")}},
              "language": "en"
            }
            """);

        AppSettings settings = new SettingsStore(folder.Path).Load();

        Assert.Equal(
            new AppSettings
            {
                IncludeSubdirectories = true,
                Conversion = new ConversionOptions { BlueToneAdjustment = stored },
                Language = UiLanguage.English,
            },
            settings);
    }

    // Every setting of SRS-SET-001 is written and read back; the file holds
    // nothing else, in particular no file list (SRS-SET-002).
    [Fact]
    public void Save_ThenLoad_GivesEverySettingBack()
    {
        using var folder = new TemporaryFolder();
        string settingsFolder = Path.Combine(folder.Path, "Merrill Converter");
        var store = new SettingsStore(settingsFolder);
        var changed = new AppSettings
        {
            TargetDirectory = @"D:\Fotos\Übersicht",
            ExistingTargetFile = ExistingTargetFileRule.Rename,
            IncludeSubdirectories = true,
            Conversion = new ConversionOptions
            {
                ColorNoiseReduction = false,
                LuminanceNoiseReduction = false,
                DarkToneDesaturation = false,
                HighlightDesaturation = true,
                AdditionalBorderCorrection = false,
                ColorModeMatrix = true,
                BlueToneAdjustment = false,
            },
            Language = UiLanguage.English,
            Window = new WindowPlacement(-1200, 40, 1180, 760, IsMaximized: true),
        };

        store.Save(changed);

        Assert.Equal(changed, new SettingsStore(settingsFolder).Load());
        Assert.Equal(Path.Combine(settingsFolder, "settings.json"), store.FilePath);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(store.FilePath));
        Assert.Equal(
            [
                "targetDirectory", "existingTargetFile", "includeSubdirectories", "colorNoiseReduction",
                "luminanceNoiseReduction", "darkToneDesaturation", "highlightDesaturation", "additionalBorderCorrection", "colorModeMatrix",
                "blueToneAdjustment", "language", "window",
            ],
            document.RootElement.EnumerateObject().Select(p => p.Name));
    }

    // TC-U-133: size and place of the window belong together: without one of
    // them, or with one that cannot be right, none is used (SRS-SET-008).
    [Theory]
    [InlineData("{ \"left\": 10, \"top\": 20, \"width\": 900, \"height\": 700 }", true)]
    [InlineData("{ \"left\": 10, \"top\": 20, \"width\": 900, \"height\": 700, \"maximized\": \"yes\" }", true)]
    [InlineData("{ \"left\": 10, \"top\": 20, \"width\": 900 }", false)]
    [InlineData("{ \"left\": 10, \"top\": 20, \"width\": 0, \"height\": 700 }", false)]
    [InlineData("{ \"left\": 10, \"top\": 20, \"width\": 900, \"height\": -5 }", false)]
    [InlineData("{ \"left\": 99999, \"top\": 20, \"width\": 900, \"height\": 700 }", false)]
    [InlineData("{ \"left\": -2147483648, \"top\": 20, \"width\": 900, \"height\": 700 }", false)]
    [InlineData("{ \"left\": 10.5, \"top\": 20, \"width\": 900, \"height\": 700 }", false)]
    [InlineData("{ \"left\": \"10\", \"top\": 20, \"width\": 900, \"height\": 700 }", false)]
    [InlineData("[ 10, 20, 900, 700 ]", false)]
    [InlineData("null", false)]
    public void TC_U_133_Window_IsReadOnlyAsAWhole(string json, bool isUsed)
    {
        using var folder = new TemporaryFolder();
        var store = new SettingsStore(folder.Path);
        File.WriteAllText(store.FilePath, $"{{ \"window\": {json}, \"includeSubdirectories\": true }}");

        AppSettings settings = store.Load();

        Assert.Equal(isUsed ? new WindowPlacement(10, 20, 900, 700, IsMaximized: false) : null, settings.Window);
        Assert.True(settings.IncludeSubdirectories);
    }

    // The values of a fresh installation, the language not stored, survive
    // writing and reading as well.
    [Fact]
    public void Save_FreshValues_ThenLoad_GivesFreshValues()
    {
        using var folder = new TemporaryFolder();
        var store = new SettingsStore(folder.Path);

        store.Save(new AppSettings());

        AssertFreshInstallation(store.Load());
    }

    // Two windows of the application, each with its own store: a change of one
    // does not undo what the other has stored (SRS-SET-004).
    [Fact]
    public void Save_Change_KeepsWhatAnotherWindowHasStored()
    {
        using var folder = new TemporaryFolder();
        var first = new SettingsStore(folder.Path);
        var second = new SettingsStore(folder.Path);
        AppSettings atStart = first.Load();

        first.Save(settings => settings with { TargetDirectory = @"D:\Photos" }, atStart);
        second.Save(settings => settings with { IncludeSubdirectories = true }, atStart);

        Assert.Equal(new AppSettings { TargetDirectory = @"D:\Photos", IncludeSubdirectories = true }, first.Load());
    }

    // Without a readable file the change is applied to the settings of the
    // window and not to those of a fresh installation.
    [Theory]
    [InlineData(null)]
    [InlineData("{ \"targetDirectory\": ")]
    public void Save_Change_WithoutReadableFile_KeepsTheSettingsOfTheWindow(string? content)
    {
        using var folder = new TemporaryFolder();
        var store = new SettingsStore(folder.Path);
        if (content is not null)
        {
            File.WriteAllText(store.FilePath, content);
        }

        store.Save(settings => settings with { IncludeSubdirectories = true }, new AppSettings { TargetDirectory = @"D:\Photos" });

        Assert.Equal(new AppSettings { TargetDirectory = @"D:\Photos", IncludeSubdirectories = true }, store.Load());
    }

    // A failure leaves the stored settings as they were and no temporary file.
    [Fact]
    public void Save_FileCannotBeReplaced_KeepsTheStoredSettings()
    {
        using var folder = new TemporaryFolder();
        var store = new SettingsStore(folder.Path);
        var stored = new AppSettings { TargetDirectory = @"D:\Photos" };
        store.Save(stored);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<Exception>(() => store.Save(new AppSettings()));
        }

        Assert.Equal([store.FilePath], Directory.GetFiles(folder.Path));
        Assert.Equal(stored, store.Load());
    }

    // TC-U-82: text with half of a character that consists of two.
    [Fact]
    public void TC_U_82_InvalidCharacters_TakeFreshValues()
    {
        using var folder = new TemporaryFolder();
        var store = new SettingsStore(folder.Path);

        File.WriteAllText(store.FilePath, "{ \"targetDirectory\": \"D:\\\\\\ud800\", \"includeSubdirectories\": true }");
        Assert.Equal(new AppSettings { IncludeSubdirectories = true }, store.Load());

        File.WriteAllText(store.FilePath, "{ \"\\ud800argetDirectory\": 1, \"includeSubdirectories\": true }");
        Assert.NotNull(store.Load());
    }

    // SRS-SET-003: the settings lie in %AppData%\Merrill Converter.
    [Fact]
    public void DefaultFolder_IsMerrillConverterInApplicationDataOfUser()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        Assert.Equal(Path.Combine(appData, "Merrill Converter"), SettingsStore.DefaultFolder);
    }

    // The values of SRS-UI-007, stated one by one; the language is not stored.
    private static void AssertFreshInstallation(AppSettings settings)
    {
        Assert.Null(settings.TargetDirectory);
        Assert.Equal(ExistingTargetFileRule.Skip, settings.ExistingTargetFile);
        Assert.False(settings.IncludeSubdirectories);
        Assert.True(settings.Conversion.ColorNoiseReduction);
        Assert.True(settings.Conversion.LuminanceNoiseReduction);
        Assert.True(settings.Conversion.DarkToneDesaturation);
        Assert.False(settings.Conversion.HighlightDesaturation);
        Assert.True(settings.Conversion.AdditionalBorderCorrection);
        Assert.False(settings.Conversion.ColorModeMatrix);
        Assert.True(settings.Conversion.BlueToneAdjustment);
        Assert.Null(settings.Language);
        Assert.Equal(new AppSettings(), settings);
    }
}
