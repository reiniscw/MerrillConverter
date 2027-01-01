using MerrillConverter.Core.Tests.Synthetic;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.X3f;

/// <summary>Camera data: decoding and access by name (WP-1.3).</summary>
public class CameraDataTests
{
    private static CameraData WhiteBalanceData(bool withDaylight)
    {
        var entries = new List<KeyValuePair<string, string>> { new("Sunlight", "WB_Sunlight"), new("Overcast", "WB_Overcast") };
        if (withDaylight) entries.Add(new("Daylight", "WB_Daylight"));
        return new CameraData
        {
            PropertyLists = new Dictionary<string, PropertyList> { ["WhiteBalanceGains"] = new(entries) },
            Matrices = new Dictionary<string, CameraDataMatrix>
            {
                ["WB_Sunlight"] = CameraDataMatrix.FromFloats([3], [1.1, 1.2, 1.3]),
                ["WB_Overcast"] = CameraDataMatrix.FromFloats([3], [2.1, 2.2, 2.3]),
                ["WB_Daylight"] = CameraDataMatrix.FromFloats([3], [3.1, 3.2, 3.3]),
            },
        };
    }

    [Fact]
    public void TC_U_30_ShotWithDaylight_UsesTheEntryForSunlightOnlyWhenDaylightIsMissing()
    {
        var withoutDaylight = WhiteBalanceData(withDaylight: false);
        Assert.Equal([1.1, 1.2, 1.3], withoutDaylight.GetFloatsForWhiteBalance("WhiteBalanceGains", "Daylight", 3));
        Assert.Same(withoutDaylight.Matrices["WB_Sunlight"], withoutDaylight.GetMatrixForWhiteBalance("WhiteBalanceGains", "Daylight"));

        var withDaylight = WhiteBalanceData(withDaylight: true);
        Assert.Equal([3.1, 3.2, 3.3], withDaylight.GetFloatsForWhiteBalance("WhiteBalanceGains", "Daylight", 3));

        // Other settings are looked up as they are.
        Assert.Equal([2.1, 2.2, 2.3], withoutDaylight.GetFloatsForWhiteBalance("WhiteBalanceGains", "Overcast", 3));
        Assert.Equal([1.1, 1.2, 1.3], withDaylight.GetFloatsForWhiteBalance("WhiteBalanceGains", "Sunlight", 3));
        Assert.Null(withoutDaylight.GetFloatsForWhiteBalance("WhiteBalanceGains", "Incandescent", 3));
    }

    [Fact]
    public void GetForWhiteBalance_MissingListEntryOrMatrix_GivesNull()
    {
        var data = new CameraData
        {
            PropertyLists = new Dictionary<string, PropertyList>
            {
                ["List"] = new([new("Auto", "Missing"), new("Shade", ""), new("Sunlight", "Matrix")]),
            },
            Matrices = new Dictionary<string, CameraDataMatrix> { ["Matrix"] = CameraDataMatrix.FromIntegers([3], [1, 2, 3]) },
        };

        Assert.Null(data.GetMatrixForWhiteBalance("Other", "Sunlight"));
        Assert.Null(data.GetMatrixForWhiteBalance("List", "Auto"));
        Assert.Null(data.GetMatrixForWhiteBalance("List", "Shade"));
        Assert.NotNull(data.GetMatrixForWhiteBalance("List", "Sunlight"));
        // Whole numbers and a wrong count are not taken as floating-point values.
        Assert.Null(data.GetFloatsForWhiteBalance("List", "Sunlight", 3));
    }

    [Fact]
    public void GetNumbers_CheckTypeAndCount()
    {
        var data = new CameraData
        {
            Matrices = new Dictionary<string, CameraDataMatrix>
            {
                ["Floats"] = CameraDataMatrix.FromFloats([2, 2], [1, 2, 3, 4]),
                ["Integers"] = CameraDataMatrix.FromIntegers([4], [5, 6, 7, 8]),
                ["Float"] = CameraDataMatrix.FromFloats([], [2.5]),
                ["Integer"] = CameraDataMatrix.FromIntegers([1], [14]),
            },
        };

        Assert.Equal([1.0, 2, 3, 4], data.GetFloats("Floats", 4));
        Assert.Null(data.GetFloats("Floats", 3));
        Assert.Null(data.GetFloats("Integers", 4));
        Assert.Equal([5L, 6, 7, 8], data.GetIntegers("Integers", 4));
        Assert.Null(data.GetIntegers("Floats", 4));
        Assert.Null(data.GetIntegers("Missing", 4));
        Assert.Equal(2.5, data.GetFloat("Float"));
        Assert.Equal(14, data.GetInteger("Integer"));
        Assert.Null(data.GetFloat("Integer"));
        Assert.Null(data.GetInteger("Floats"));
    }

    [Fact]
    public void Matrix_DimensionsThatDoNotFitTheValues_AreRejected()
    {
        Assert.Throws<ArgumentException>(() => CameraDataMatrix.FromFloats([2, 2], [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => CameraDataMatrix.FromIntegers([2], [1, 2, 3]));
    }

    [Fact]
    public void Read_CameraData_TextsPropertyListsAndMatricesOfEveryElementType()
    {
        var synthetic = new SyntheticX3f();
        synthetic.Texts["CameraName"] = "Test camera";
        synthetic.Texts["Empty"] = "";
        synthetic.PropertyLists["WhiteBalanceGains"] = [new("Auto", "WB_Auto"), new("Sunlight", "WB_Sunlight")];
        synthetic.PropertyLists["IncludeBlocks"] = [new("SpatialGainsProps_0_INF", ""), new("SpatialGainsProps_1_MOD", "")];
        synthetic.Matrices["WB_Auto"] = (3, [3], [1.5, 0.75, -2.25]);
        synthetic.Matrices["Signed"] = (0, [2, 2], [-32768, -1, 0, 32767]);
        synthetic.Matrices["Unsigned32"] = (1, [2], [0, 4294967295]);
        synthetic.Matrices["Other32"] = (2, [3], [7, 2147483648, 12]);
        synthetic.Matrices["Bytes"] = (5, [4], [0, 1, 128, 255]);
        synthetic.Matrices["Unsigned16"] = (6, [2, 3], [0, 1, 2, 3, 40000, 65535]);
        synthetic.Matrices["Single"] = (1, [], [14]);

        var data = X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken).CameraData;

        Assert.Equal("Test camera", data.Texts["CameraName"]);
        Assert.Equal("", data.Texts["Empty"]);
        Assert.Equal("WB_Sunlight", data.PropertyLists["WhiteBalanceGains"]["Sunlight"]);
        Assert.Equal(["SpatialGainsProps_0_INF", "SpatialGainsProps_1_MOD"], data.PropertyLists["IncludeBlocks"].Names);
        Assert.Equal([1.5, 0.75, -2.25], data.GetFloatsForWhiteBalance("WhiteBalanceGains", "Auto", 3));
        Assert.Equal([-32768L, -1, 0, 32767], data.GetIntegers("Signed", 4));
        Assert.Equal([2, 2], data.Matrices["Signed"].Dimensions);
        Assert.Equal([0L, 4294967295], data.GetIntegers("Unsigned32", 2));
        Assert.Equal([7L, 2147483648, 12], data.GetIntegers("Other32", 3));
        Assert.Equal([0L, 1, 128, 255], data.GetIntegers("Bytes", 4));
        Assert.Equal([0L, 1, 2, 3, 40000, 65535], data.GetIntegers("Unsigned16", 6));
        Assert.Equal([2, 3], data.Matrices["Unsigned16"].Dimensions);
        Assert.Equal(14, data.GetInteger("Single"));
        Assert.Empty(data.Matrices["Single"].Dimensions);
    }

    [Theory]
    [InlineData(2u)]
    [InlineData(3u)]
    [InlineData(5u)]
    public void Read_CameraDataOfAnotherType_FailsAsCameraNotSupported(uint type)
    {
        var synthetic = new SyntheticX3f { CameraDataType = type };
        FileHeaderTests.AssertCause(CauseCode.CameraNotSupported, () => X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Read_FileWithoutCameraData_FailsWithCameraDataMissing()
    {
        var synthetic = new SyntheticX3f { HasCameraData = false };
        FileHeaderTests.AssertCause(CauseCode.CameraDataMissing, () => X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Read_CameraDataThatCannotBeDecoded_FailsWithCameraDataMissing()
    {
        var synthetic = new SyntheticX3f();
        synthetic.Matrices["Matrix"] = (3, [3], [1, 2, 3]);
        byte[] file = synthetic.Build();
        // The Huffman table of the camera data lies behind the header of the
        // section (28 bytes); an empty table cannot decode anything.
        int camf = IndexOf(file, "SECc");
        file[camf + 28] = 0;

        FileHeaderTests.AssertCause(CauseCode.CameraDataMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
    }

    // Entries that do not fill the camera data exactly are damaged: the
    // entries behind the damage would be missing without a word.
    [Theory]
    [InlineData("identifier")]
    [InlineData("length zero")]
    [InlineData("length too small")]
    [InlineData("length too large")]
    [InlineData("bytes behind the last entry")]
    [InlineData("last entry cut off")]
    public void TC_U_121_CameraDataWithABrokenChainOfEntries_FailsWithCameraDataMissing(string damage)
    {
        var synthetic = new SyntheticX3f();
        synthetic.Matrices["First"] = (1, [2], [1, 2]);
        synthetic.Matrices["Second"] = (1, [2], [3, 4]);
        synthetic.ChangeCameraData = data =>
        {
            int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8));
            void SetLength(int value) => System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), value);
            switch (damage)
            {
                case "identifier": data[length] ^= 0x01; return data; // of the second entry
                case "length zero": SetLength(0); return data;
                case "length too small": SetLength(length - 4); return data;
                case "length too large": SetLength(int.MaxValue); return data;
                case "bytes behind the last entry": return [.. data, 0, 0, 0, 0];
                default: return data[..^4];
            }
        };

        FileHeaderTests.AssertCause(CauseCode.CameraDataMissing, () => X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken));
    }

    // Lengths and counts that the data cannot hold are recognised before
    // memory is allocated for them.
    [Theory]
    [InlineData(12, 0x7fffff00u)] // length of the decoded camera data
    [InlineData(20, 0x7fffffffu)] // width of the rows
    public void TC_U_121_CameraDataWithADamagedLength_FailsWithoutUsingMuchMemory(int position, uint value)
    {
        var synthetic = new SyntheticX3f();
        synthetic.Matrices["Matrix"] = (3, [3], [1, 2, 3]);
        byte[] file = synthetic.Build();
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(IndexOf(file, "SECc") + position), value);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Exception? exception = Record.Exception(() => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // One wide row holds the same values as many short ones up to its second row; it may be readable.
        Assert.True(exception is null or ConversionException { Cause: CauseCode.CameraDataMissing }, $"{exception}");
        Assert.InRange(allocated, 0, 10_000_000);
    }

    [Fact]
    public void TC_U_121_MatrixWithTooManyDimensions_FailsWithoutUsingMuchMemory()
    {
        var synthetic = new SyntheticX3f();
        synthetic.Matrices["Matrix"] = (3, [3], [1, 2, 3]);
        synthetic.ChangeCameraData = data =>
        {
            int value = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(16));
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(value + 4), 0x7fffff00);
            return data;
        };
        byte[] file = synthetic.Build();

        long before = GC.GetAllocatedBytesForCurrentThread();
        FileHeaderTests.AssertCause(CauseCode.CameraDataMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 10_000_000);
    }

    // Entries that all name the same long text would take the memory of their
    // number times its length.
    [Fact]
    public void TC_U_121_ManyEntriesWithTheSameLongText_FailWithoutUsingMuchMemory()
    {
        var synthetic = new SyntheticX3f();
        synthetic.PropertyLists["List"] = [.. Enumerable.Range(0, 5000).Select(i => new KeyValuePair<string, string>($"N{i}", "x")), new("Long", new string('y', 50_000))];
        synthetic.ChangeCameraData = data =>
        {
            int value = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(16));
            var pairs = data.AsSpan(value + 8, 8 * 5001);
            var last = pairs[^4..].ToArray();
            for (int i = 0; i < 5000; i++) last.CopyTo(pairs[(8 * i + 4)..]);
            return data;
        };
        byte[] file = synthetic.Build();

        long before = GC.GetAllocatedBytesForCurrentThread();
        FileHeaderTests.AssertCause(CauseCode.CameraDataMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 50_000_000); // 250 MB of text and more without the limit
    }

    // Entries that all name the same long list of empty texts or of dimensions
    // would take the memory of their number times its length.
    [Theory]
    [InlineData("CMbP")]
    [InlineData("CMbM")]
    public void TC_U_121_ManyEntriesWithTheSameLongList_FailWithoutUsingMuchMemory(string identifier)
    {
        const int entries = 2000, entryLength = 28, listLength = 240_000;
        var synthetic = new SyntheticX3f();
        synthetic.ChangeCameraData = _ =>
        {
            // Every entry has a name of its own; the last one also holds the
            // list, which starts behind the names and is zero but for its head.
            byte[] data = new byte[entries * entryLength + 12 + listLength];
            int list = entries * entryLength;
            for (int i = 0; i < entries; i++)
            {
                var entry = data.AsSpan(i * entryLength);
                System.Text.Encoding.ASCII.GetBytes(identifier, entry);
                int length = i < entries - 1 ? entryLength : data.Length - i * entryLength;
                System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(entry[8..], length);
                System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(entry[12..], 20);
                System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(entry[16..], list - i * entryLength);
                System.Text.Encoding.ASCII.GetBytes($"N{i}", entry[20..]);
            }

            var head = data.AsSpan(list);
            bool texts = identifier == "CMbP";
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(head, texts ? listLength / 8 : 1);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(head[4..], texts ? list + 100 : listLength / 12);
            return data;
        };
        byte[] file = synthetic.Build();

        long before = GC.GetAllocatedBytesForCurrentThread();
        FileHeaderTests.AssertCause(CauseCode.CameraDataMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 20_000_000); // 160 MB and more without the limit
    }

    [Fact]
    public void Read_CameraDataWithAnUnknownElementType_FailsWithCameraDataMissing()
    {
        var synthetic = new SyntheticX3f();
        synthetic.Matrices["Matrix"] = (9, [2], [1, 2]);
        FileHeaderTests.AssertCause(CauseCode.CameraDataMissing, () => X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken));
    }

    internal static int IndexOf(byte[] file, string ascii)
    {
        byte[] pattern = System.Text.Encoding.ASCII.GetBytes(ascii);
        return file.AsSpan().IndexOf(pattern);
    }
}
