using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using MerrillConverter.App.Resources;
using MerrillConverter.Core.Batch;
using MerrillConverter.Core.Conversion;

namespace MerrillConverter.App.Services;

/// <summary>
/// The settings file: a small JSON file in a folder that the caller passes
/// in; the application passes <see cref="DefaultFolder"/>, a test a folder of
/// its own (SRS-SET-003, section 8.7 of the architecture documentation).
/// </summary>
/// <remarks>
/// Each entry is read on its own: an entry that is missing, unknown or has a
/// value that cannot be used takes the value of a fresh installation, so that
/// a file of an older or a newer version can be read. Names and values in the
/// file do not depend on the language of the user interface.
/// </remarks>
public sealed class SettingsStore : ISettingsStore
{
    /// <summary>The name of the settings file.</summary>
    public const string FileName = "settings.json";

    private const string TargetDirectoryEntry = "targetDirectory";
    private const string ExistingTargetFileEntry = "existingTargetFile";
    private const string IncludeSubdirectoriesEntry = "includeSubdirectories";
    private const string ColorNoiseReductionEntry = "colorNoiseReduction";
    private const string LuminanceNoiseReductionEntry = "luminanceNoiseReduction";
    private const string DarkToneDesaturationEntry = "darkToneDesaturation";
    private const string HighlightDesaturationEntry = "highlightDesaturation";
    private const string AdditionalBorderCorrectionEntry = "additionalBorderCorrection";
    private const string ColorModeMatrixEntry = "colorModeMatrix";
    private const string BlueToneAdjustmentEntry = "blueToneAdjustment";
    private const string LanguageEntry = "language";
    private const string WindowEntry = "window";
    private const string LeftEntry = "left";
    private const string TopEntry = "top";
    private const string WidthEntry = "width";
    private const string HeightEntry = "height";
    private const string MaximizedEntry = "maximized";

    /// <summary>No coordinate of a window is farther from 0 in Windows.</summary>
    private const int MaxCoordinate = 32767;

    private const string GermanValue = "de";
    private const string EnglishValue = "en";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        // Letters of other languages in a path stay readable.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    /// <param name="folder">The folder of the settings file.</param>
    public SettingsStore(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        Folder = folder;
    }

    /// <summary>
    /// The folder of the settings in the application data directory of the
    /// Windows user: <c>%AppData%\Merrill Converter</c> (SRS-SET-003).
    /// </summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Merrill Converter");

    /// <summary>The folder of the settings file.</summary>
    public string Folder { get; }

    /// <summary>The full path of the settings file.</summary>
    public string FilePath => Path.Combine(Folder, FileName);

    /// <inheritdoc/>
    public AppSettings Load() => TryLoad() ?? new AppSettings();

    /// <summary>The stored settings; <see langword="null"/> when the file is missing, cannot be read or is damaged as a whole.</summary>
    private AppSettings? TryLoad()
    {
        string json;
        try
        {
            json = File.ReadAllText(FilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Missing file or folder, no access, read error.
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? Read(document.RootElement)
                : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            // Empty, cut off or not JSON, or a name that is not valid text.
            return null;
        }
    }

    /// <inheritdoc/>
    public void Save(Func<AppSettings, AppSettings> change, AppSettings fallback)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(fallback);
        Save(change(TryLoad() ?? fallback));
    }

    /// <summary>
    /// Writes all settings. They are written into a temporary file that then
    /// takes the place of the settings file, so that no half-written file
    /// remains when the computer is switched off meanwhile.
    /// </summary>
    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var root = new JsonObject
        {
            [TargetDirectoryEntry] = settings.TargetDirectory,
            [ExistingTargetFileEntry] = settings.ExistingTargetFile.ToString(),
            [IncludeSubdirectoriesEntry] = settings.IncludeSubdirectories,
            [ColorNoiseReductionEntry] = settings.Conversion.ColorNoiseReduction,
            [LuminanceNoiseReductionEntry] = settings.Conversion.LuminanceNoiseReduction,
            [DarkToneDesaturationEntry] = settings.Conversion.DarkToneDesaturation,
            [HighlightDesaturationEntry] = settings.Conversion.HighlightDesaturation,
            [AdditionalBorderCorrectionEntry] = settings.Conversion.AdditionalBorderCorrection,
            [ColorModeMatrixEntry] = settings.Conversion.ColorModeMatrix,
            [BlueToneAdjustmentEntry] = settings.Conversion.BlueToneAdjustment,
            [LanguageEntry] = settings.Language switch
            {
                UiLanguage.German => GermanValue,
                UiLanguage.English => EnglishValue,
                _ => null,
            },
        };
        if (settings.Window is { } window)
        {
            root[WindowEntry] = new JsonObject
            {
                [LeftEntry] = window.Left,
                [TopEntry] = window.Top,
                [WidthEntry] = window.Width,
                [HeightEntry] = window.Height,
                [MaximizedEntry] = window.IsMaximized,
            };
        }

        Directory.CreateDirectory(Folder);
        string temporaryPath = $"{FilePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(Encoding.UTF8.GetBytes(root.ToJsonString(WriteOptions)));
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporaryPath, FilePath, overwrite: true);
        }
        catch
        {
            DeleteTemporaryFile(temporaryPath);
            throw;
        }
    }

    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The first failure is the one that is reported.
        }
    }

    private static AppSettings Read(JsonElement root)
    {
        var fresh = new AppSettings();
        ConversionOptions freshConversion = fresh.Conversion;

        return new AppSettings
        {
            TargetDirectory = ReadTargetDirectory(root),
            ExistingTargetFile = ReadRule(root, fresh.ExistingTargetFile),
            IncludeSubdirectories = ReadBoolean(root, IncludeSubdirectoriesEntry, fresh.IncludeSubdirectories),
            Conversion = new ConversionOptions
            {
                ColorNoiseReduction = ReadBoolean(root, ColorNoiseReductionEntry, freshConversion.ColorNoiseReduction),
                LuminanceNoiseReduction = ReadBoolean(root, LuminanceNoiseReductionEntry, freshConversion.LuminanceNoiseReduction),
                DarkToneDesaturation = ReadBoolean(root, DarkToneDesaturationEntry, freshConversion.DarkToneDesaturation),
                HighlightDesaturation = ReadBoolean(root, HighlightDesaturationEntry, freshConversion.HighlightDesaturation),
                AdditionalBorderCorrection = ReadBoolean(root, AdditionalBorderCorrectionEntry, freshConversion.AdditionalBorderCorrection),
                ColorModeMatrix = ReadBoolean(root, ColorModeMatrixEntry, freshConversion.ColorModeMatrix),
                BlueToneAdjustment = ReadBoolean(root, BlueToneAdjustmentEntry, freshConversion.BlueToneAdjustment),
            },
            Language = ReadLanguage(root),
            Window = ReadWindow(root),
        };
    }

    private static string? ReadTargetDirectory(JsonElement root)
    {
        string? value = ReadString(root, TargetDirectoryEntry);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static ExistingTargetFileRule ReadRule(JsonElement root, ExistingTargetFileRule fresh)
    {
        // Only the names are accepted, not numbers.
        string? value = ReadString(root, ExistingTargetFileEntry);
        foreach (ExistingTargetFileRule rule in Enum.GetValues<ExistingTargetFileRule>())
        {
            if (string.Equals(value, rule.ToString(), StringComparison.Ordinal))
            {
                return rule;
            }
        }

        return fresh;
    }

    private static UiLanguage? ReadLanguage(JsonElement root) => ReadString(root, LanguageEntry) switch
    {
        GermanValue => UiLanguage.German,
        EnglishValue => UiLanguage.English,
        _ => null,
    };

    // Size and place belong together: without one of them none is used.
    private static WindowPlacement? ReadWindow(JsonElement root)
    {
        if (!root.TryGetProperty(WindowEntry, out JsonElement window) || window.ValueKind != JsonValueKind.Object
            || ReadCoordinate(window, LeftEntry) is not { } left || ReadCoordinate(window, TopEntry) is not { } top
            || ReadCoordinate(window, WidthEntry) is not { } width || ReadCoordinate(window, HeightEntry) is not { } height
            || width <= 0 || height <= 0)
        {
            return null;
        }

        return new WindowPlacement(left, top, width, height, ReadBoolean(window, MaximizedEntry, fresh: false));
    }

    private static int? ReadCoordinate(JsonElement window, string name) =>
        window.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out int number) && Math.Abs((long)number) <= MaxCoordinate
            ? number
            : null;

    private static bool ReadBoolean(JsonElement root, string name, bool fresh)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return fresh;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fresh,
        };
    }

    private static string? ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            // Half of a character that consists of two, for example "\ud800".
            return null;
        }
    }
}
