using System.Buffers.Binary;

namespace MerrillConverter.Core.Tests.Files;

/// <summary>
/// Derives the defective files of section 5.5 of the test concept from a test
/// file, in a temporary folder of its own that is deleted on disposal. The
/// test files themselves are only read.
/// </summary>
internal sealed class DefectiveFiles : IDisposable
{
    private const uint MerrillRawFormat = 0x0001001e;
    private const uint TrueRawFormat = 0x0003001e;

    public DefectiveFiles()
    {
        Folder = Path.Combine(Path.GetTempPath(), "MerrillConverter.Tests", Guid.NewGuid().ToString("N"));
        if (TestFiles.TestDataFolder is { } testData &&
            Folder.StartsWith(Path.GetFullPath(testData), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The defective files must not lie in the folder of the test data.");
        Directory.CreateDirectory(Folder);
    }

    /// <summary>The temporary folder of the derived files.</summary>
    public string Folder { get; }

    /// <summary>A copy that is cut off after <paramref name="length"/> bytes.</summary>
    public string CutOff(string source, long length)
    {
        string target = Target(source, $"cut-{length}");
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
        var buffer = new byte[1 << 20];
        for (long left = length; left > 0;)
        {
            int read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (read == 0) break;
            output.Write(buffer, 0, read);
            left -= read;
        }
        return target;
    }

    /// <summary>A copy whose file header holds another format version.</summary>
    public string WithFormatVersion(string source, int major, int minor) =>
        Patch(source, $"version-{major}.{minor}", (file, _) => WriteU32(file, 4, (uint)(major << 16 | minor)));

    /// <summary>A copy whose camera data have another type (the identifier of their form).</summary>
    public string WithCameraDataType(string source, uint type) =>
        Patch(source, $"camf-type-{type}", (file, sections) =>
            WriteU32(file, sections.First(s => s.Type == "CAMF").Offset + 8, type));

    /// <summary>A copy whose raw image is marked with another type and format.</summary>
    public string WithRawImageFormat(string source, uint typeAndFormat) =>
        Patch(source, $"raw-format-{typeAndFormat:x8}", (file, _) =>
        {
            long raw = RawImageSection(file).Offset;
            WriteU32(file, raw + 8, typeAndFormat >> 16);
            WriteU32(file, raw + 12, typeAndFormat & 0xffff);
        });

    /// <summary>A copy in which 4096 bytes in the middle of the compressed raw image are replaced by other bytes.</summary>
    public string WithDamagedRawImage(string source) =>
        Patch(source, "raw-damaged", (file, _) =>
        {
            var (offset, size, _) = RawImageSection(file);
            var damage = new byte[4096];
            new Random(5).NextBytes(damage);
            file.Position = offset + size / 2;
            file.Write(damage);
        });

    public void Dispose()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, recursive: true);

        // The common parent folder goes when no other instance uses it.
        string parent = Path.GetDirectoryName(Folder)!;
        try
        {
            if (!Directory.EnumerateFileSystemEntries(parent).Any()) Directory.Delete(parent);
        }
        catch (IOException)
        {
            // Another instance has just created its folder in it.
        }
    }

    private string Target(string source, string suffix) =>
        Path.Combine(Folder, $"{Path.GetFileNameWithoutExtension(source)}-{suffix}{Path.GetExtension(source)}");

    /// <summary>Copies the file and changes the copy.</summary>
    private string Patch(string source, string suffix, Action<FileStream, IReadOnlyList<Section>> change)
    {
        string target = Target(source, suffix);
        File.Copy(source, target);
        File.SetAttributes(target, FileAttributes.Normal);
        using var file = new FileStream(target, FileMode.Open, FileAccess.ReadWrite);
        change(file, Sections(file));
        return target;
    }

    private readonly record struct Section(long Offset, long Size, string Type);

    /// <summary>The directory of the sections: its position in the last 4 bytes, 12 bytes of header, 12 bytes per entry.</summary>
    private static List<Section> Sections(FileStream file)
    {
        long directory = ReadU32(file, file.Length - 4);
        long count = ReadU32(file, directory + 8);
        var sections = new List<Section>();
        var type = new byte[4];
        for (long i = 0; i < count; i++)
        {
            long entry = directory + 12 + 12 * i;
            file.Position = entry + 8;
            file.ReadExactly(type);
            sections.Add(new Section(ReadU32(file, entry), ReadU32(file, entry + 4), System.Text.Encoding.ASCII.GetString(type)));
        }
        return sections;
    }

    private static Section RawImageSection(FileStream file) =>
        Sections(file).First(s => s.Type is "IMAG" or "IMA2" &&
            (ReadU32(file, s.Offset + 8) << 16) + ReadU32(file, s.Offset + 12) is MerrillRawFormat or TrueRawFormat);

    private static uint ReadU32(FileStream file, long position)
    {
        Span<byte> bytes = stackalloc byte[4];
        file.Position = position;
        file.ReadExactly(bytes);
        return BinaryPrimitives.ReadUInt32LittleEndian(bytes);
    }

    private static void WriteU32(FileStream file, long position, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        file.Position = position;
        file.Write(bytes);
    }
}
