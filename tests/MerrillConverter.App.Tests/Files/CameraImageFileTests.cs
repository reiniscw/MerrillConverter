using System.IO;
using System.Windows.Media.Imaging;
using MerrillConverter.App.Services;
using MerrillConverter.Core.Tests.Files;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.App.Tests.Files;

/// <summary>TC-F-18 (WP-11.1): the camera image of every test file (SRS-X3F-015).</summary>
public class CameraImageFileTests
{
    public static TheoryData<string> TestFileData() => TestFiles.TheoryData();

    [Theory]
    [MemberData(nameof(TestFileData))]
    public void TC_F_18_CameraImage_IsTheLargeImageWithRotationAndColourSpace(string testFile)
    {
        string path = TestFiles.Require(testFile);

        CameraImage? image = X3fReader.ReadCameraImage(path);

        Assert.NotNull(image);
        BitmapFrame frame = BitmapDecoder.Create(new MemoryStream(image.Jpeg), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
        Assert.Equal((4704, 3136), (frame.PixelWidth, frame.PixelHeight));
        Assert.Equal(X3fReader.ReadShotData(path)["COLORSPACE"] == "AdobeRGB", image.IsAdobeRgb);

        BitmapSource? preview = new PictureReader().ReadPreview(path, TestContext.Current.CancellationToken);
        Assert.NotNull(preview);
        Assert.Equal(image.Rotation is 90 or 270 ? (784, 1176) : (1176, 784), (preview.PixelWidth, preview.PixelHeight));

        using TiffFile reference = TiffFile.Open(TestFiles.RequireReferenceDng("R1", testFile));
        long orientation = reference.Directories[0][TiffTag.Orientation].Integers[0];
        Assert.Equal(orientation switch { 6 => 90u, 3 => 180u, 8 => 270u, _ => 0u }, image.Rotation);
    }
}
