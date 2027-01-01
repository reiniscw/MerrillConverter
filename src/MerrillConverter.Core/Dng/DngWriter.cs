using System.Reflection;
using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Jpeg;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Dng;

/// <summary>
/// Writes a DNG file (sections 3.4 to 3.6 of the SRS): little-endian TIFF
/// with the small preview image in the first image directory, the raw image
/// and the JPEG preview image in its sub-directories, the colour profiles, the
/// camera and software fields and the shot data in the first image directory
/// and in an EXIF directory.
/// </summary>
/// <remarks>
/// <para>
/// Layout of the file: header; pixels of the small preview image; JPEG
/// preview image; strips of the raw image; EXIF directory; directory of the
/// raw image; directory of the JPEG preview image; blocks of the additional
/// colour profiles; first image directory.
/// Each directory is preceded by its values that are longer than four bytes.
/// Tags, types and number formats are those of the prototype
/// (<c>Prototype/MerrillProto/DngWriter.cs</c>), with which the reference
/// DNGs of the file tests were written.
/// </para>
/// <para>
/// The camera image of the X3F file is not written (SRS-PRV-014): the DNG
/// holds no image besides the three of SRS-PRV-001 and SRS-PRV-002.
/// </para>
/// </remarks>
public static class DngWriter
{
    /// <summary>The name of the application, in <c>Software</c> (SRS-DNG-011).</summary>
    public const string ApplicationName = "Merrill Converter";

    // Fallbacks of the prototype for a property list without camera maker or model.
    private const string DefaultMake = "SIGMA";
    private const string DefaultModel = "SIGMA (unknown model)";

    private const ushort PhotometricRgb = 2;
    private const ushort PhotometricYCbCr = 6;
    private const ushort PhotometricLinearRaw = 34892;
    private const ushort CompressionNone = 1;
    private const ushort CompressionJpeg = 7;
    private const ushort IlluminantD65 = 21;
    private const uint PreviewColorSpaceSrgb = 2;
    private const uint DefaultBlackRenderNone = 1;
    private const int Layers = 3;

    /// <summary>
    /// The version of the application, as <c>Software</c> states it
    /// (SRS-DNG-011): the product version of the build
    /// (<c>Version</c> in <c>Directory.Build.props</c>), taken from the
    /// informational version of this assembly without the source revision
    /// that the build appends after a '+'.
    /// </summary>
    public static string ApplicationVersion { get; } = ReadApplicationVersion();

    /// <summary>
    /// Writes the DNG file of <paramref name="content"/> to <paramref name="output"/>,
    /// from its first byte to its last; the stream is neither flushed nor closed.
    /// </summary>
    /// <param name="content">What the DNG holds.</param>
    /// <param name="output">The stream that receives the file.</param>
    /// <param name="context">
    /// The cancellation signal is checked between the parts of the file and
    /// during the compression of the raw image; a cancel throws an
    /// <see cref="OperationCanceledException"/>.
    /// </param>
    /// <exception cref="ArgumentException">The active area does not lie inside the raw image.</exception>
    /// <exception cref="IOException">The stream cannot be written, or the file would be larger than 4 GB.</exception>
    public static void Write(DngContent content, Stream output, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(context);
        CancellationToken cancellationToken = context.CancellationToken;
        cancellationToken.ThrowIfCancellationRequested();

        RawImage image = content.Image;
        if (content.ActiveArea.Right > image.Width || content.ActiveArea.Bottom > image.Height)
            throw new ArgumentException($"The active area {content.ActiveArea} does not lie inside the image of {image.Width} x {image.Height} pixels.", nameof(content));

        // SRS-DNG-005: lossless JPEG in strips of 64 rows.
        byte[][] strips = LosslessJpegEncoder.EncodeStrips(image.Data, image.Width, image.Height, Layers, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var layout = new TiffLayout();
        RgbImage smallImage = content.Previews.SmallImage;
        JpegImage jpegImage = content.Previews.JpegImage;
        uint smallImagePosition = layout.Add(smallImage.Pixels);
        uint jpegImagePosition = layout.Add(jpegImage.Data);
        var stripPositions = new uint[strips.Length];
        var stripLengths = new uint[strips.Length];
        for (int i = 0; i < strips.Length; i++)
        {
            stripPositions[i] = layout.Add(strips[i]);
            stripLengths[i] = (uint)strips[i].Length;
        }

        var (shotFields, exifFields) = DngShotData.Build(content.Properties);
        uint exifDirectory = layout.AddDirectory(exifFields);
        uint rawImageDirectory = layout.AddDirectory(RawImageFields(content, stripPositions, stripLengths));
        uint jpegImageDirectory = layout.AddDirectory(JpegImageFields(jpegImage, jpegImagePosition));

        // SRS-COL-019: the additional colour profiles.
        uint[] profileBlocks = [.. content.Profile.Additional.Select(profile => layout.Add(TiffLayout.ToProfileBlock(ProfileFields(profile))))];

        List<TiffEntry> firstFields = FirstDirectoryFields(content, smallImagePosition, [rawImageDirectory, jpegImageDirectory], exifDirectory);
        firstFields.AddRange(shotFields);
        if (profileBlocks.Length > 0) firstFields.Add(TiffEntry.Long(DngTag.ExtraCameraProfiles, profileBlocks));
        uint firstDirectory = layout.AddDirectory(firstFields);

        cancellationToken.ThrowIfCancellationRequested();
        layout.WriteTo(output, firstDirectory, cancellationToken);
    }

    /// <summary>The value of <c>Orientation</c> for the rotation of the file header (SRS-DNG-010).</summary>
    internal static ushort Orientation(uint rotation) => rotation switch
    {
        90 => 6,
        180 => 3,
        270 => 8,
        _ => 1,
    };

    /// <summary>
    /// The first image directory: the small preview image (SRS-PRV-001,
    /// SRS-PRV-010), the sub-directories (SRS-PRV-002), the version, camera
    /// and software fields, the values that all colour profiles share
    /// (SRS-COL-006, SRS-COL-009, SRS-COL-011), the main profile and the name of the original file (SRS-MET-005).
    /// </summary>
    private static List<TiffEntry> FirstDirectoryFields(DngContent content, uint smallImagePosition, uint[] subDirectories, uint exifDirectory)
    {
        RgbImage smallImage = content.Previews.SmallImage;
        ColorProfile profile = content.Profile;
        string make = content.Properties["CAMMANUF"] ?? DefaultMake;
        string model = content.Properties["CAMMODEL"] ?? DefaultModel;

        return
        [
            TiffEntry.Long(DngTag.NewSubFileType, 1),
            TiffEntry.Long(DngTag.ImageWidth, (uint)smallImage.Width),
            TiffEntry.Long(DngTag.ImageLength, (uint)smallImage.Height),
            TiffEntry.Short(DngTag.BitsPerSample, 8, 8, 8),
            TiffEntry.Short(DngTag.Compression, CompressionNone),
            TiffEntry.Short(DngTag.PhotometricInterpretation, PhotometricRgb),
            TiffEntry.Long(DngTag.StripOffsets, smallImagePosition),
            TiffEntry.Short(DngTag.SamplesPerPixel, 3),
            TiffEntry.Long(DngTag.RowsPerStrip, (uint)smallImage.Height),
            TiffEntry.Long(DngTag.StripByteCounts, (uint)smallImage.Pixels.Length),
            TiffEntry.Short(DngTag.PlanarConfiguration, 1),
            TiffEntry.Long(DngTag.SubIfds, subDirectories),
            TiffEntry.Long(DngTag.PreviewColorSpace, PreviewColorSpaceSrgb),

            TiffEntry.Bytes(DngTag.DngVersion, 1, 4, 0, 0),
            TiffEntry.Bytes(DngTag.DngBackwardVersion, 1, 3, 0, 0),
            TiffEntry.Ascii(DngTag.Make, make),
            TiffEntry.Ascii(DngTag.Model, model),
            TiffEntry.Ascii(DngTag.UniqueCameraModel, model),
            TiffEntry.Short(DngTag.Orientation, Orientation(content.Rotation)),
            TiffEntry.Ascii(DngTag.Software, ApplicationName + " " + ApplicationVersion),
            TiffEntry.AsciiOrUtf8(DngTag.OriginalRawFileName, content.OriginalFileName),
            TiffEntry.Long(DngTag.ExifIfd, exifDirectory),

            TiffEntry.Rational(DngTag.AsShotNeutral, 1_000_000, [.. profile.AsShotNeutral]),
            TiffEntry.SRational(DngTag.CameraCalibration1, 1_000_000, profile.CameraCalibration1),
            TiffEntry.SRational(DngTag.BaselineExposure, 1_000_000, profile.BaselineExposure),
            .. ProfileFields(profile.Main),
        ];
    }

    /// <summary>
    /// The fields of one colour profile (SRS-COL-007, SRS-COL-008, SRS-COL-010,
    /// SRS-COL-012, SRS-COL-013, SRS-COL-015), the same for the main profile and
    /// for an additional one.
    /// </summary>
    private static List<TiffEntry> ProfileFields(ProfileVariant profile)
    {
        var toneCurve = new float[2 * ToneCurve.Points.Count];
        for (int i = 0; i < ToneCurve.Points.Count; i++)
        {
            toneCurve[2 * i] = ToneCurve.Points[i].Input;
            toneCurve[2 * i + 1] = ToneCurve.Points[i].Output;
        }

        List<TiffEntry> fields =
        [
            TiffEntry.SRational(DngTag.ColorMatrix1, 1_000_000, profile.ColorMatrix1),
            TiffEntry.SRational(DngTag.ForwardMatrix1, 1_000_000, profile.ForwardMatrix1),
            TiffEntry.Short(DngTag.CalibrationIlluminant1, IlluminantD65),
            TiffEntry.Float(DngTag.ProfileToneCurve, toneCurve),
            TiffEntry.Long(DngTag.DefaultBlackRender, DefaultBlackRenderNone),
            TiffEntry.Ascii(DngTag.ProfileName, profile.Name),
        ];
        if (profile.BlueToneAdjustment)
        {
            fields.Add(TiffEntry.Long(DngTag.ProfileHueSatMapDims,
                BlueToneAdjustment.HueDivisions, BlueToneAdjustment.SaturationDivisions, BlueToneAdjustment.ValueDivisions));
            fields.Add(TiffEntry.Float(DngTag.ProfileHueSatMapData1, HueTable()));
        }
        return fields;
    }

    /// <summary>
    /// The values of <c>ProfileHueSatMapData1</c>: for each hue and each
    /// saturation the hue shift in degrees and the factors 1 for saturation
    /// and value, the saturation varying fastest (SRS-COL-015).
    /// </summary>
    private static List<float> HueTable()
    {
        var table = new List<float>(3 * BlueToneAdjustment.HueDivisions * BlueToneAdjustment.SaturationDivisions);
        foreach (float shift in BlueToneAdjustment.HueShifts)
            for (int saturation = 0; saturation < BlueToneAdjustment.SaturationDivisions; saturation++)
                table.AddRange([shift, 1, 1]);
        return table;
    }

    /// <summary>
    /// The directory of the raw image (SRS-DNG-002 to SRS-DNG-005,
    /// SRS-DNG-008), with the gain maps of SRS-DNG-007 in <c>OpcodeList2</c>
    /// when the content has border correction tables.
    /// </summary>
    private static List<TiffEntry> RawImageFields(DngContent content, uint[] stripPositions, uint[] stripLengths)
    {
        RawImage image = content.Image;
        var area = content.ActiveArea;
        List<TiffEntry> fields =
        [
            TiffEntry.Long(DngTag.NewSubFileType, 0),
            TiffEntry.Long(DngTag.ImageWidth, (uint)image.Width),
            TiffEntry.Long(DngTag.ImageLength, (uint)image.Height),
            TiffEntry.Short(DngTag.BitsPerSample, 16, 16, 16),
            TiffEntry.Short(DngTag.Compression, CompressionJpeg),
            TiffEntry.Short(DngTag.PhotometricInterpretation, PhotometricLinearRaw),
            TiffEntry.Long(DngTag.StripOffsets, stripPositions),
            TiffEntry.Short(DngTag.SamplesPerPixel, Layers),
            TiffEntry.Long(DngTag.RowsPerStrip, LosslessJpegEncoder.RowsPerStrip),
            TiffEntry.Long(DngTag.StripByteCounts, stripLengths),
            TiffEntry.Short(DngTag.PlanarConfiguration, 1),
            TiffEntry.Rational(DngTag.BlackLevel, 10_000, [.. content.Levels.BlackLevel]),
            TiffEntry.Long(DngTag.WhiteLevel, [.. content.Levels.WhiteLevel.Select(level => checked((uint)level))]),
            TiffEntry.Rational(DngTag.ChromaBlurRadius, 1, 0.0),
            TiffEntry.Long(DngTag.ActiveArea, (uint)area.Top, (uint)area.Left, (uint)area.Bottom, (uint)area.Right),
        ];
        if (content.BorderCorrection is { } tables)
            fields.Add(TiffEntry.Undefined(GainMapOpcodeList.Tag, GainMapOpcodeList.Build(tables, image.Width, image.Height, area)));
        return fields;
    }

    /// <summary>The directory of the JPEG preview image (SRS-PRV-002, SRS-PRV-010, SRS-PRV-012).</summary>
    private static List<TiffEntry> JpegImageFields(JpegImage jpegImage, uint position) =>
    [
        TiffEntry.Long(DngTag.NewSubFileType, 1),
        TiffEntry.Long(DngTag.ImageWidth, (uint)jpegImage.Width),
        TiffEntry.Long(DngTag.ImageLength, (uint)jpegImage.Height),
        TiffEntry.Short(DngTag.BitsPerSample, 8, 8, 8),
        TiffEntry.Short(DngTag.Compression, CompressionJpeg),
        TiffEntry.Short(DngTag.PhotometricInterpretation, PhotometricYCbCr),
        TiffEntry.Long(DngTag.StripOffsets, position),
        TiffEntry.Short(DngTag.SamplesPerPixel, 3),
        TiffEntry.Long(DngTag.RowsPerStrip, (uint)jpegImage.Height),
        TiffEntry.Long(DngTag.StripByteCounts, (uint)jpegImage.Data.Length),
        TiffEntry.Short(DngTag.PlanarConfiguration, 1),
        TiffEntry.Rational(DngTag.YCbCrCoefficients, 1000, 0.299, 0.587, 0.114),
        TiffEntry.Short(DngTag.YCbCrSubSampling, 1, 1),
        TiffEntry.Short(DngTag.YCbCrPositioning, 1),
        TiffEntry.Rational(DngTag.ReferenceBlackWhite, 1, 0, 255, 128, 255, 128, 255),
        TiffEntry.Long(DngTag.PreviewColorSpace, PreviewColorSpaceSrgb),
    ];

    private static string ReadApplicationVersion()
    {
        string version = typeof(DngWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? throw new InvalidOperationException("The library carries no informational version.");
        int sourceRevision = version.IndexOf('+');
        return sourceRevision < 0 ? version : version[..sourceRevision];
    }
}
