using System.Buffers.Binary;
using System.Text;

namespace MerrillConverter.Core.Tests.Helpers;

/// <summary>The field types of TIFF 6.0.</summary>
internal enum TiffType : ushort
{
    Byte = 1,
    Ascii = 2,
    Short = 3,
    Long = 4,
    Rational = 5,
    SByte = 6,
    Undefined = 7,
    SShort = 8,
    SLong = 9,
    SRational = 10,
    Float = 11,
    Double = 12,
    Ifd = 13,
}

/// <summary>The tags that the tests look up, by their names in TIFF 6.0, EXIF 2.3 and DNG 1.4.</summary>
internal static class TiffTag
{
    public const ushort NewSubFileType = 254, ImageWidth = 256, ImageLength = 257, BitsPerSample = 258,
        Compression = 259, PhotometricInterpretation = 262, Make = 271, Model = 272, StripOffsets = 273,
        Orientation = 274, SamplesPerPixel = 277, RowsPerStrip = 278, StripByteCounts = 279,
        PlanarConfiguration = 284, Software = 305, DateTime = 306, SubIfds = 330, JpegInterchangeFormat = 513,
        YCbCrCoefficients = 529, YCbCrSubSampling = 530, YCbCrPositioning = 531, ReferenceBlackWhite = 532,
        ExifIfd = 34665, GpsIfd = 34853;

    public const ushort ExposureTime = 33434, FNumber = 33437, ExposureProgram = 34850,
        PhotographicSensitivity = 34855, ExifVersion = 36864, DateTimeOriginal = 36867, DateTimeDigitized = 36868,
        ExposureBiasValue = 37380, MeteringMode = 37383, Flash = 37385, FocalLength = 37386, WhiteBalance = 41987,
        FocalLengthIn35mmFilm = 41989, BodySerialNumber = 42033, LensSpecification = 42034, LensMake = 42035,
        LensModel = 42036;

    public const ushort DngVersion = 50706, DngBackwardVersion = 50707, UniqueCameraModel = 50708,
        BlackLevel = 50714, WhiteLevel = 50717, ColorMatrix1 = 50721, ColorMatrix2 = 50722,
        CameraCalibration1 = 50723, CameraCalibration2 = 50724, AsShotNeutral = 50728, BaselineExposure = 50730,
        CameraSerialNumber = 50735, LensInfo = 50736, ChromaBlurRadius = 50737, CalibrationIlluminant1 = 50778,
        CalibrationIlluminant2 = 50779, OriginalRawFileName = 50827, ActiveArea = 50829, ExtraCameraProfiles = 50933, ProfileName = 50936,
        ProfileHueSatMapDims = 50937, ProfileHueSatMapData1 = 50938, ProfileToneCurve = 50940, ForwardMatrix1 = 50964, ForwardMatrix2 = 50965, PreviewColorSpace = 50970,
        OpcodeList2 = 51009, DefaultBlackRender = 51110;
}

/// <summary>
/// One field of an image directory as it is stored: tag, type, number of
/// values and the bytes of the values in the byte order of the file.
/// </summary>
internal sealed class TiffEntry
{
    private readonly bool _littleEndian;

    public TiffEntry(ushort tag, TiffType type, uint count, long valuePosition, byte[] data, bool littleEndian)
    {
        Tag = tag;
        Type = type;
        Count = count;
        ValuePosition = valuePosition;
        Data = data;
        _littleEndian = littleEndian;
    }

    public ushort Tag { get; }

    public TiffType Type { get; }

    /// <summary>Number of values (for ASCII: of bytes, including the closing zero).</summary>
    public uint Count { get; }

    /// <summary>
    /// Position of the values in the file: the offset that the entry names,
    /// or, for values of at most four bytes, the position of the value field
    /// of the entry itself.
    /// </summary>
    public long ValuePosition { get; }

    /// <summary>The bytes of the values, in the byte order of the file.</summary>
    public byte[] Data { get; }

    /// <summary>The values of a field of an integer type (BYTE, SHORT, LONG, IFD and their signed forms).</summary>
    public long[] Integers => Type switch
    {
        TiffType.Byte or TiffType.Undefined => [.. Data.Select(b => (long)b)],
        TiffType.SByte => [.. Data.Select(b => (long)(sbyte)b)],
        TiffType.Short => Values(2, offset => ReadUInt16(offset)),
        TiffType.SShort => Values(2, offset => (short)ReadUInt16(offset)),
        TiffType.Long or TiffType.Ifd => Values(4, offset => ReadUInt32(offset)),
        TiffType.SLong => Values(4, offset => (int)ReadUInt32(offset)),
        _ => throw new InvalidOperationException($"Tag {Tag}: type {Type} is not an integer type."),
    };

    /// <summary>Numerators and denominators of a RATIONAL or SRATIONAL field.</summary>
    public (long Numerator, long Denominator)[] Rationals => Type switch
    {
        TiffType.Rational => [.. Enumerable.Range(0, (int)Count).Select(i => ((long)ReadUInt32(8 * i), (long)ReadUInt32(8 * i + 4)))],
        TiffType.SRational => [.. Enumerable.Range(0, (int)Count).Select(i => ((long)(int)ReadUInt32(8 * i), (long)(int)ReadUInt32(8 * i + 4)))],
        _ => throw new InvalidOperationException($"Tag {Tag}: type {Type} is not a rational type."),
    };

    /// <summary>The values of any numeric field as numbers; a rational with denominator 0 gives NaN.</summary>
    public double[] Numbers => Type switch
    {
        TiffType.Rational or TiffType.SRational => [.. Rationals.Select(r => r.Denominator == 0 ? double.NaN : (double)r.Numerator / r.Denominator)],
        TiffType.Float => [.. Enumerable.Range(0, (int)Count).Select(i => (double)ReadSingle(4 * i))],
        TiffType.Double => [.. Enumerable.Range(0, (int)Count).Select(i => ReadDouble(8 * i))],
        _ => [.. Integers.Select(v => (double)v)],
    };

    /// <summary>The single value of a numeric field with one value.</summary>
    public double Number => Count == 1 ? Numbers[0] : throw new InvalidOperationException($"Tag {Tag} has {Count} values.");

    /// <summary>
    /// The text of an ASCII field, or of a BYTE field holding UTF-8 (as DNG
    /// 1.4 allows for text fields), up to its first zero byte.
    /// </summary>
    public string Text
    {
        get
        {
            Encoding encoding = Type switch
            {
                TiffType.Ascii => Encoding.ASCII,
                TiffType.Byte => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
                _ => throw new InvalidOperationException($"Tag {Tag}: type {Type} is not ASCII or BYTE."),
            };
            int end = Array.IndexOf(Data, (byte)0);
            return encoding.GetString(Data, 0, end < 0 ? Data.Length : end);
        }
    }

    private long[] Values(int size, Func<int, long> read) =>
        [.. Enumerable.Range(0, (int)Count).Select(i => read(size * i))];

    private ushort ReadUInt16(int offset) => _littleEndian
        ? BinaryPrimitives.ReadUInt16LittleEndian(Data.AsSpan(offset))
        : BinaryPrimitives.ReadUInt16BigEndian(Data.AsSpan(offset));

    private uint ReadUInt32(int offset) => _littleEndian
        ? BinaryPrimitives.ReadUInt32LittleEndian(Data.AsSpan(offset))
        : BinaryPrimitives.ReadUInt32BigEndian(Data.AsSpan(offset));

    private float ReadSingle(int offset) => BitConverter.Int32BitsToSingle((int)ReadUInt32(offset));

    private double ReadDouble(int offset) => _littleEndian
        ? BinaryPrimitives.ReadDoubleLittleEndian(Data.AsSpan(offset))
        : BinaryPrimitives.ReadDoubleBigEndian(Data.AsSpan(offset));
}

/// <summary>
/// An image directory with its entries in the order of the file, its
/// sub-directories (<c>SubIFDs</c>) and its EXIF directory.
/// </summary>
internal sealed class TiffDirectory
{
    private readonly TiffFile _file;

    public TiffDirectory(TiffFile file, long position, IReadOnlyList<TiffEntry> entries, long nextPosition)
    {
        _file = file;
        Position = position;
        Entries = entries;
        NextPosition = nextPosition;
    }

    /// <summary>Position of the directory in the file.</summary>
    public long Position { get; }

    /// <summary>The entries in the order in which they are stored.</summary>
    public IReadOnlyList<TiffEntry> Entries { get; }

    /// <summary>Position of the following directory; 0 when there is none.</summary>
    public long NextPosition { get; }

    /// <summary>The directories that <c>SubIFDs</c> names, in its order.</summary>
    public IReadOnlyList<TiffDirectory> SubDirectories { get; internal set; } = [];

    /// <summary>The directory that <c>ExifIFD</c> names, or null.</summary>
    public TiffDirectory? ExifDirectory { get; internal set; }

    /// <summary>
    /// The colour profiles that <c>ExtraCameraProfiles</c> names, in its order;
    /// they are no image directories and not part of <see cref="TiffFile.AllDirectories"/>.
    /// </summary>
    public IReadOnlyList<TiffDirectory> ExtraProfiles { get; internal set; } = [];

    /// <summary>The tags in the order in which they are stored.</summary>
    public IEnumerable<ushort> Tags => Entries.Select(entry => entry.Tag);

    /// <summary>The entry of a tag.</summary>
    /// <exception cref="KeyNotFoundException">The directory has no such entry.</exception>
    public TiffEntry this[ushort tag] => Find(tag) ?? throw new KeyNotFoundException($"The directory at {Position} has no tag {tag}.");

    /// <summary>The entry of a tag, or null.</summary>
    public TiffEntry? Find(ushort tag) => Entries.FirstOrDefault(entry => entry.Tag == tag);

    public bool Contains(ushort tag) => Find(tag) is not null;

    /// <summary>The bytes of every strip (<c>StripOffsets</c>, <c>StripByteCounts</c>), from the top down.</summary>
    public byte[][] ReadStrips()
    {
        long[] offsets = this[TiffTag.StripOffsets].Integers;
        long[] counts = this[TiffTag.StripByteCounts].Integers;
        if (offsets.Length != counts.Length)
            throw new InvalidDataException($"{offsets.Length} strip offsets but {counts.Length} strip byte counts.");
        return [.. offsets.Select((offset, i) => _file.ReadBytes(offset, counts[i]))];
    }
}

/// <summary>
/// Test helper (section 8 of the test concept): reader for the structure of
/// TIFF files, written after TIFF 6.0 independently of the DNG writer of the
/// library. It reads both byte orders, the chain of image directories from
/// the header, the sub-directories (<c>SubIFDs</c>) and the EXIF directory of
/// each directory, the additional colour profiles (<c>ExtraCameraProfiles</c>,
/// after the DNG specification), every entry with type, count and values, and
/// the strips of an image. It does not interpret the image data.
/// </summary>
internal sealed class TiffFile : IDisposable
{
    private const ushort SubIfdsTag = TiffTag.SubIfds, ExifIfdTag = TiffTag.ExifIfd;

    private readonly Stream _stream;
    private readonly HashSet<long> _visited = [];

    private TiffFile(Stream stream)
    {
        _stream = stream;
        Length = stream.Length;

        byte[] header = ReadBytes(0, 8);
        IsLittleEndian = (header[0], header[1]) switch
        {
            ((byte)'I', (byte)'I') => true,
            ((byte)'M', (byte)'M') => false,
            _ => throw new InvalidDataException("The file does not start with the byte order mark of TIFF."),
        };
        Magic = ReadUInt16(header, 2);
        if (Magic != 42) throw new InvalidDataException($"The TIFF identifier is {Magic}, not 42.");
        FirstDirectoryPosition = ReadUInt32(header, 4);

        var chain = new List<TiffDirectory>();
        for (long position = FirstDirectoryPosition; position != 0;)
        {
            TiffDirectory directory = ReadDirectory(position);
            chain.Add(directory);
            position = directory.NextPosition;
        }
        Directories = chain;
    }

    /// <summary>True for "II" (little-endian), false for "MM" (big-endian).</summary>
    public bool IsLittleEndian { get; }

    /// <summary>The identifier after the byte order mark (42).</summary>
    public ushort Magic { get; }

    /// <summary>Length of the file in bytes.</summary>
    public long Length { get; }

    /// <summary>Position of the first image directory, from the header.</summary>
    public long FirstDirectoryPosition { get; }

    /// <summary>The chain of image directories that starts in the header.</summary>
    public IReadOnlyList<TiffDirectory> Directories { get; }

    /// <summary>
    /// Every directory of the file: each directory of the chain followed by
    /// its sub-directories and its EXIF directory, depth first.
    /// </summary>
    public IEnumerable<TiffDirectory> AllDirectories => Directories.SelectMany(Flatten);

    /// <summary>Opens a file; it stays open until the reader is disposed, so that strips can be read.</summary>
    public static TiffFile Open(string path) =>
        Create(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read));

    /// <summary>Reads a file held in memory.</summary>
    public static TiffFile Read(byte[] bytes) => Create(new MemoryStream(bytes, writable: false));

    public void Dispose() => _stream.Dispose();

    /// <summary>Reads <paramref name="count"/> bytes at <paramref name="position"/>.</summary>
    /// <exception cref="InvalidDataException">The range lies outside the file.</exception>
    public byte[] ReadBytes(long position, long count)
    {
        if (position < 0 || count < 0 || position + count > Length)
            throw new InvalidDataException($"The range of {count} bytes at {position} lies outside the file of {Length} bytes.");
        var bytes = new byte[count];
        _stream.Position = position;
        _stream.ReadExactly(bytes);
        return bytes;
    }

    private static TiffFile Create(Stream stream)
    {
        try
        {
            return new TiffFile(stream);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private static IEnumerable<TiffDirectory> Flatten(TiffDirectory directory)
    {
        yield return directory;
        foreach (TiffDirectory sub in directory.SubDirectories)
            foreach (TiffDirectory inner in Flatten(sub))
                yield return inner;
        if (directory.ExifDirectory is { } exif)
            foreach (TiffDirectory inner in Flatten(exif))
                yield return inner;
    }

    /// <summary>
    /// An additional colour profile: a block with the byte order mark, the
    /// identifier 0x4352 and the position of its only directory; the positions
    /// in it count from its beginning (DNG specification, <c>ExtraCameraProfiles</c>).
    /// </summary>
    private TiffDirectory ReadProfile(long start)
    {
        byte[] header = ReadBytes(start, 8);
        if (header[0] != header[1] || header[0] != (IsLittleEndian ? 'I' : 'M'))
            throw new InvalidDataException($"The colour profile at {start} does not start with the byte order mark of the file.");
        if (ReadUInt16(header, 2) != 0x4352) throw new InvalidDataException($"The colour profile at {start} has the identifier {ReadUInt16(header, 2)}.");
        TiffDirectory profile = ReadDirectory(start + ReadUInt32(header, 4), start);
        if (profile.NextPosition != 0) throw new InvalidDataException($"The colour profile at {start} has a second directory.");
        return profile;
    }

    private TiffDirectory ReadDirectory(long position) => ReadDirectory(position, 0);

    /// <param name="position">Position of the directory in the file.</param>
    /// <param name="start">Position in the file from which the positions in the directory count.</param>
    private TiffDirectory ReadDirectory(long position, long start)
    {
        if (!_visited.Add(position)) throw new InvalidDataException($"The directory at {position} is referred to more than once.");

        int count = ReadUInt16(ReadBytes(position, 2), 0);
        byte[] block = ReadBytes(position + 2, 12L * count + 4);
        var entries = new List<TiffEntry>(count);
        for (int i = 0; i < count; i++)
        {
            int slot = 12 * i;
            ushort tag = ReadUInt16(block, slot);
            var type = (TiffType)ReadUInt16(block, slot + 2);
            uint valueCount = ReadUInt32(block, slot + 4);
            long length = valueCount * (long)SizeOf(type, tag);
            long valuePosition = length <= 4 ? position + 2 + slot + 8 : start + ReadUInt32(block, slot + 8);
            entries.Add(new TiffEntry(tag, type, valueCount, valuePosition, ReadBytes(valuePosition, length), IsLittleEndian));
        }
        var directory = new TiffDirectory(this, position, entries, ReadUInt32(block, 12 * count));

        if (directory.Find(SubIfdsTag) is { } subIfds)
            directory.SubDirectories = [.. subIfds.Integers.Select(position => ReadDirectory(position))];
        if (directory.Find(ExifIfdTag) is { } exif)
            directory.ExifDirectory = ReadDirectory(exif.Integers.Single());
        if (directory.Find(TiffTag.ExtraCameraProfiles) is { } profiles)
            directory.ExtraProfiles = [.. profiles.Integers.Select(start => ReadProfile(start))];
        return directory;
    }

    private static int SizeOf(TiffType type, ushort tag) => type switch
    {
        TiffType.Byte or TiffType.Ascii or TiffType.SByte or TiffType.Undefined => 1,
        TiffType.Short or TiffType.SShort => 2,
        TiffType.Long or TiffType.SLong or TiffType.Float or TiffType.Ifd => 4,
        TiffType.Rational or TiffType.SRational or TiffType.Double => 8,
        _ => throw new InvalidDataException($"Tag {tag} has the unknown type {(ushort)type}."),
    };

    private ushort ReadUInt16(byte[] bytes, int offset) => IsLittleEndian
        ? BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset))
        : BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset));

    private uint ReadUInt32(byte[] bytes, int offset) => IsLittleEndian
        ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset))
        : BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(offset));
}
