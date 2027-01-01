using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Dng;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// File tests of the DNG writer (WP-2.9, WP-2.10): a real X3F file per
/// camera, written with the values of its reference DNG and compared with the
/// X3F file and the reference DNG.
/// </summary>
public class DngWritingTests
{
    /// <summary>Fields whose values depend on the layout of the file or on the preview images, which the test makes up.</summary>
    private static readonly HashSet<ushort> LayoutTags =
    [
        TiffTag.ImageWidth, TiffTag.ImageLength, TiffTag.StripOffsets, TiffTag.StripByteCounts,
        TiffTag.RowsPerStrip, TiffTag.SubIfds, TiffTag.ExifIfd,
    ];

    /// <summary>Fields of the first image directory that name the program that wrote the file.</summary>
    private static readonly HashSet<ushort> ProgramTags = [TiffTag.Software, TiffTag.ProfileName];

    /// <summary>
    /// Fields that the prototype wrote with a wrong value into the reference
    /// DNGs: <c>PreviewColorSpace</c> 1 (Gray Gamma 2.2) instead of 2 (sRGB,
    /// SRS-PRV-010). The value of the product is checked on its own.
    /// </summary>
    private static readonly HashSet<ushort> WrongInReferenceTags = [TiffTag.PreviewColorSpace];

    /// <summary>The first file of the acceptance test set of each camera.</summary>
    public static TheoryData<string> OneFilePerCamera()
    {
        var data = new TheoryData<string>();
        var files = TestFiles.AcceptanceTestSet
            .GroupBy(file => Path.GetFileName(Path.GetDirectoryName(file)), StringComparer.OrdinalIgnoreCase)
            .Select(camera => camera.First())
            .ToList();
        foreach (string file in files.Count > 0 ? files : [""]) data.Add(file);
        return data;
    }

    [Theory]
    [MemberData(nameof(OneFilePerCamera))]
    public void WriteDng_RawImageDecodesToTheX3fRawImageAndTheFieldsEqualTheReferenceDng(string testFile)
    {
        string referencePath = TestFiles.RequireReferenceDng("R1", testFile);
        string path = TestFiles.FullPath(testFile);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        X3fContent x3f = X3fReader.Read(path, cancellationToken);
        ushort[] rawImage = (ushort[])x3f.RawImage.Data.Clone();

        using TiffFile reference = TiffFile.Open(referencePath);
        TiffDirectory referenceFirst = reference.Directories[0];
        TiffDirectory referenceRaw = referenceFirst.SubDirectories[0];
        long[] area = referenceRaw[TiffTag.ActiveArea].Integers; // top, left, bottom, right
        var content = new DngContent
        {
            Image = x3f.RawImage,
            ActiveArea = new PixelRectangle((int)area[1], (int)area[0], (int)area[3], (int)area[2]),
            Levels = new BlackAndWhiteLevel(referenceRaw[TiffTag.BlackLevel].Numbers, [.. referenceRaw[TiffTag.WhiteLevel].Integers.Select(level => (int)level)]),
            Profile = new ColorProfile(
                referenceFirst[TiffTag.AsShotNeutral].Numbers,
                referenceFirst[TiffTag.CameraCalibration1].Numbers,
                referenceFirst[TiffTag.BaselineExposure].Number,
                new ProfileVariant(referenceFirst[TiffTag.ColorMatrix1].Numbers, referenceFirst[TiffTag.ForwardMatrix1].Numbers, false, false)),
            Previews = DngTestContent.Previews(),
            Rotation = x3f.Header.Rotation,
            Properties = x3f.Properties,
            OriginalFileName = Path.GetFileName(path),
        };

        DirectoryInfo folder = Directory.CreateTempSubdirectory("MerrillConverter.Tests.");
        try
        {
            string dngPath = Path.Combine(folder.FullName, Path.GetFileNameWithoutExtension(path) + ".dng");
            using (var stream = new FileStream(dngPath, FileMode.CreateNew, FileAccess.Write))
                DngWriter.Write(content, stream, new StepContext(cancellationToken));

            using TiffFile written = TiffFile.Open(dngPath);
            TiffDirectory first = written.Directories[0];
            TiffDirectory raw = first.SubDirectories[0];

            // The raw image: exactly the layer values of the X3F file (SRS-DNG-006).
            Assert.Equal(rawImage, x3f.RawImage.Data);
            Assert.Equal(rawImage, DngImageReader.ReadSamples16(written, raw));

            // Shot data and profile as in the reference DNG: the same tags with the same types, counts and values.
            AssertSameFields(referenceFirst.ExifDirectory!, first.ExifDirectory!, []);
            AssertSameFields(referenceFirst, first, [.. LayoutTags, .. ProgramTags, .. WrongInReferenceTags]);
            AssertSameFields(referenceFirst.SubDirectories[1], first.SubDirectories[1], [.. LayoutTags, .. WrongInReferenceTags]);
            Assert.Equal(2, first[TiffTag.PreviewColorSpace].Number);
            Assert.Equal(2, first.SubDirectories[1][TiffTag.PreviewColorSpace].Number);

            // Raw image: the same fields except compression and the gain maps of P3.
            foreach (ushort tag in new[]
            {
                TiffTag.NewSubFileType, TiffTag.ImageWidth, TiffTag.ImageLength, TiffTag.BitsPerSample,
                TiffTag.PhotometricInterpretation, TiffTag.SamplesPerPixel, TiffTag.PlanarConfiguration,
                TiffTag.BlackLevel, TiffTag.WhiteLevel, TiffTag.ChromaBlurRadius, TiffTag.ActiveArea,
            })
                AssertSameField(referenceRaw[tag], raw[tag]);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static void AssertSameFields(TiffDirectory expected, TiffDirectory actual, HashSet<ushort> valuesNotCompared)
    {
        Assert.Equal(expected.Tags, actual.Tags);
        foreach (TiffEntry entry in expected.Entries.Where(entry => !valuesNotCompared.Contains(entry.Tag)))
            AssertSameField(entry, actual[entry.Tag]);
    }

    private static void AssertSameField(TiffEntry expected, TiffEntry actual)
    {
        Assert.Equal((expected.Tag, expected.Type, expected.Count), (actual.Tag, actual.Type, actual.Count));
        Assert.True(expected.Data.AsSpan().SequenceEqual(actual.Data), $"The values of tag {expected.Tag} differ.");
    }
}
