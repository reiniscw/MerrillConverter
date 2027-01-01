using System.Buffers.Binary;
using System.Text;

namespace MerrillConverter.Core.Tests.Synthetic;

/// <summary>
/// Builds small X3F files in memory for the unit tests (section 5.1 of the
/// test concept): file header, property list, camera data of type 4, raw
/// image and a preview image, with the directory of the sections at the end.
/// </summary>
internal sealed class SyntheticX3f
{
    public const uint MerrillRawFormat = 0x0001001e;
    public const uint TrueRawFormat = 0x0003001e;
    public const uint JpegPreviewFormat = 0x00020012;

    public uint Version { get; set; } = 0x00030000;
    public uint Rotation { get; set; }
    public string WhiteBalance { get; set; } = "Auto";
    public string ColorMode { get; set; } = "Neutral";

    /// <summary>Entries of the property list; null for a file without one.</summary>
    public List<KeyValuePair<string, string>>? Properties { get; set; } = [new("CAMMODEL", "SIGMA DP2 Merrill")];

    /// <summary>False for a file without camera data.</summary>
    public bool HasCameraData { get; set; } = true;

    public uint CameraDataType { get; set; } = 4;

    /// <summary>Changes the decoded camera data before they are compressed, for example to damage them.</summary>
    public Func<byte[], byte[]>? ChangeCameraData { get; set; }

    public Dictionary<string, string> Texts { get; } = [];
    public Dictionary<string, List<KeyValuePair<string, string>>> PropertyLists { get; } = [];

    /// <summary>Matrices: element type of the file (0, 1, 2, 3, 5, 6), dimensions and values.</summary>
    public Dictionary<string, (uint Type, int[] Dimensions, double[] Values)> Matrices { get; } = [];

    /// <summary>Type and format of the raw image; null for a file without one.</summary>
    public uint? RawFormat { get; set; } = MerrillRawFormat;

    public int Width { get; set; } = 4;
    public int Height { get; set; } = 3;

    /// <summary>Layer values row by row, three per pixel; null for values computed from the position.</summary>
    public ushort[]? RawValues { get; set; }

    public bool HasPreview { get; set; } = true;

    /// <summary>Further sections with preview images after the small one: type and format, size and data.</summary>
    public List<(uint TypeAndFormat, int Width, int Height, byte[] Data)> FurtherPreviews { get; } = [];

    /// <summary>The layer values that the raw image holds.</summary>
    public ushort[] LayerValues()
    {
        if (RawValues is { } values) return values;
        var result = new ushort[Width * Height * 3];
        for (int i = 0; i < result.Length; i++) result[i] = (ushort)(1000 + 37 * i % 3000);
        return result;
    }

    public byte[] Build()
    {
        var file = new List<byte>();
        var sections = new List<(int Offset, int Size, string Type)>();

        file.AddRange(Header());
        void Add(byte[] section, string type)
        {
            while (file.Count % 4 != 0) file.Add(0);
            sections.Add((file.Count, section.Length, type));
            file.AddRange(section);
        }

        if (Properties is not null) Add(PropertySection(Properties), "PROP");
        if (HasPreview) Add(ImageSection(JpegPreviewFormat, 2, 2, [0xff, 0xd8, 0xff, 0xd9]), "IMA2");
        foreach (var (typeAndFormat, width, height, data) in FurtherPreviews) Add(ImageSection(typeAndFormat, width, height, data), "IMA2");
        if (HasCameraData) Add(CameraDataSection(), "CAMF");
        if (RawFormat is { } format) Add(ImageSection(format, Width, Height, RawImageData()), "IMA2");

        while (file.Count % 4 != 0) file.Add(0);
        int directory = file.Count;
        var bytes = new Writer();
        bytes.Ascii("SECd");
        bytes.U32(0x00020000);
        bytes.U32((uint)sections.Count);
        foreach (var (offset, size, type) in sections)
        {
            bytes.U32((uint)offset);
            bytes.U32((uint)size);
            bytes.Ascii(type);
        }
        bytes.U32((uint)directory);
        file.AddRange(bytes.ToArray());
        return [.. file];
    }

    private byte[] Header()
    {
        var header = new Writer();
        header.Ascii("FOVb");
        header.U32(Version);
        header.Zeros(16 + 4); // unique identifier, mark bits
        header.U32((uint)Width);
        header.U32((uint)Height);
        header.U32(Rotation);
        header.Text(WhiteBalance, 32);
        header.Text(ColorMode, 32);
        return header.ToArray();
    }

    private static byte[] PropertySection(List<KeyValuePair<string, string>> entries)
    {
        var characters = new StringBuilder();
        var positions = new List<(int Name, int Value)>();
        foreach (var (name, value) in entries)
        {
            int namePosition = characters.Length;
            characters.Append(name).Append('\0');
            int valuePosition = characters.Length;
            characters.Append(value).Append('\0');
            positions.Add((namePosition, valuePosition));
        }

        var section = new Writer();
        section.Ascii("SECp");
        section.U32(0x00020000);
        section.U32((uint)entries.Count);
        section.U32(0); // UTF-16
        section.U32(0);
        section.U32((uint)characters.Length);
        foreach (var (name, value) in positions)
        {
            section.U32((uint)name);
            section.U32((uint)value);
        }
        section.Bytes(Encoding.Unicode.GetBytes(characters.ToString()));
        return section.ToArray();
    }

    private static byte[] ImageSection(uint typeAndFormat, int width, int height, byte[] data)
    {
        var section = new Writer();
        section.Ascii("SECi");
        section.U32(0x00020000);
        section.U32(typeAndFormat >> 16);
        section.U32(typeAndFormat & 0xffff);
        section.U32((uint)width);
        section.U32((uint)height);
        section.U32(0);
        section.Bytes(data);
        return section.ToArray();
    }

    /// <summary>The compressed layers of the raw image, behind the header of the section.</summary>
    private byte[] RawImageData()
    {
        ushort[] values = LayerValues();
        int[] seeds = [512, 600, 700];
        var layers = new byte[3][];
        for (int layer = 0; layer < 3; layer++)
        {
            var plane = new int[Width * Height];
            for (int i = 0; i < plane.Length; i++) plane[i] = values[3 * i + layer];
            layers[layer] = TrueEncoder.Encode(plane, Width, seeds[layer], 16);
        }

        var data = new Writer();
        foreach (int seed in seeds) data.U16((ushort)seed);
        data.U16(0);
        data.Bytes(TrueEncoder.Table(16));
        foreach (var layer in layers) data.U32((uint)layer.Length);
        foreach (var layer in layers)
        {
            data.Bytes(layer);
            data.Zeros((16 - layer.Length % 16) % 16);
        }
        return data.ToArray();
    }

    private byte[] CameraDataSection()
    {
        byte[] decoded = CameraDataEntries();
        if (ChangeCameraData is { } change) decoded = change(decoded);

        // Two values of 12 bits for every three bytes.
        var values = new List<int>();
        for (int i = 0; i < decoded.Length; i += 3)
        {
            int b0 = decoded[i];
            int b1 = i + 1 < decoded.Length ? decoded[i + 1] : 0;
            int b2 = i + 2 < decoded.Length ? decoded[i + 2] : 0;
            values.Add(b0 << 4 | b1 >> 4);
            values.Add((b1 & 0x0f) << 8 | b2);
        }
        const int BlockWidth = 16;
        while (values.Count % BlockWidth != 0) values.Add(0);

        const int Seed = 2048;
        var section = new Writer();
        section.Ascii("SECc");
        section.U32(0x00020000);
        section.U32(CameraDataType);
        section.U32((uint)decoded.Length);
        section.U32(Seed);
        section.U32(BlockWidth);
        section.U32((uint)(values.Count / BlockWidth));
        byte[] table = TrueEncoder.Table(12);
        section.Bytes(table);
        section.Zeros(32 - table.Length);
        section.Bytes(TrueEncoder.Encode(values, BlockWidth, Seed, 12));
        return section.ToArray();
    }

    /// <summary>The decoded camera data: one entry per text, property list and matrix.</summary>
    private byte[] CameraDataEntries()
    {
        var all = new Writer();
        foreach (var (name, text) in Texts)
        {
            var value = new Writer();
            byte[] bytes = Encoding.ASCII.GetBytes(text + "\0");
            value.U32((uint)bytes.Length);
            value.Bytes(bytes);
            all.Bytes(Entry("CMbT", name, value.ToArray(), _ => { }));
        }
        foreach (var (name, list) in PropertyLists)
        {
            all.Bytes(Entry("CMbP", name, [], (entry) =>
            {
                // Count, position of the texts, pairs of positions, texts.
                int valueStart = entry.Length;
                int textsStart = valueStart + 8 + 8 * list.Count;
                var texts = new Writer();
                entry.U32((uint)list.Count);
                entry.U32((uint)textsStart);
                foreach (var (key, text) in list)
                {
                    entry.U32((uint)texts.Length);
                    texts.Bytes(Encoding.ASCII.GetBytes(key + "\0"));
                    entry.U32((uint)texts.Length);
                    texts.Bytes(Encoding.ASCII.GetBytes(text + "\0"));
                }
                entry.Bytes(texts.ToArray());
            }));
        }
        foreach (var (name, (type, dimensions, values)) in Matrices)
        {
            all.Bytes(Entry("CMbM", name, [], (entry) =>
            {
                int dataStart = entry.Length + 12 + 12 * dimensions.Length;
                entry.U32(type);
                entry.U32((uint)dimensions.Length);
                entry.U32((uint)dataStart);
                for (int i = 0; i < dimensions.Length; i++)
                {
                    entry.U32((uint)dimensions[i]);
                    entry.U32(0);
                    entry.U32((uint)i);
                }
                foreach (double v in values)
                {
                    switch (type)
                    {
                        case 0: entry.U16((ushort)(short)v); break;
                        case 1 or 2: entry.U32((uint)(long)v); break;
                        case 3: entry.F32((float)v); break;
                        case 5: entry.Bytes([(byte)v]); break;
                        case 6: entry.U16((ushort)v); break;
                        default: entry.U32((uint)(long)v); break; // an element type the reader does not know
                    }
                }
            }));
        }
        return all.ToArray();
    }

    /// <summary>
    /// One entry: identifier, version, length, position of the name and of
    /// the value from the start of the entry, the name, then the value.
    /// </summary>
    private static byte[] Entry(string id, string name, byte[] value, Action<Writer> writeValue)
    {
        var entry = new Writer();
        entry.Ascii(id);
        entry.U32(0x00020000);
        entry.U32(0); // length, set below
        entry.U32(20);
        entry.U32(0); // position of the value, set below
        entry.Bytes(Encoding.ASCII.GetBytes(name + "\0"));
        entry.Zeros((4 - entry.Length % 4) % 4);
        int valueStart = entry.Length;
        entry.Bytes(value);
        writeValue(entry);
        entry.Zeros((4 - entry.Length % 4) % 4);

        byte[] bytes = entry.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), (uint)bytes.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16), (uint)valueStart);
        return bytes;
    }

    /// <summary>Collects bytes in little-endian order.</summary>
    private sealed class Writer
    {
        private readonly List<byte> _bytes = [];

        public int Length => _bytes.Count;

        public void Bytes(byte[] bytes) => _bytes.AddRange(bytes);

        public void Zeros(int count) => _bytes.AddRange(new byte[count]);

        public void Ascii(string text) => _bytes.AddRange(Encoding.ASCII.GetBytes(text));

        public void Text(string text, int length)
        {
            var field = new byte[length];
            Encoding.ASCII.GetBytes(text).AsSpan().CopyTo(field);
            _bytes.AddRange(field);
        }

        public void U16(ushort value)
        {
            var bytes = new byte[2];
            BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
            _bytes.AddRange(bytes);
        }

        public void U32(uint value)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            _bytes.AddRange(bytes);
        }

        public void F32(float value)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteSingleLittleEndian(bytes, value);
            _bytes.AddRange(bytes);
        }

        public byte[] ToArray() => [.. _bytes];
    }
}
