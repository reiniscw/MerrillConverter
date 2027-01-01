using System.Text.Json;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// Helper of the file tests (section 8 of the test concept): finds the test
/// files and the reference DNGs and reports a test as skipped when they are
/// missing.
/// </summary>
/// <remarks>
/// <para>
/// The test data lie in the folder that the environment variable
/// <c>MERRILLCONVERTER_TESTDATA</c> names, otherwise in <c>TestData/</c>
/// beside <c>MerrillConverter.slnx</c>. The test files are all X3F files in
/// it except those in <c>Reference/</c>: the acceptance test set, which is part
/// of the repository and listed in <c>tools/acceptance-test-set.json</c>, and
/// the private shots.
/// </para>
/// <para>
/// The reference DNG of a test file lies in
/// <c>Reference/&lt;option set&gt;/&lt;folder of the test file&gt;/&lt;name&gt;.dng</c>.
/// </para>
/// </remarks>
internal static class TestFiles
{
    /// <summary>Environment variable that names the folder of the test data.</summary>
    public const string EnvironmentVariable = "MERRILLCONVERTER_TESTDATA";

    private const string SolutionFile = "MerrillConverter.slnx";
    private const string ReferenceFolder = "Reference";

    private static readonly Lazy<string?> RepositoryRootValue = new(FindRepositoryRoot);
    private static readonly Lazy<IReadOnlyList<string>> AllValue = new(FindAll);
    private static readonly Lazy<IReadOnlyDictionary<string, string>> ChecksumsValue = new(ReadChecksums);
    private static readonly Lazy<IReadOnlyList<string>> AcceptanceTestSetValue = new(() => ChecksumsValue.Value.Keys.ToList());

    /// <summary>The folder that holds <c>MerrillConverter.slnx</c>, or null when it is not found.</summary>
    public static string? RepositoryRoot => RepositoryRootValue.Value;

    /// <summary>Whether the environment variable names the folder of the test data instead of that of the repository.</summary>
    public static bool IsFolderSetByEnvironment => Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 };

    /// <summary>The folder of the test data, or null when it cannot be determined.</summary>
    public static string? TestDataFolder =>
        Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 } folder
            ? Path.GetFullPath(folder)
            : RepositoryRoot is { } root ? Path.Combine(root, "TestData") : null;

    /// <summary>
    /// The relative paths of all test files that are present, with <c>/</c> as
    /// separator, in ordinal order.
    /// </summary>
    public static IReadOnlyList<string> All => AllValue.Value;

    /// <summary>The relative paths of the files of the acceptance test set, from its list.</summary>
    public static IReadOnlyList<string> AcceptanceTestSet => AcceptanceTestSetValue.Value;

    /// <summary>The SHA-256 checksums of the files of the acceptance test set by their relative paths, from its list.</summary>
    public static IReadOnlyDictionary<string, string> Checksums => ChecksumsValue.Value;

    /// <summary>The test files as data of a theory; a single empty entry when there are none, which the test skips.</summary>
    public static TheoryData<string> TheoryData()
    {
        var data = new TheoryData<string>();
        foreach (string file in All.Count > 0 ? All : [""]) data.Add(file);
        return data;
    }

    /// <summary>
    /// Skips the test unless the folder of the test data, the list and every
    /// file of the acceptance test set are present.
    /// </summary>
    public static void SkipUnlessPresent()
    {
        string? folder = TestDataFolder;
        Assert.SkipWhen(folder is null || !Directory.Exists(folder),
            $"The folder of the test data is missing ({folder ?? $"no {SolutionFile} found"}); restore it from the repository or correct {EnvironmentVariable}.");
        Assert.SkipWhen(AcceptanceTestSet.Count == 0, "The list of the acceptance test set (tools/acceptance-test-set.json) is missing or empty.");

        var missing = AcceptanceTestSet.Where(file => !File.Exists(FullPath(file))).ToList();
        Assert.SkipWhen(missing.Count > 0,
            $"Files of the acceptance test set are missing in {folder}: {string.Join(", ", missing)}. They are part of the repository (TestData/).");
    }

    /// <summary>The full path of a test file given by its relative path; skips the test when it is missing.</summary>
    public static string Require(string relativePath)
    {
        SkipUnlessPresent();
        Assert.SkipWhen(relativePath.Length == 0, "No test files are present.");
        string path = FullPath(relativePath);
        Assert.SkipUnless(File.Exists(path), $"The test file {relativePath} is missing.");
        return path;
    }

    /// <summary>The full path of the reference DNG of a test file for an option set (R1, R2, R3).</summary>
    public static string ReferenceDng(string optionSet, string relativePath)
    {
        string folder = Path.GetDirectoryName(relativePath) ?? "";
        return FullPath(Path.Combine(ReferenceFolder, optionSet, folder, Path.GetFileNameWithoutExtension(relativePath) + ".dng"));
    }

    /// <summary>The full path of the reference DNG of a test file; skips the test when the test files or the DNG are missing.</summary>
    public static string RequireReferenceDng(string optionSet, string relativePath)
    {
        Require(relativePath);
        string path = ReferenceDng(optionSet, relativePath);
        Assert.SkipUnless(File.Exists(path), $"The reference DNG {path} is missing. Run the script of tools/ that writes the reference DNGs.");
        return path;
    }

    /// <summary>
    /// The content without the colour space (<c>COLORSPACE</c>) and the colour
    /// mode (<c>CM_DESC</c>) of the shot data, for the comparison with the
    /// reference DNGs: the prototype treats every shot as one in sRGB and takes
    /// the colour mode from the file header (section 5.4 of the test concept).
    /// </summary>
    public static X3fContent AsReadByThePrototype(X3fContent content) => Without(content, "COLORSPACE", "CM_DESC");

    /// <summary>The content without the colour space of the shot (<c>COLORSPACE</c>), which then counts as sRGB (SRS-COL-014).</summary>
    public static X3fContent WithoutColorSpace(X3fContent content) => Without(content, "COLORSPACE");

    private static X3fContent Without(X3fContent content, params string[] names) => content with
    {
        Properties = new PropertyList(content.Properties.Names
            .Where(name => !names.Contains(name))
            .Select(name => new KeyValuePair<string, string>(name, content.Properties[name] ?? ""))),
    };

    /// <summary>The full path of a file given relative to the folder of the test data.</summary>
    public static string FullPath(string relativePath) =>
        Path.GetFullPath(Path.Combine(TestDataFolder ?? "", relativePath));

    private static string? FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFile))) return directory.FullName;
        }
        return null;
    }

    private static IReadOnlyList<string> FindAll()
    {
        string? folder = TestDataFolder;
        if (folder is null || !Directory.Exists(folder)) return [];

        string reference = Path.Combine(folder, ReferenceFolder) + Path.DirectorySeparatorChar;
        var options = new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive };
        return Directory.EnumerateFiles(folder, "*.x3f", options)
            .Where(path => !path.StartsWith(reference, StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static IReadOnlyDictionary<string, string> ReadChecksums()
    {
        if (RepositoryRoot is not { } root) return new Dictionary<string, string>();
        string list = Path.Combine(root, "tools", "acceptance-test-set.json");
        if (!File.Exists(list)) return new Dictionary<string, string>();

        using var document = JsonDocument.Parse(File.ReadAllText(list));
        return document.RootElement.GetProperty("files").EnumerateArray().ToDictionary(
            file => file.GetProperty("folder").GetString() + "/" + file.GetProperty("name").GetString(),
            file => file.GetProperty("sha256").GetString() ?? "");
    }
}
