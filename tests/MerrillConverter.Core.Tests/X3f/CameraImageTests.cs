using MerrillConverter.Core.Tests.Synthetic;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.X3f;

/// <summary>TC-U-99: the camera image for display (WP-11.1, SRS-X3F-015).</summary>
public class CameraImageTests
{
    private const uint OtherPreviewFormat = 0x0002000b;   // Huffman-coded preview image of older cameras

    private static readonly byte[] Small = [0xff, 0xd8, 1, 0xff, 0xd9];
    private static readonly byte[] Large = [0xff, 0xd8, 2, 3, 4, 5, 6, 0xff, 0xd9];

    private static CameraImage? Read(SyntheticX3f file) => X3fReader.ReadCameraImage(new MemoryStream(file.Build()));

    private static SyntheticX3f File(params (uint, int, int, byte[])[] previews)
    {
        var file = new SyntheticX3f { HasPreview = false };
        file.FurtherPreviews.AddRange(previews);
        return file;
    }

    [Fact]
    public void TC_U_99_SmallAndLargeImage_GivesTheLargeOneInBothOrders()
    {
        // The small image has the longer data: the number of pixels counts.
        byte[] longData = [0xff, 0xd8, .. new byte[100], 0xff, 0xd9];
        (uint, int, int, byte[]) small = (SyntheticX3f.JpegPreviewFormat, 221, 147, longData), large = (SyntheticX3f.JpegPreviewFormat, 4704, 3136, Large);

        Assert.Equal(Large, Read(File(small, large))!.Jpeg);
        Assert.Equal(Large, Read(File(large, small))!.Jpeg);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("sRGB", false)]
    [InlineData("AdobeRGB", true)]
    public void TC_U_99_RotationAndColourSpace_AreThoseOfTheFile(string? colorSpace, bool isAdobeRgb)
    {
        foreach (uint rotation in new uint[] { 0, 90, 180, 270 })
        {
            var file = File((SyntheticX3f.JpegPreviewFormat, 4, 3, Small));
            file.Rotation = rotation;
            file.Properties = colorSpace is null ? null : [new("COLORSPACE", colorSpace)];

            CameraImage image = Read(file)!;

            Assert.Equal((rotation, isAdobeRgb), (image.Rotation, image.IsAdobeRgb));
            Assert.Equal(Small, image.Jpeg);
        }
    }

    [Fact]
    public void TC_U_99_WithoutReadableJpegImage_GivesNoCameraImage()
    {
        Assert.Null(Read(File()));
        Assert.Null(Read(File((OtherPreviewFormat, 4704, 3136, Large))));
        Assert.Null(Read(File((SyntheticX3f.JpegPreviewFormat, 4704, 3136, []))));

        var quattro = File((SyntheticX3f.JpegPreviewFormat, 4, 3, Small));
        quattro.Version = 0x00040000;
        Assert.Null(Read(quattro));
    }

    [Fact]
    public void TC_U_99_ImageInAnotherFormat_IsNotTakenThoughItIsLarger() =>
        Assert.Equal(Small, Read(File((OtherPreviewFormat, 4704, 3136, Large), (SyntheticX3f.JpegPreviewFormat, 4, 3, Small)))!.Jpeg);

    [Fact]
    public void TC_U_99_WithoutCameraDataAndRawImage_TheCameraImageIsReadAllTheSame()
    {
        var file = File((SyntheticX3f.JpegPreviewFormat, 4, 3, Small));
        file.HasCameraData = false;
        file.RawFormat = null;

        Assert.Equal(Small, Read(file)!.Jpeg);
    }

    [Fact]
    public void TC_U_99_SectionThatReachesBeyondTheEndOfTheFile_IsLeftOut()
    {
        byte[] bytes = File((SyntheticX3f.JpegPreviewFormat, 4704, 3136, Large)).Build();
        // The entry of the image in the directory: position, size, type "IMA2"; the size becomes larger than the file.
        int directory = BitConverter.ToInt32(bytes, bytes.Length - 4);
        int entry = Enumerable.Range(0, BitConverter.ToInt32(bytes, directory + 8)).Select(i => directory + 12 + 12 * i)
            .First(position => bytes.AsSpan(position + 8, 4).SequenceEqual("IMA2"u8));
        BitConverter.TryWriteBytes(bytes.AsSpan(entry + 4), bytes.Length);

        Assert.Null(X3fReader.ReadCameraImage(new MemoryStream(bytes)));
    }

    [Fact]
    public void TC_U_99_FileThatEndsAnywhereOrIsNoX3fFile_GivesNoCameraImageAndNoException()
    {
        byte[] bytes = File((SyntheticX3f.JpegPreviewFormat, 4, 3, Small)).Build();
        for (int length = 0; length < bytes.Length; length++)
            Assert.Null(X3fReader.ReadCameraImage(new MemoryStream(bytes[..length])));
        Assert.Null(X3fReader.ReadCameraImage(new MemoryStream([.. "This is not an X3F file. "u8, .. new byte[200]])));
    }
}
