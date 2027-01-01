// Check tool: lists the image directories of a DNG and saves the largest
// embedded JPEG preview as "<name>.adobe.jpg" next to the given output folder.
// Usage: dotnet run DngPreview.cs -- <output folder> <dng>...

using System.Buffers.Binary;

string outputFolder = args[0];
Directory.CreateDirectory(outputFolder);

foreach (string path in args.Skip(1))
{
    byte[] d = File.ReadAllBytes(path);
    bool le = d[0] == 'I';
    ushort U16(long o) => le ? BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan((int)o)) : BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan((int)o));
    uint U32(long o) => le ? BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan((int)o)) : BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan((int)o));

    int[] typeSize = [0, 1, 1, 2, 4, 8, 1, 1, 2, 4, 8, 4, 8, 4];

    Dictionary<ushort, (ushort Type, uint Count, long Offset)> ReadIfd(long offset, out long next)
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
        next = U32(offset + 2 + n * 12);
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

    var ifds = new List<(string Name, Dictionary<ushort, (ushort Type, uint Count, long Offset)> Tags)>();
    var ifd0 = ReadIfd(U32(4), out _);
    ifds.Add(("IFD0", ifd0));
    int sub = 0;
    foreach (uint o in Values(ifd0, 330)) ifds.Add(($"SubIFD{sub++}", ReadIfd(o, out _)));

    Console.WriteLine($"{Path.GetFileName(path)}: {d.Length} bytes");
    byte[]? best = null;
    uint bestWidth = 0;
    foreach (var (name, tags) in ifds)
    {
        uint V(ushort tag) => Values(tags, tag) is { Length: > 0 } v ? v[0] : 0;
        uint width = V(256), height = V(257), compression = V(259), photometric = V(262), subfile = V(254);
        Console.WriteLine($"  {name}: subfile {subfile}, {width}x{height}, compression {compression}, photometric {photometric}, " +
                          $"samples {V(277)}, bits {string.Join(",", Values(tags, 258))}" +
                          (tags.ContainsKey(51009) ? $", OpcodeList2 {tags[51009].Count} bytes" : "") +
                          (tags.ContainsKey(51022) ? $", OpcodeList3 {tags[51022].Count} bytes" : "") +
                          (tags.ContainsKey(324) ? $", tiles {V(322)}x{V(323)}" : ""));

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

    if (TagText(ifd0, 50706) is { } version) Console.WriteLine($"  DNGVersion {version}");
    if (best is not null)
    {
        string target = Path.Combine(outputFolder, Path.GetFileNameWithoutExtension(path) + ".adobe.jpg");
        File.WriteAllBytes(target, best);
        Console.WriteLine($"  preview {bestWidth} px wide -> {target}");
    }
    else Console.WriteLine("  no JPEG preview found");

    string? TagText(Dictionary<ushort, (ushort Type, uint Count, long Offset)> ifd, ushort tag) =>
        ifd.ContainsKey(tag) ? string.Join(".", Values(ifd, tag)) : null;
}
