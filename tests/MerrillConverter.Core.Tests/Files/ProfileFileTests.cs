using System.Text;
using MerrillConverter.Core.Conversion;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// TC-F-23 (WP-17.2): the four colour profiles of real files with every
/// combination of the two switches.
/// </summary>
public class ProfileFileTests
{
    /// <summary>The colour mode of the file header: a text of 32 bytes at position 72, filled up with zeros.</summary>
    private static string HeaderColorMode(string file)
    {
        using FileStream stream = File.OpenRead(TestFiles.FullPath(file));
        var header = new byte[104];
        stream.ReadExactly(header);
        return Encoding.ASCII.GetString(header, 72, 32).TrimEnd('\0').Trim();
    }

    /// <summary>
    /// The first test file of each camera and colour mode of the shot data, and
    /// the first one whose file header names another colour mode; a single empty
    /// entry when there are none, which the test skips.
    /// </summary>
    public static TheoryData<string> Files()
    {
        var modes = TestFiles.All.Select(file => (File: file, Mode: X3fReader.ReadShotData(TestFiles.FullPath(file))["CM_DESC"])).ToList();
        var files = modes.GroupBy(file => (Path.GetDirectoryName(file.File), file.Mode)).Select(group => group.First().File).ToList();
        if (modes.FirstOrDefault(file => file.Mode is not null && file.Mode != HeaderColorMode(file.File)).File is { } differing && !files.Contains(differing))
            files.Add(differing);
        var data = new TheoryData<string>();
        foreach (string file in files.Count > 0 ? files : [""]) data.Add(file);
        return data;
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void TC_F_23_FourColorProfiles_HaveTheSameValuesWithEverySwitch(string testFile)
    {
        string path = TestFiles.Require(testFile);
        X3fContent content = X3fReader.Read(path, TestContext.Current.CancellationToken);
        TestContext.Current.SendDiagnosticMessage($"{testFile}: colour mode {content.Properties["CM_DESC"]}, in the file header {content.Header.ColorMode}.");

        // SRS-COL-022; the camera data of all test files know the mode of the shot data.
        bool neutral = (content.Properties["CM_DESC"] ?? content.Header.ColorMode) == "Neutral";
        var known = new Dictionary<string, Dictionary<ushort, byte[]>>();
        foreach (bool darkTones in new[] { true, false })
        {
            var strips = new Dictionary<bool, byte[][]>();
            foreach (bool colorMode in new[] { false, true })
                foreach (bool blueTones in new[] { true, false })
                {
                    var options = new ConversionOptions { DarkToneDesaturation = darkTones, BlueToneAdjustment = blueTones, ColorModeMatrix = colorMode };
                    using TiffFile dng = Convert(content, path, options);
                    var profiles = DngProfiles.Read(dng);

                    string main = "Merrill Converter" + (colorMode ? " Color Mode" : "") + (blueTones && neutral ? "" : " Blue Off");
                    Assert.Equal(main, profiles[0].Name);
                    Assert.Equal(4, profiles.Select(profile => profile.Name).Distinct().Count());
                    foreach (var (name, fields) in profiles)
                    {
                        if (known.TryAdd(name, fields)) continue;
                        Assert.Equal(known[name].Keys.Order(), fields.Keys.Order());
                        foreach (var (tag, data) in fields)
                            Assert.True(known[name][tag].AsSpan().SequenceEqual(data), $"{main}: tag {tag} of the profile \"{name}\" differs.");
                    }

                    // The layer values depend on the matrix only through the desaturation of the dark tones.
                    byte[][] values = dng.Directories[0].SubDirectories[0].ReadStrips();
                    bool key = darkTones && colorMode;
                    if (strips.TryAdd(key, values)) continue;
                    Assert.True(strips[key].Length == values.Length && strips[key].Zip(values).All(pair => pair.First.AsSpan().SequenceEqual(pair.Second)),
                        $"{main}, dark tones {darkTones}: the layer values differ.");
                }
        }

        // SRS-COL-018: the matrices of the profiles with the colour mode of the shot data, not those of the file header.
        if (content.Properties["CM_DESC"] is not { } mode || mode == content.Header.ColorMode) return;
        using TiffFile asInShotData = Convert(content with { Header = content.Header with { ColorMode = mode } }, path, new ConversionOptions { ColorModeMatrix = true });
        using TiffFile asInHeader = Convert(TestFiles.AsReadByThePrototype(content), path, new ConversionOptions { ColorModeMatrix = true });
        byte[] expected = known["Merrill Converter Color Mode"][TiffTag.ColorMatrix1];
        Assert.Equal(expected, asInShotData.Directories[0][TiffTag.ColorMatrix1].Data);
        Assert.NotEqual(expected, asInHeader.Directories[0][TiffTag.ColorMatrix1].Data);
    }

    /// <summary>Converts a copy of the content, because the steps change the layer values in place.</summary>
    private static TiffFile Convert(X3fContent content, string path, ConversionOptions options)
    {
        var image = new RawImage(content.RawImage.Width, content.RawImage.Height);
        content.RawImage.Data.CopyTo(image.Data, 0);
        using var output = new MemoryStream();
        var result = FileConverter.Convert(content with { RawImage = image }, Path.GetFileName(path), output, options,
            new StepContext(TestContext.Current.CancellationToken));
        Assert.Equal(ResultStatus.Converted, result.Status);
        return TiffFile.Read(output.ToArray());
    }
}
