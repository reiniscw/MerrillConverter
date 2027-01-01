// Preview extractor (WP-2.12, section 4 of the test concept): takes the image
// that the Adobe DNG Converter rendered out of its DNG, and the camera image
// out of an X3F file, for the visual comparison.
//
// Usage: MerrillConverter.PreviewExtractor <output folder> <file>...
//
//   <name>.dng  ->  <name>.adobe.jpg   the largest JPEG preview image of the DNG
//                                      (the one that the Adobe DNG Converter
//                                      renders with -p2 is the full size)
//   <name>.x3f  ->  <name>.camera.jpg  the JPEG image that the camera stored in
//                                      the X3F file
//
// Exit code: 0 when an image was taken out of every file, 1 otherwise, 2 for
// wrong arguments. The DNG part is taken over from Prototype/Tools/DngPreview.cs.

using System.Buffers.Binary;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: MerrillConverter.PreviewExtractor <output folder> <dng or x3f file>...");
    return 2;
}

string outputFolder = args[0];
Directory.CreateDirectory(outputFolder);

int missing = 0;
foreach (string path in args.Skip(1))
{
    bool isDng = Path.GetExtension(path).Equals(".dng", StringComparison.OrdinalIgnoreCase);
    byte[]? image;
    try
    {
        byte[] file = File.ReadAllBytes(path);
        image = isDng ? DngPreview(file) : X3fCameraImage(file);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or IndexOutOfRangeException)
    {
        Console.WriteLine($"{path}: cannot be read ({exception.Message})");
        missing++;
        continue;
    }

    if (image is null)
    {
        Console.WriteLine($"{path}: no {(isDng ? "JPEG preview image" : "camera image")} found");
        missing++;
        continue;
    }
    string target = Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(path) + (isDng ? ".adobe.jpg" : ".camera.jpg"));
    File.WriteAllBytes(target, image);
    Console.WriteLine($"{path} -> {target} ({image.Length} bytes)");
}
return missing == 0 ? 0 : 1;

// The JPEG preview image (compression 7, not a raw image) with the largest
// width among the first image directory and its sub-directories; stored in a
// single strip.
static byte[]? DngPreview(byte[] d)
{
    bool le = d[0] == 'I';
    ushort U16(long o) => le ? BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan((int)o)) : BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan((int)o));
    uint U32(long o) => le ? BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan((int)o)) : BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan((int)o));
    int[] typeSize = [0, 1, 1, 2, 4, 8, 1, 1, 2, 4, 8, 4, 8, 4];

    Dictionary<ushort, (ushort Type, uint Count, long Offset)> ReadIfd(long offset)
    {
        var tags = new Dictionary<ushort, (ushort, uint, long)>();
        int n = U16(offset);
        for (int i = 0; i < n; i++)
        {
            long e = offset + 2 + i * 12;
            ushort tag = U16(e), type = U16(e + 2);
            uint count = U32(e + 4);
            long size = (long)(type < typeSize.Length ? typeSize[type] : 1) * count;
            tags[tag] = (type, count, size <= 4 ? e + 8 : U32(e + 8));
        }
        return tags;
    }

    uint[] Values(Dictionary<ushort, (ushort Type, uint Count, long Offset)> ifd, ushort tag)
    {
        if (!ifd.TryGetValue(tag, out var t)) return [];
        var v = new uint[t.Count];
        for (int i = 0; i < v.Length; i++)
            v[i] = t.Type switch { 3 => U16(t.Offset + i * 2), 4 or 13 => U32(t.Offset + i * 4), _ => d[t.Offset + i] };
        return v;
    }

    var first = ReadIfd(U32(4));
    var directories = new List<Dictionary<ushort, (ushort Type, uint Count, long Offset)>> { first };
    foreach (uint offset in Values(first, 330)) directories.Add(ReadIfd(offset));

    byte[]? best = null;
    uint bestWidth = 0;
    foreach (var tags in directories)
    {
        uint V(ushort tag) => Values(tags, tag) is { Length: > 0 } v ? v[0] : 0;
        uint width = V(256), compression = V(259), photometric = V(262);
        // 34892 LinearRaw and 32803 CFA are raw images, not previews.
        if (compression == 7 && photometric != 34892 && photometric != 32803 && width > bestWidth && tags.ContainsKey(273))
        {
            uint[] offsets = Values(tags, 273), counts = Values(tags, 279);
            if (offsets.Length == 1)
            {
                best = d.AsSpan((int)offsets[0], (int)counts[0]).ToArray();
                bestWidth = width;
            }
        }
    }
    return best;
}

// The camera image: the image section (IMAG or IMA2) of type 2 and format
// 0x12 (JPEG), without its header of 28 bytes. The directory of the sections
// lies at the position in the last 4 bytes of the file: "SECd", version,
// count, then 12 bytes per entry (position, length, type).
static byte[]? X3fCameraImage(byte[] d)
{
    const uint CameraJpeg = 0x00020012;
    const int SectionHeaderLength = 28;
    uint U32(long o) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan((int)o));

    if (d.Length < 8 || d[0] != 'F' || d[1] != 'O' || d[2] != 'V' || d[3] != 'b') return null;
    long directory = U32(d.Length - 4);
    if (U32(directory) != 0x64434553) return null; // "SECd"
    uint count = U32(directory + 8);
    for (long i = 0; i < count; i++)
    {
        long entry = directory + 12 + 12 * i;
        long offset = U32(entry), length = U32(entry + 4);
        string type = System.Text.Encoding.ASCII.GetString(d, (int)entry + 8, 4);
        if (type is not ("IMAG" or "IMA2") || length <= SectionHeaderLength) continue;
        if ((U32(offset + 8) << 16) + U32(offset + 12) == CameraJpeg)
            return d.AsSpan((int)offset + SectionHeaderLength, (int)length - SectionHeaderLength).ToArray();
    }
    return null;
}
