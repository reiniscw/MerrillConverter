using MerrillConverter.Core.Tests.Helpers;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// Checks of the file tests of a run that a DNG file is complete: the TIFF
/// structure can be read, it is a DNG, and every strip of every image lies
/// inside the file; on request the raw image is decoded as well.
/// </summary>
internal static class CompleteDng
{
    /// <summary>Throws <see cref="InvalidDataException"/> when the bytes are not a complete DNG.</summary>
    /// <param name="bytes">The content of the file.</param>
    /// <param name="decodeRawImage">Whether the lossless JPEG strips of the raw image are decoded as well.</param>
    public static void Check(byte[] bytes, bool decodeRawImage = false)
    {
        using TiffFile dng = TiffFile.Read(bytes);
        Check(dng, decodeRawImage);
    }

    /// <summary>Throws an exception when the file is not a complete DNG.</summary>
    /// <param name="path">The file.</param>
    /// <param name="decodeRawImage">Whether the lossless JPEG strips of the raw image are decoded as well.</param>
    public static void Check(string path, bool decodeRawImage = false)
    {
        using TiffFile dng = TiffFile.Open(path);
        Check(dng, decodeRawImage);
    }

    private static void Check(TiffFile dng, bool decodeRawImage)
    {
        TiffDirectory first = dng.Directories[0];
        if (!first.Contains(TiffTag.DngVersion))
            throw new InvalidDataException("The first image directory has no DNGVersion.");
        if (first.SubDirectories.Count == 0)
            throw new InvalidDataException("The file has no raw image.");

        foreach (TiffDirectory directory in dng.AllDirectories.Where(d => d.Contains(TiffTag.StripOffsets)))
        {
            directory.ReadStrips();
        }

        if (decodeRawImage)
        {
            TiffDirectory raw = first.SubDirectories[0];
            long expected = (long)raw[TiffTag.ImageWidth].Number * (long)raw[TiffTag.ImageLength].Number * 3;
            long decoded = DngImageReader.ReadSamples16(dng, raw).LongLength;
            if (decoded != expected)
                throw new InvalidDataException($"The raw image holds {decoded} values, {expected} expected.");
        }
    }
}
