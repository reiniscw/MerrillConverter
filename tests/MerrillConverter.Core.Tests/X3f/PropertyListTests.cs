using MerrillConverter.Core.Tests.Synthetic;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.X3f;

/// <summary>The property list with the shot data (WP-1.2) and the reading of the shot data (WP-1.5).</summary>
public class PropertyListTests
{
    /// <summary>The part of TC-U-05 about property lists; the part about the conversion is in <c>FileConverterTests</c>.</summary>
    [Fact]
    public void TC_U_05_PropertyListsWithMissingAndEmptyEntries_CountThemAsNotPresent()
    {
        var list = new PropertyList([new("ISO", "100"), new("SH_DESC", ""), new("FLENGTH", "30.0")]);

        Assert.Equal("100", list["ISO"]);
        Assert.Equal("30.0", list["FLENGTH"]);
        Assert.Null(list["SH_DESC"]);
        Assert.Null(list["APERTURE"]);
        Assert.False(list.TryGetValue("SH_DESC", out _));
        Assert.False(list.TryGetValue("APERTURE", out _));
        Assert.True(list.TryGetValue("ISO", out string? iso));
        Assert.Equal("100", iso);

        // The same read from a file.
        var synthetic = new SyntheticX3f { Properties = [new("ISO", "100"), new("SH_DESC", ""), new("FLENGTH", "30.0")] };
        var read = X3fReader.ReadShotData(new MemoryStream(synthetic.Build()));
        Assert.Equal("100", read["ISO"]);
        Assert.Equal("30.0", read["FLENGTH"]);
        Assert.Null(read["SH_DESC"]);
        Assert.Null(read["APERTURE"]);
    }

    [Fact]
    public void PropertyList_Names_KeepTheOrderAndIncludeEmptyEntries()
    {
        var list = new PropertyList([new("B", "1"), new("A", ""), new("C", "3"), new("B", "2")]);

        Assert.Equal(["B", "A", "C"], list.Names);
        Assert.Equal("2", list["B"]);
        Assert.Empty(PropertyList.Empty.Names);
    }

    [Fact]
    public void PropertyList_Names_AreComparedExactly()
    {
        var list = new PropertyList([new("ISO", "100")]);

        Assert.Null(list["iso"]);
    }

    [Fact]
    public void Read_PropertyList_HoldsAllEntriesOfTheFile()
    {
        var synthetic = new SyntheticX3f
        {
            Properties = [new("CAMMANUF", "SIGMA"), new("CAMMODEL", "SIGMA DP1 Merrill"), new("LENSFRANGE", "17 to 50"), new("TIME", "1356998400")],
        };

        var content = X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken);

        Assert.Equal(["CAMMANUF", "CAMMODEL", "LENSFRANGE", "TIME"], content.Properties.Names);
        Assert.Equal("17 to 50", content.Properties["LENSFRANGE"]);
        Assert.Equal("1356998400", content.Properties["TIME"]);
    }

    // Entries that all name the same long text would take the memory of their
    // number times its length; such a list counts as not readable.
    [Fact]
    public void TC_U_121_ReadShotData_ManyEntriesWithTheSameLongText_GivesAnEmptyListWithoutUsingMuchMemory()
    {
        const int Count = 5000;
        var synthetic = new SyntheticX3f
        {
            Properties = [.. Enumerable.Range(0, Count).Select(i => new KeyValuePair<string, string>($"N{i}", "x")), new("Long", new string('y', 50_000))],
        };
        byte[] file = synthetic.Build();
        var pairs = file.AsSpan(CameraDataTests.IndexOf(file, "SECp") + 24, 8 * (Count + 1));
        byte[] last = pairs[^4..].ToArray();
        for (int i = 0; i < Count; i++) last.CopyTo(pairs[(8 * i + 4)..]);

        long before = GC.GetAllocatedBytesForCurrentThread();
        var properties = X3fReader.ReadShotData(new MemoryStream(file));

        Assert.Empty(properties.Names);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 50_000_000); // 500 MB without the limit
    }

    [Fact]
    public void Read_FileWithoutPropertyList_GivesAnEmptyList()
    {
        var synthetic = new SyntheticX3f { Properties = null };

        Assert.Empty(X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken).Properties.Names);
        Assert.Empty(X3fReader.ReadShotData(new MemoryStream(synthetic.Build())).Names);
    }

    [Fact]
    public void ReadShotData_FileWithDamagedRawImageAndCameraData_GivesTheShotData()
    {
        // SRS-X3F-013: the shot data are read without the camera data and the raw image.
        var synthetic = new SyntheticX3f { Properties = [new("ISO", "200")], CameraDataType = 5, RawFormat = 0x00010023 };

        var properties = X3fReader.ReadShotData(new MemoryStream(synthetic.Build()));

        Assert.Equal("200", properties["ISO"]);
    }
}
