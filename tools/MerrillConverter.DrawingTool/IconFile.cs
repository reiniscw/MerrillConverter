using System.Buffers.Binary;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MerrillConverter.DrawingTool;

/// <summary>
/// Writes and reads ICO files.
/// <para>
/// Frame encoding: the frames below 256 pixels are stored as uncompressed
/// 32-bit BGRA device-independent bitmaps (BMP frames with an AND mask), the
/// 256-pixel frame as a 32-bit RGBA PNG. This is the layout of the icons of
/// Windows itself: every reader of icons (user32, the shell, the Windows
/// Imaging Component, resource compilers) reads the BMP frames that the shell
/// uses for the small views, the taskbar and the window; the PNG keeps the
/// large frame small (a BMP frame of 256 pixels would hold 256 KiB), and PNG
/// frames of 256 pixels are read by Windows since Windows Vista.
/// </para>
/// </summary>
internal static class IconFile
{
    /// <summary>The frame sizes of the icon file (SRS-ART-007).</summary>
    public static readonly int[] Sizes = [16, 24, 32, 48, 256];

    /// <summary>Frames of this size and larger are stored as PNG.</summary>
    public const int PngFrameSize = 256;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Writes the frames (square, 32-bit BGRA with straight alpha) into an ICO file.</summary>
    public static void Write(string path, IReadOnlyList<BitmapSource> frames)
    {
        var images = new List<byte[]>();
        foreach (BitmapSource frame in frames)
        {
            images.Add(frame.PixelWidth >= PngFrameSize ? Images.EncodePng(frame) : EncodeDib(frame));
        }

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            // ICONDIR: reserved, type 1 (icon), number of images.
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)frames.Count);

            int offset = 6 + (16 * frames.Count);
            for (int i = 0; i < frames.Count; i++)
            {
                int size = frames[i].PixelWidth;

                // ICONDIRENTRY: width and height (0 stands for 256), colour count, reserved,
                // planes, bits per pixel, size of the image data, offset of the image data.
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write((uint)images[i].Length);
                writer.Write((uint)offset);
                offset += images[i].Length;
            }

            foreach (byte[] image in images)
            {
                writer.Write(image);
            }
        }

        File.WriteAllBytes(path, stream.ToArray());
    }

    /// <summary>
    /// Encodes a frame as BITMAPINFOHEADER, the 32-bit BGRA colour bitmap
    /// (bottom-up) and the 1-bit AND mask (set where the pixel is fully
    /// transparent).
    /// </summary>
    private static byte[] EncodeDib(BitmapSource frame)
    {
        int width = frame.PixelWidth;
        int height = frame.PixelHeight;
        byte[] pixels = Images.GetBgraPixels(frame);
        int maskStride = (width + 31) / 32 * 4;
        int colourSize = width * height * 4;
        int maskSize = maskStride * height;
        var dib = new byte[40 + colourSize + maskSize];
        Span<byte> header = dib.AsSpan(0, 40);
        BinaryPrimitives.WriteInt32LittleEndian(header[0..], 40);            // biSize
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], width);         // biWidth
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], height * 2);    // biHeight: colour bitmap and mask
        BinaryPrimitives.WriteUInt16LittleEndian(header[12..], 1);           // biPlanes
        BinaryPrimitives.WriteUInt16LittleEndian(header[14..], 32);          // biBitCount
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 0);            // biCompression: BI_RGB
        BinaryPrimitives.WriteInt32LittleEndian(header[20..], colourSize + maskSize); // biSizeImage

        for (int y = 0; y < height; y++)
        {
            int sourceRow = (height - 1 - y) * width * 4;
            Array.Copy(pixels, sourceRow, dib, 40 + (y * width * 4), width * 4);
            for (int x = 0; x < width; x++)
            {
                if (pixels[sourceRow + (x * 4) + 3] == 0)
                {
                    dib[40 + colourSize + (y * maskStride) + (x / 8)] |= (byte)(0x80 >> (x % 8));
                }
            }
        }

        return dib;
    }

    /// <summary>One entry of the directory of an ICO file with its image data.</summary>
    public sealed record Entry(int Width, int Height, int Planes, int BitCount, byte[] Data)
    {
        public bool IsPng => Data.AsSpan().StartsWith(PngSignature);
    }

    /// <summary>Reads the directory of an ICO file and the image data of each entry.</summary>
    public static List<Entry> ReadEntries(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        ReadOnlySpan<byte> span = file;
        if (file.Length < 6 || BinaryPrimitives.ReadUInt16LittleEndian(span) != 0 || BinaryPrimitives.ReadUInt16LittleEndian(span[2..]) != 1)
        {
            throw new ToolException($"'{path}' is not an ICO file.");
        }

        int count = BinaryPrimitives.ReadUInt16LittleEndian(span[4..]);
        var entries = new List<Entry>();
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> entry = span.Slice(6 + (16 * i), 16);
            int width = entry[0] == 0 ? 256 : entry[0];
            int height = entry[1] == 0 ? 256 : entry[1];
            int planes = BinaryPrimitives.ReadUInt16LittleEndian(entry[4..]);
            int bitCount = BinaryPrimitives.ReadUInt16LittleEndian(entry[6..]);
            int length = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]));
            int offset = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]));
            if (offset < 0 || length <= 0 || offset + length > file.Length)
            {
                throw new ToolException($"Entry {i + 1} of '{path}' points outside the file.");
            }

            entries.Add(new Entry(width, height, planes, bitCount, file.AsSpan(offset, length).ToArray()));
        }

        return entries;
    }

    /// <summary>Decodes all frames of an ICO file with the icon decoder of the Windows Imaging Component.</summary>
    public static List<BitmapSource> DecodeFrames(string path)
    {
        using var stream = new MemoryStream(File.ReadAllBytes(path));
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frames = new List<BitmapSource>();
        foreach (BitmapFrame frame in decoder.Frames)
        {
            var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
            converted.Freeze();
            frames.Add(converted);
        }

        return frames;
    }
}
