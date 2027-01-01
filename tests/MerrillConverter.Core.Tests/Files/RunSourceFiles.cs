namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// The source files of the file tests of a run that need a given number of
/// files (TC-F-13, TC-F-15 of section 6.4 of the test concept): test files,
/// copied under other names where fewer are present. The test files are only
/// read; the copies lie in a folder of the test.
/// </summary>
internal static class RunSourceFiles
{
    /// <summary>
    /// The full paths of <paramref name="count"/> source files: the first test
    /// files in the order of <see cref="TestFiles.All"/> and, where fewer are
    /// present, copies of them under other names in <paramref name="copyFolder"/>.
    /// Skips the test when the test files are missing.
    /// </summary>
    public static IReadOnlyList<string> Take(int count, string copyFolder)
    {
        TestFiles.SkipUnlessPresent();
        IReadOnlyList<string> present = TestFiles.All;

        var files = new List<string>();
        for (int i = 0; i < count; i++)
        {
            string testFile = TestFiles.FullPath(present[i % present.Count]);
            if (i < present.Count)
            {
                files.Add(testFile);
                continue;
            }

            Directory.CreateDirectory(copyFolder);
            string copy = Path.Combine(copyFolder, $"COPY{i:D2}_{Path.GetFileName(testFile)}");
            File.Copy(testFile, copy);
            File.SetAttributes(copy, FileAttributes.Normal);
            files.Add(copy);
        }

        return files;
    }
}
