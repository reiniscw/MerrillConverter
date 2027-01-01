using System.Buffers.Binary;

namespace MerrillConverter.Core.X3f;

/// <summary>
/// Reads X3F files: recognises the files of the supported cameras by their
/// data format and reads file header, property list, camera data and raw
/// image (SRS section 3.1).
/// </summary>
/// <remarks>
/// A file that cannot be read fails with a <see cref="ConversionException"/>
/// that carries the cause. Errors of the file system (file not found, no
/// access) are passed on as they are. A cancel during reading ends it with an
/// <see cref="OperationCanceledException"/> (section 6.2 of the architecture
/// documentation); the decoding of the raw image checks the cancellation
/// signal once per row.
/// </remarks>
public static class X3fReader
{
    /// <summary>The Merrill raw format, type and format of the image section (SRS-X3F-005).</summary>
    private const uint RawFormatMerrill = 0x0001001e;

    /// <summary>The other raw format that is accepted (SRS-X3F-005).</summary>
    private const uint RawFormatTrue = 0x0003001e;

    /// <summary>The JPEG format of the image sections with preview images (SRS-X3F-015).</summary>
    private const uint JpegFormat = 18;

    /// <summary>The type of the image sections that hold preview images, not raw images.</summary>
    private const uint PreviewImageType = 2;

    /// <summary>Opens a file for reading only (SRS-X3F-012) and reads everything that the conversion needs.</summary>
    public static X3fContent Read(string path, CancellationToken cancellationToken = default)
    {
        using var stream = OpenForReading(path);
        return Read(stream, cancellationToken);
    }

    /// <summary>Reads everything that the conversion needs from a seekable stream.</summary>
    public static X3fContent Read(Stream stream, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var header = ReadHeader(stream);
        var sections = ReadDirectory(stream);

        // Recognition by the data format (SRS-X3F-005) before anything is decoded.
        var cameraDataSection = sections.FirstOrDefault(s => s.Type == "CAMF")
            ?? throw new ConversionException(CauseCode.CameraDataMissing, "The file has no camera data.");
        byte[] cameraDataBytes = StreamUtility.ReadSection(stream, cameraDataSection, CauseCode.CameraDataMissing);
        uint cameraDataType = CameraDataSection.ReadType(cameraDataBytes);
        if (cameraDataType != CameraDataSection.SupportedType)
            throw new ConversionException(CauseCode.CameraNotSupported, $"Camera data of type {cameraDataType} are not supported.");
        var rawSection = FindRawImage(stream, sections);

        var cameraData = CameraDataSection.Read(cameraDataBytes);
        var properties = ReadProperties(stream, sections);
        byte[] rawImageBytes = StreamUtility.ReadSection(stream, rawSection, CauseCode.RawImageMissing, cancellationToken);
        var rawImage = RawImageDecoder.Decode(rawImageBytes, cancellationToken);
        return new X3fContent(header, properties, cameraData, rawImage);
    }

    /// <summary>
    /// Opens a file for reading only and reads the property list with the shot
    /// data, without camera data and raw image (SRS-X3F-013).
    /// </summary>
    public static PropertyList ReadShotData(string path)
    {
        using var stream = OpenForReading(path);
        return ReadShotData(stream);
    }

    /// <summary>Reads the property list with the shot data from a seekable stream, without camera data and raw image.</summary>
    public static PropertyList ReadShotData(Stream stream)
    {
        ReadHeader(stream);
        return ReadProperties(stream, ReadDirectory(stream));
    }

    /// <summary>
    /// Opens a file for reading only and reads its camera image, without
    /// camera data and raw image (SRS-X3F-015).
    /// </summary>
    /// <returns>The camera image; null when the file has none that can be read.</returns>
    public static CameraImage? ReadCameraImage(string path)
    {
        using var stream = OpenForReading(path);
        return ReadCameraImage(stream);
    }

    /// <summary>
    /// Reads the camera image from a seekable stream, without camera data and
    /// raw image: the JPEG image with the most pixels among the preview images
    /// that lie completely in the file.
    /// </summary>
    /// <returns>
    /// The camera image; null when there is none that can be read, which
    /// includes a stream that is no X3F file or has the format version 4.0 or
    /// higher.
    /// </returns>
    public static CameraImage? ReadCameraImage(Stream stream)
    {
        try
        {
            var header = ReadHeader(stream);
            var sections = ReadDirectory(stream);
            if (FindCameraImage(stream, sections) is not { } section) return null;

            var jpeg = new byte[section.Size - RawImageDecoder.SectionHeaderLength];
            StreamUtility.ReadExactly(stream, section.Offset + RawImageDecoder.SectionHeaderLength, jpeg);
            return new CameraImage(jpeg, header.Rotation, ReadProperties(stream, sections).IsAdobeRgb);
        }
        catch (ConversionException)
        {
            return null;
        }
    }

    /// <summary>The section of the JPEG preview image with the most pixels, or null when there is none.</summary>
    private static X3fSection? FindCameraImage(Stream stream, IReadOnlyList<X3fSection> sections)
    {
        X3fSection? largest = null;
        ulong mostPixels = 0;
        Span<byte> header = stackalloc byte[RawImageDecoder.SectionHeaderLength];
        foreach (var section in sections)
        {
            if (section.Type is not ("IMAG" or "IMA2") || section.Size <= header.Length ||
                section.Offset + section.Size > stream.Length || section.Size > Array.MaxLength)
                continue;

            StreamUtility.ReadExactly(stream, section.Offset, header);
            if (BinaryPrimitives.ReadUInt32LittleEndian(header[8..]) != PreviewImageType ||
                BinaryPrimitives.ReadUInt32LittleEndian(header[12..]) != JpegFormat)
                continue;

            ulong pixels = (ulong)BinaryPrimitives.ReadUInt32LittleEndian(header[16..]) * BinaryPrimitives.ReadUInt32LittleEndian(header[20..]);
            if (largest is not null && pixels <= mostPixels) continue;
            largest = section;
            mostPixels = pixels;
        }
        return largest;
    }

    private static FileStream OpenForReading(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 0);

    private static X3fHeader ReadHeader(Stream stream) =>
        X3fHeader.Parse(StreamUtility.ReadStart(stream, X3fHeader.Length));

    /// <summary>
    /// The directory of the sections. A directory that cannot be read, for
    /// example in a cut-off file, counts as a missing file header (decision
    /// of the project owner).
    /// </summary>
    private static IReadOnlyList<X3fSection> ReadDirectory(Stream stream) =>
        X3fDirectory.Read(stream)
        ?? throw new ConversionException(CauseCode.FileHeaderMissing,
            "The directory of the sections cannot be read.");

    /// <summary>
    /// The image section of the raw image in a supported format. A file with a
    /// raw image only in another format fails as not supported, a file without
    /// any raw image as missing the raw image.
    /// </summary>
    private static X3fSection FindRawImage(Stream stream, IReadOnlyList<X3fSection> sections)
    {
        Span<byte> header = stackalloc byte[RawImageDecoder.SectionHeaderLength];
        bool otherRawImage = false;
        foreach (var section in sections)
        {
            if (section.Type is not ("IMAG" or "IMA2") || section.Size < header.Length ||
                section.Offset + header.Length > stream.Length)
                continue;

            StreamUtility.ReadExactly(stream, section.Offset, header);
            uint type = BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);
            uint format = BinaryPrimitives.ReadUInt32LittleEndian(header[12..]);
            uint typeAndFormat = (type << 16) + format;
            if (typeAndFormat is RawFormatMerrill or RawFormatTrue) return section;
            if (type != PreviewImageType) otherRawImage = true;
        }
        throw otherRawImage
            ? new ConversionException(CauseCode.CameraNotSupported, "The raw image is stored in a format that is not supported.")
            : new ConversionException(CauseCode.RawImageMissing, "The file has no raw image.");
    }

    /// <summary>
    /// The property list. A file without one, or with one that cannot be
    /// interpreted, gives an empty list: its entries count as not present
    /// (SRS-X3F-011).
    /// </summary>
    private static PropertyList ReadProperties(Stream stream, IReadOnlyList<X3fSection> sections)
    {
        var section = sections.FirstOrDefault(s => s.Type == "PROP");
        if (section is null || section.Offset + section.Size > stream.Length || section.Size > Array.MaxLength)
            return PropertyList.Empty;
        return PropertySection.Parse(StreamUtility.ReadSection(stream, section, CauseCode.CameraDataMissing))
            ?? PropertyList.Empty;
    }
}
