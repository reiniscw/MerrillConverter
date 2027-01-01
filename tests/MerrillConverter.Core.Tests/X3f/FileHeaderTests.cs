using System.Text;
using MerrillConverter.Core.Tests.Synthetic;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.X3f;

/// <summary>Identifier, file header and format versions (WP-1.1).</summary>
public class FileHeaderTests
{
    public static TheoryData<string, byte[]> BytesWithoutIdentifier()
    {
        var x3f = new SyntheticX3f().Build();
        var changed = (byte[])x3f.Clone();
        changed[3] = (byte)'a'; // "FOVa"
        var random = new byte[300];
        new Random(1).NextBytes(random);

        return new TheoryData<string, byte[]>
        {
            { "empty", [] },
            { "one byte", [(byte)'F'] },
            { "start of the identifier", Encoding.ASCII.GetBytes("FOV") },
            { "identifier in lower case", Encoding.ASCII.GetBytes("fovb and more bytes") },
            { "JPEG file", [0xff, 0xd8, 0xff, 0xe0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0] },
            { "text", Encoding.ASCII.GetBytes("This is not an X3F file.") },
            { "random bytes", random },
            { "X3F file with a changed identifier", changed },
        };
    }

    [Theory]
    [MemberData(nameof(BytesWithoutIdentifier))]
    public void TC_U_01_BytesWithoutIdentifier_FailAsNotAnX3fFile(string description, byte[] bytes)
    {
        Assert.NotNull(description);
        AssertCause(CauseCode.NotAnX3fFile, () => X3fReader.Read(new MemoryStream(bytes), TestContext.Current.CancellationToken));
        AssertCause(CauseCode.NotAnX3fFile, () => X3fReader.ReadShotData(new MemoryStream(bytes)));
    }

    [Theory]
    [InlineData(0x00040000u)] // 4.0
    [InlineData(0x00040001u)] // 4.1
    [InlineData(0x00050000u)] // 5.0
    public void TC_U_02_FormatVersion4OrHigher_FailsAsCameraNotSupported(uint version)
    {
        byte[] file = new SyntheticX3f { Version = version }.Build();
        AssertCause(CauseCode.CameraNotSupported, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
        AssertCause(CauseCode.CameraNotSupported, () => X3fReader.ReadShotData(new MemoryStream(file)));

        // Only identifier and version: the rest of the header is not needed to tell.
        AssertCause(CauseCode.CameraNotSupported, () => X3fReader.Read(new MemoryStream(file[..8]), TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(0x00020003u, 2, 3)]
    [InlineData(0x00030000u, 3, 0)]
    [InlineData(0x00020002u, 2, 2)]
    [InlineData(0x00030005u, 3, 5)]
    [InlineData(0x0003ffffu, 3, 65535)]
    public void Read_FormatVersionsBelow4_AreReadInTheSameWay(uint version, int major, int minor)
    {
        var synthetic = new SyntheticX3f { Version = version, Rotation = 270, WhiteBalance = "Sunlight", ColorMode = "Vivid" };

        var content = X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken);

        Assert.Equal(new X3fHeader(major, minor, 270, "Sunlight", "Vivid"), content.Header);
        Assert.Equal(synthetic.LayerValues(), content.RawImage.Data);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(60)]
    [InlineData(103)]
    public void Read_FileHeaderCutOff_FailsWithFileHeaderMissing(int length)
    {
        byte[] file = new SyntheticX3f().Build()[..length];
        AssertCause(CauseCode.FileHeaderMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
        AssertCause(CauseCode.FileHeaderMissing, () => X3fReader.ReadShotData(new MemoryStream(file)));
    }

    [Fact]
    public void Read_HeaderTextsWithoutZeroByte_AreReadToTheEndOfTheirField()
    {
        var synthetic = new SyntheticX3f { WhiteBalance = new string('W', 32), ColorMode = "  Standard  " };

        var header = X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken).Header;

        Assert.Equal(new string('W', 32), header.WhiteBalance);
        Assert.Equal("Standard", header.ColorMode);
    }

    [Fact]
    public void Read_FileWithoutDirectory_FailsWithFileHeaderMissing()
    {
        byte[] file = new SyntheticX3f().Build();
        file.AsSpan(file.Length - 4).Fill(0xff); // position of the directory behind the end of the file
        AssertCause(CauseCode.FileHeaderMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
        AssertCause(CauseCode.FileHeaderMissing, () => X3fReader.ReadShotData(new MemoryStream(file)));
    }

    internal static void AssertCause(CauseCode expected, Action read)
    {
        var exception = Assert.Throws<ConversionException>(read);
        Assert.Equal(expected, exception.Cause);
    }
}
