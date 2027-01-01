// Feasibility prototype - not production code.
//
// The choice of DNG tags and the derivation of the colour matrices follow
// the Kalpanika X3F Tools (https://github.com/Kalpanika/x3f), Copyright (c)
// 2015 Roland Karlsson, Erik Karlsson, Mark Roden, BSD-style licence - see
// Prototype/THIRD-PARTY-NOTICES.txt. The TIFF container is written by own code.

using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace MerrillProto;

internal enum RawCompression { None, LosslessJpeg, Deflate }

/// <summary>An 8-bit sRGB image, three values per pixel.</summary>
internal sealed record RgbImage(byte[] Data, int Width, int Height);

/// <summary>
/// Writes a LinearRaw DNG. With preview images the file is laid out as Adobe
/// does it: a small uncompressed image in the first directory, the raw data
/// and a larger JPEG preview in sub-directories.
/// </summary>
internal static partial class DngWriter
{
    private const ushort TypeByte = 1, TypeAscii = 2, TypeShort = 3, TypeLong = 4, TypeRational = 5,
        TypeUndefined = 7, TypeSRational = 10, TypeFloat = 11;
    private const int RowsPerStrip = 64;

    /// <summary>
    /// Whether the profile in the DNG carries the tone curve of the camera
    /// JPEG. The exposure is then set so that the white of the camera JPEG
    /// is the white of the curve; brighter raw values stay in the file.
    /// </summary>
    public static bool CameraToneCurve { get; set; } = true;

    /// <summary>
    /// Test aid: white balance gains to store as the white balance of the
    /// shot instead of the real ones. Everything else stays as it is, so the
    /// DNG looks to the raw converter as if the user had changed the white
    /// balance there.
    /// </summary>
    public static double[]? SimulatedGain { get; set; }

    public static RawCompression Compression { get; set; } = RawCompression.LosslessJpeg;

    /// <summary>Test aid: store the differences between neighbours before Deflate (TIFF predictor 2).</summary>
    public static bool DeflatePredictor { get; set; } = true;

    public static CompressionLevel DeflateLevel { get; set; } = CompressionLevel.Optimal;

    private sealed record Entry(ushort Tag, ushort Type, uint Count, byte[] Value);

    /// <summary>
    /// Builds an OpcodeList2 with one GainMap per layer. The raw converter
    /// applies it after cropping to the active area, so the map, which covers
    /// the whole stored image, is positioned relative to that area.
    /// </summary>
    private static byte[] BuildGainMaps(SpatialGain gain, RawImage image, int[] activeArea)
    {
        const uint GainMapId = 9, GainMapVersion = 0x01030000;
        double activeRows = activeArea[2] - activeArea[0], activeColumns = activeArea[3] - activeArea[1];

        using var stream = new MemoryStream();
        byte[] buffer = new byte[8];

        // Opcode lists are big-endian, whatever the byte order of the file.
        void U32(uint v) { BinaryPrimitives.WriteUInt32BigEndian(buffer, v); stream.Write(buffer, 0, 4); }
        void F64(double v) { BinaryPrimitives.WriteDoubleBigEndian(buffer, v); stream.Write(buffer, 0, 8); }
        void F32(float v) { BinaryPrimitives.WriteSingleBigEndian(buffer, v); stream.Write(buffer, 0, 4); }

        U32((uint)gain.Tables.Length);
        for (int layer = 0; layer < gain.Tables.Length; layer++)
        {
            var t = gain.Tables[layer];
            U32(GainMapId);
            U32(GainMapVersion);
            U32(0);                                   // flags
            U32((uint)(76 + 4 * t.Gain.Length));      // size of the parameters that follow

            U32(0); U32(0);                           // top, left
            U32((uint)activeRows); U32((uint)activeColumns); // bottom, right
            U32((uint)layer); U32(1);                 // plane, planes
            U32(1); U32(1);                           // row pitch, column pitch
            U32((uint)t.Rows); U32((uint)t.Columns);  // map points
            F64(image.Rows / activeRows / (t.Rows - 1));          // map spacing, vertical
            F64(image.Columns / activeColumns / (t.Columns - 1)); // map spacing, horizontal
            F64(-activeArea[0] / activeRows);                     // map origin, vertical
            F64(-activeArea[1] / activeColumns);                  // map origin, horizontal
            U32(1);                                   // map planes
            foreach (double g in t.Gain) F32((float)g);
        }
        return stream.ToArray();
    }

    public static void Write(string path, RawImage image, ColorData color, string make, string model, uint rotation,
        SpatialGain? gainMap = null, IReadOnlyDictionary<string, string>? properties = null,
        string? originalFileName = null, RgbImage? thumbnail = null, byte[]? previewJpeg = null)
    {
        int stripCount = (image.Rows + RowsPerStrip - 1) / RowsPerStrip;
        int rowBytes = image.Columns * 3 * 2;

        // Compressed strips are made first, because their sizes are needed for the directory.
        byte[][]? strips = null;
        if (Compression != RawCompression.None)
        {
            strips = new byte[stripCount][];
            Parallel.For(0, stripCount, i =>
            {
                int first = i * RowsPerStrip, rows = Math.Min(RowsPerStrip, image.Rows - first);
                strips[i] = Compression == RawCompression.LosslessJpeg
                    ? LosslessJpeg.Encode(image.Data, image.Columns, first, rows)
                    : Deflate(image, first, rows);
            });
        }

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        stream.Write(new byte[8]); // header, filled in at the end
        long position = 8;

        uint Place(ReadOnlySpan<byte> data)
        {
            if ((position & 1) != 0) { stream.WriteByte(0); position++; }
            uint offset = checked((uint)position);
            stream.Write(data);
            position += data.Length;
            return offset;
        }

        uint thumbnailOffset = thumbnail is null ? 0 : Place(thumbnail.Data);
        uint previewOffset = previewJpeg is null ? 0 : Place(previewJpeg);

        var stripOffsets = new uint[stripCount];
        var stripSizes = new uint[stripCount];
        if (strips is null)
        {
            uint imageStart = Place(MemoryMarshal.AsBytes(image.Data.AsSpan())); // little-endian machine assumed
            for (int i = 0; i < stripCount; i++)
            {
                int rows = Math.Min(RowsPerStrip, image.Rows - i * RowsPerStrip);
                stripOffsets[i] = imageStart + (uint)(i * RowsPerStrip * (long)rowBytes);
                stripSizes[i] = (uint)(rows * (long)rowBytes);
            }
        }
        else
        {
            for (int i = 0; i < stripCount; i++)
            {
                stripOffsets[i] = Place(strips[i]);
                stripSizes[i] = (uint)strips[i].Length;
            }
        }

        // Directory of the raw image.
        var raw = new List<Entry>
        {
            Long(254, 0),                                           // NewSubFileType: main image
            Long(256, (uint)image.Columns),                         // ImageWidth
            Long(257, (uint)image.Rows),                            // ImageLength
            Short(258, 16, 16, 16),                                 // BitsPerSample
            Short(259, Compression switch                           // Compression
            {
                RawCompression.LosslessJpeg => 7,
                RawCompression.Deflate => 8,
                _ => 1,
            }),
            Short(262, 34892),                                      // PhotometricInterpretation: LinearRaw
            Long(273, stripOffsets),                                // StripOffsets
            Short(277, 3),                                          // SamplesPerPixel
            Long(278, RowsPerStrip),                                // RowsPerStrip
            Long(279, stripSizes),                                  // StripByteCounts
            Short(284, 1),                                          // PlanarConfiguration: chunky
            Rational(50714, 10000, color.BlackLevel),               // BlackLevel
            Long(50717, color.WhiteLevel),                          // WhiteLevel
            Rational(50737, 1, 0.0),                                // ChromaBlurRadius: none
        };
        if (Compression == RawCompression.Deflate && DeflatePredictor)
            raw.Add(Short(317, 2));                                 // Predictor: horizontal differences
        if (color.ActiveArea is { } a)
            raw.Add(Long(50829, (uint)a[0], (uint)a[1], (uint)a[2], (uint)a[3])); // ActiveArea
        if (gainMap is not null && color.ActiveArea is { } area)
        {
            byte[] opcodes = BuildGainMaps(gainMap, image, area);
            raw.Add(new Entry(51009, TypeUndefined, (uint)opcodes.Length, opcodes)); // OpcodeList2
        }

        double[] colorMatrix = Mat3.Inverse(color.BmtToXyz);
        double[] forwardMatrix = Mat3.Mul(Mat3.BradfordD65ToD50, color.BmtToXyz);
        double[] calibration = Mat3.Diag(Invert(color.GainD65));
        double[] neutral = Invert(SimulatedGain ?? color.Gain);

        // First directory: what describes the shot and the colour profile.
        var main = new List<Entry>
        {
            Ascii(271, make),                                       // Make
            Ascii(272, model),                                      // Model
            Short(274, Orientation(rotation)),                      // Orientation
            Ascii(305, "Merrill Converter prototype"),              // Software
            new(50706, TypeByte, 4, [1, 4, 0, 0]),                  // DNGVersion
            // Deflate needs a reader for DNG 1.4, the gain map one for DNG 1.3.
            new(50707, TypeByte, 4, [1, (byte)(Compression == RawCompression.Deflate ? 4 : 3), 0, 0]), // DNGBackwardVersion
            Ascii(50708, model),                                    // UniqueCameraModel
            SRational(50721, colorMatrix),                          // ColorMatrix1
            SRational(50723, calibration),                          // CameraCalibration1
            Rational(50728, 1000000, neutral),                      // AsShotNeutral
            Short(50778, 21),                                       // CalibrationIlluminant1: D65
            Ascii(50936, "Merrill Converter prototype"),            // ProfileName
            SRational(50964, forwardMatrix),                        // ForwardMatrix1
            Long(51110, 1),                                         // DefaultBlackRender: none
        };
        // The raw converter scales the values so that the layer with the
        // smallest white balance gain reaches 1 at its white level.
        double exposure = CameraToneCurve
            ? color.IsoScaling * color.Gain.Min() / ToneCurve.WhiteLevel
            : color.IsoScaling;
        main.Add(SRational(50730, Math.Log2(exposure)));            // BaselineExposure
        if (CameraToneCurve)
        {
            var curve = new byte[4 * ToneCurve.Points.Length];
            for (int i = 0; i < ToneCurve.Points.Length; i++)
                BinaryPrimitives.WriteSingleLittleEndian(curve.AsSpan(4 * i), ToneCurve.Points[i]);
            main.Add(new Entry(50940, TypeFloat, (uint)ToneCurve.Points.Length, curve)); // ProfileToneCurve
        }
        if (originalFileName is not null)
            main.Add(Ascii(50827, originalFileName));               // OriginalRawFileName

        void WriteDirectory(List<Entry> entries, out uint offset)
        {
            if ((position & 1) != 0) { stream.WriteByte(0); position++; }
            byte[] block = BuildDirectory(entries, position, out offset);
            stream.Write(block);
            position += block.Length;
        }

        if (properties is not null)
        {
            var (shot, exif) = BuildShotData(properties);
            main.AddRange(shot);
            if (exif.Count > 0)
            {
                WriteDirectory(exif, out uint exifOffset);
                main.Add(Long(34665, exifOffset));                  // Exif IFD
            }
        }

        if (thumbnail is null)
        {
            main.AddRange(raw);
        }
        else
        {
            var subDirectories = new List<uint>();
            WriteDirectory(raw, out uint rawOffset);
            subDirectories.Add(rawOffset);

            if (previewJpeg is not null)
            {
                var (width, height, horizontal, vertical) = JpegFrame(previewJpeg);
                var preview = new List<Entry>
                {
                    Long(254, 1),                                   // NewSubFileType: preview
                    Long(256, (uint)width),
                    Long(257, (uint)height),
                    Short(258, 8, 8, 8),
                    Short(259, 7),                                  // Compression: JPEG
                    Short(262, 6),                                  // PhotometricInterpretation: YCbCr
                    Long(273, previewOffset),
                    Short(277, 3),
                    Long(278, (uint)height),
                    Long(279, (uint)previewJpeg.Length),
                    Short(284, 1),
                    Rational(529, 1000, 0.299, 0.587, 0.114),       // YCbCrCoefficients
                    Short(530, (ushort)horizontal, (ushort)vertical), // YCbCrSubSampling
                    Short(531, 1),                                  // YCbCrPositioning: centred
                    Rational(532, 1, 0, 255, 128, 255, 128, 255),   // ReferenceBlackWhite
                    Long(50970, 1),                                 // PreviewColorSpace: sRGB
                };
                WriteDirectory(preview, out uint previewDirectory);
                subDirectories.Add(previewDirectory);
            }

            main.Add(Long(254, 1));                                 // NewSubFileType: preview
            main.Add(Long(256, (uint)thumbnail.Width));
            main.Add(Long(257, (uint)thumbnail.Height));
            main.Add(Short(258, 8, 8, 8));
            main.Add(Short(259, 1));                                // Compression: none
            main.Add(Short(262, 2));                                // PhotometricInterpretation: RGB
            main.Add(Long(273, thumbnailOffset));
            main.Add(Short(277, 3));
            main.Add(Long(278, (uint)thumbnail.Height));
            main.Add(Long(279, (uint)thumbnail.Data.Length));
            main.Add(Short(284, 1));
            main.Add(Long(330, subDirectories.ToArray()));          // SubIFDs
            main.Add(Long(50970, 1));                               // PreviewColorSpace: sRGB
        }

        WriteDirectory(main, out uint mainOffset);

        Span<byte> header = stackalloc byte[8];
        header[0] = (byte)'I'; header[1] = (byte)'I';
        BinaryPrimitives.WriteUInt16LittleEndian(header[2..], 42);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], mainOffset);
        stream.Position = 0;
        stream.Write(header);
    }

    /// <summary>
    /// Serialises one directory for the given file position: first the values
    /// that are longer than four bytes, then the directory itself.
    /// </summary>
    private static byte[] BuildDirectory(List<Entry> entries, long start, out uint directoryOffset)
    {
        entries.Sort((x, y) => x.Tag.CompareTo(y.Tag));

        using var block = new MemoryStream();
        var valueOffsets = new Dictionary<Entry, uint>(ReferenceEqualityComparer.Instance);
        foreach (var e in entries.Where(e => e.Value.Length > 4))
        {
            if (((start + block.Length) & 1) != 0) block.WriteByte(0);
            valueOffsets[e] = checked((uint)(start + block.Length));
            block.Write(e.Value);
        }
        if (((start + block.Length) & 1) != 0) block.WriteByte(0);
        directoryOffset = checked((uint)(start + block.Length));

        var ifd = new byte[2 + 12 * entries.Count + 4];
        BinaryPrimitives.WriteUInt16LittleEndian(ifd, (ushort)entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var slot = ifd.AsSpan(2 + 12 * i, 12);
            BinaryPrimitives.WriteUInt16LittleEndian(slot, e.Tag);
            BinaryPrimitives.WriteUInt16LittleEndian(slot[2..], e.Type);
            BinaryPrimitives.WriteUInt32LittleEndian(slot[4..], e.Count);
            if (e.Value.Length > 4) BinaryPrimitives.WriteUInt32LittleEndian(slot[8..], valueOffsets[e]);
            else e.Value.CopyTo(slot[8..]);
        }
        block.Write(ifd);
        return block.ToArray();
    }

    // Deflate as in TIFF: a zlib stream per strip, optionally over the
    // differences between horizontal neighbours of the same layer.
    private static byte[] Deflate(RawImage image, int firstRow, int rows)
    {
        int stride = image.Columns * 3;
        ushort[] values = image.Data.AsSpan(firstRow * stride, rows * stride).ToArray();
        if (DeflatePredictor)
            for (int r = 0; r < rows; r++)
                for (int i = (r + 1) * stride - 1; i >= r * stride + 3; i--)
                    values[i] -= values[i - 3];

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, DeflateLevel, leaveOpen: true))
            zlib.Write(MemoryMarshal.AsBytes(values.AsSpan()));
        return compressed.ToArray();
    }

    // Size and colour subsampling of a JPEG image, from its frame header.
    private static (int Width, int Height, int Horizontal, int Vertical) JpegFrame(byte[] jpeg)
    {
        int p = 2;
        while (p + 4 < jpeg.Length && jpeg[p] == 0xff)
        {
            byte marker = jpeg[p + 1];
            int length = BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(p + 2));
            if (marker is 0xc0 or 0xc1 or 0xc2)
                return (BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(p + 7)),
                        BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(p + 5)),
                        jpeg[p + 11] >> 4, jpeg[p + 11] & 15);
            p += 2 + length;
        }
        throw new InvalidDataException("JPEG frame header not found.");
    }

    private static double[] Invert(double[] v) => [1 / v[0], 1 / v[1], 1 / v[2]];

    // X3F stores the clockwise rotation needed for display in degrees.
    private static ushort Orientation(uint rotation) => rotation switch
    {
        90 => 6,
        180 => 3,
        270 => 8,
        _ => 1,
    };

    private static Entry Short(ushort tag, params ushort[] values)
    {
        var bytes = new byte[2 * values.Length];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2 * i), values[i]);
        return new Entry(tag, TypeShort, (uint)values.Length, bytes);
    }

    private static Entry Long(ushort tag, params uint[] values)
    {
        var bytes = new byte[4 * values.Length];
        for (int i = 0; i < values.Length; i++)
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 * i), values[i]);
        return new Entry(tag, TypeLong, (uint)values.Length, bytes);
    }

    private static Entry Ascii(ushort tag, string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text + "\0");
        return new Entry(tag, TypeAscii, (uint)bytes.Length, bytes);
    }

    private static Entry Rational(ushort tag, uint denominator, params double[] values)
    {
        var bytes = new byte[8 * values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 * i), (uint)Math.Round(values[i] * denominator));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8 * i + 4), denominator);
        }
        return new Entry(tag, TypeRational, (uint)values.Length, bytes);
    }

    private static Entry SRational(ushort tag, params double[] values)
    {
        const int Denominator = 1000000;
        var bytes = new byte[8 * values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 * i), (int)Math.Round(values[i] * Denominator));
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8 * i + 4), Denominator);
        }
        return new Entry(tag, TypeSRational, (uint)values.Length, bytes);
    }
}
