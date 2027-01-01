using System.Buffers.Binary;
using MerrillConverter.Core.Tests.Synthetic;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.X3f;

/// <summary>Decoding of the raw image and recognition of its format (WP-1.4, WP-1.5).</summary>
public class RawImageTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(1, 5)]
    [InlineData(5, 1)]
    [InlineData(3, 5)]
    [InlineData(7, 4)]
    [InlineData(33, 17)]
    [InlineData(64, 9)]
    public void Read_RawImageOfAnySize_IsDecodedWithoutLoss(int width, int height)
    {
        var values = new ushort[width * height * 3];
        var random = new Random(width * 1000 + height);
        for (int i = 0; i < values.Length; i++) values[i] = (ushort)random.Next(0, 65536);
        values[0] = 65535;
        values[^1] = 0;
        var synthetic = new SyntheticX3f { Width = width, Height = height, RawValues = values };

        var image = X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken).RawImage;

        Assert.Equal(width, image.Width);
        Assert.Equal(height, image.Height);
        Assert.Equal(values, image.Data);
    }

    [Fact]
    public void Read_RawImageInTheOtherAcceptedFormat_IsDecoded()
    {
        var synthetic = new SyntheticX3f { RawFormat = SyntheticX3f.TrueRawFormat };

        Assert.Equal(synthetic.LayerValues(), X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken).RawImage.Data);
    }

    [Theory]
    [InlineData(0x00010023u)] // raw image of the Quattro cameras
    [InlineData(0x00030005u)] // older raw format
    [InlineData(0x0001001fu)]
    public void Read_RawImageInAnotherFormat_FailsAsCameraNotSupported(uint format)
    {
        var synthetic = new SyntheticX3f { RawFormat = format };
        FileHeaderTests.AssertCause(CauseCode.CameraNotSupported, () => X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Read_FileWithPreviewImageOnly_FailsWithRawImageMissing()
    {
        var synthetic = new SyntheticX3f { RawFormat = null };
        FileHeaderTests.AssertCause(CauseCode.RawImageMissing, () => X3fReader.Read(new MemoryStream(synthetic.Build()), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Read_RawImageWithDamagedData_FailsWithRawImageMissing()
    {
        var synthetic = new SyntheticX3f { Width = 40, Height = 30 };
        byte[] file = synthetic.Build();
        var layers = LayerData(file);
        // Overwrite the middle of the second layer.
        file.AsSpan(layers.Start + layers.Length / 2, 16).Fill(0xa5);

        FileHeaderTests.AssertCause(CauseCode.RawImageMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
    }

    // The size is recognised as damaged before memory is allocated for it (4 GB here).
    [Fact]
    public void Read_RawImageWithAMuchTooLargeSize_FailsWithoutAllocatingIt()
    {
        byte[] file = new SyntheticX3f { Width = 40, Height = 30 }.Build();
        int section = LayerData(file).Section;
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(section + 16), 26000);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(section + 20), 26000);
        long before = GC.GetAllocatedBytesForCurrentThread();

        FileHeaderTests.AssertCause(CauseCode.RawImageMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100_000_000);
    }

    [Fact]
    public void Read_RawImageWithWrongLayerLength_FailsWithRawImageMissing()
    {
        var synthetic = new SyntheticX3f { Width = 40, Height = 30 };
        byte[] file = synthetic.Build();
        var layers = LayerData(file);
        int length = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(layers.LengthPosition));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(layers.LengthPosition), length - 3);

        FileHeaderTests.AssertCause(CauseCode.RawImageMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Read_RawImageReachingBeyondTheFile_FailsWithRawImageMissing()
    {
        var synthetic = new SyntheticX3f();
        byte[] file = synthetic.Build();
        // The raw image is the last section; its length in the directory is made too large.
        int directory = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(file.Length - 4));
        int count = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(directory + 8));
        int lastEntry = directory + 12 + 12 * (count - 1);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(lastEntry + 4), file.Length);

        FileHeaderTests.AssertCause(CauseCode.RawImageMissing, () => X3fReader.Read(new MemoryStream(file), TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Position of the length of the second layer and the position and length
    /// of its data in a synthetic file: the raw image is the section that
    /// follows the camera data; behind its header lie 8 bytes of start values,
    /// the Huffman table of 36 bytes, the three lengths and the layers.
    /// </summary>
    private static (int Section, int LengthPosition, int Start, int Length) LayerData(byte[] file)
    {
        int camf = CameraDataTests.IndexOf(file, "SECc");
        int raw = camf + file.AsSpan(camf).IndexOf("SECi"u8);
        int lengths = raw + 28 + 8 + TrueEncoder.Table(16).Length;
        int first = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(lengths));
        int second = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(lengths + 4));
        int start = lengths + 12 + (first + 15) / 16 * 16;
        return (raw, lengths + 4, start, second);
    }
}
