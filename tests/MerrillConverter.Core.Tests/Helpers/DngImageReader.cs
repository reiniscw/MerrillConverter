using System.Buffers.Binary;

namespace MerrillConverter.Core.Tests.Helpers;

/// <summary>
/// Test helper: reads the layer values of the raw image of a DNG from its
/// image directory, uncompressed (<c>Compression</c> 1, as in the reference
/// DNGs) or compressed as lossless JPEG (<c>Compression</c> 7), and the pixels
/// of an uncompressed 8-bit image.
/// </summary>
internal static class DngImageReader
{
    /// <summary>
    /// The 16-bit samples of the image of <paramref name="directory"/> in pixel
    /// order, strip after strip; lossless JPEG strips are decoded with
    /// <see cref="LosslessJpegDecoder"/>.
    /// </summary>
    public static ushort[] ReadSamples16(TiffFile file, TiffDirectory directory)
    {
        int width = (int)directory[TiffTag.ImageWidth].Number;
        int height = (int)directory[TiffTag.ImageLength].Number;
        int components = (int)directory[TiffTag.SamplesPerPixel].Number;
        int rowsPerStrip = (int)directory[TiffTag.RowsPerStrip].Number;
        if (directory[TiffTag.BitsPerSample].Integers.Any(bits => bits != 16))
            throw new InvalidDataException("The image does not have 16 bits per sample.");

        var samples = new ushort[(long)width * height * components];
        int stride = width * components;
        byte[][] strips = directory.ReadStrips();
        int compression = (int)directory[TiffTag.Compression].Number;
        // The strips are independent; they are decoded in parallel, each into its own rows.
        Parallel.For(0, strips.Length, i =>
        {
            int rows = Math.Min(rowsPerStrip, height - i * rowsPerStrip);
            Span<ushort> target = samples.AsSpan(i * rowsPerStrip * stride, rows * stride);
            switch (compression)
            {
                case 1:
                    if (strips[i].Length != target.Length * 2)
                        throw new InvalidDataException($"Strip {i} has {strips[i].Length} bytes, {target.Length * 2} expected.");
                    for (int s = 0; s < target.Length; s++)
                        target[s] = file.IsLittleEndian
                            ? BinaryPrimitives.ReadUInt16LittleEndian(strips[i].AsSpan(2 * s))
                            : BinaryPrimitives.ReadUInt16BigEndian(strips[i].AsSpan(2 * s));
                    break;
                case 7:
                    LosslessJpegImage strip = LosslessJpegDecoder.Decode(strips[i]);
                    if ((strip.Width, strip.Height, strip.Components) != (width, rows, components))
                        throw new InvalidDataException($"Strip {i} is {strip.Width} x {strip.Height} x {strip.Components}, {width} x {rows} x {components} expected.");
                    strip.Samples.CopyTo(target);
                    break;
                default:
                    throw new InvalidDataException($"Compression {compression} is not supported.");
            }
        });
        return samples;
    }

    /// <summary>The bytes of an uncompressed image with 8 bits per sample in one or more strips, joined.</summary>
    public static byte[] ReadSamples8(TiffDirectory directory)
    {
        if (directory[TiffTag.Compression].Number != 1)
            throw new InvalidDataException("The image is compressed.");
        if (directory[TiffTag.BitsPerSample].Integers.Any(bits => bits != 8))
            throw new InvalidDataException("The image does not have 8 bits per sample.");
        return [.. directory.ReadStrips().SelectMany(strip => strip)];
    }
}
