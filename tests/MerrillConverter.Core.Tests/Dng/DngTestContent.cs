using MerrillConverter.Core.Colour;
using MerrillConverter.Core.Dng;
using MerrillConverter.Core.Jpeg;
using MerrillConverter.Core.Preview;
using MerrillConverter.Core.Processing;
using MerrillConverter.Core.Tests.Helpers;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Tests.Dng;

/// <summary>Small synthetic contents of a DNG for the tests of the DNG writer, and their writing.</summary>
internal static class DngTestContent
{
    public const string Make = "SIGMA";
    public const string Model = "SIGMA DP2 Merrill";

    /// <summary>Constructed colour profile: values that differ from each other and include negative numbers.</summary>
    public static ColorProfile Profile { get; } = new(
        asShotNeutral: [1 / 1.83, 1 / 1.0, 1 / 1.37],
        cameraCalibration1: [1 / 1.71, 0, 0, 0, 1 / 1.02, 0, 0, 0, 1 / 1.29],
        baselineExposure: -0.4321,
        main: new ProfileVariant(
            colorMatrix1: [1.2345, -0.3456, -0.0789, -0.4567, 1.5678, 0.0891, 0.0123, -0.2345, 0.9876],
            forwardMatrix1: [0.7123, 0.1987, 0.0533, 0.2901, 0.8012, -0.0913, 0.0004, -0.1234, 0.9478],
            blueToneAdjustment: false, colorModeMatrix: false));

    /// <summary>Measured black level, not a whole number, and a white level that differs per layer.</summary>
    public static BlackAndWhiteLevel Levels { get; } = new([101.2345, 98.7654, 110.5], [4095, 4094, 4093]);

    /// <summary>A property list with camera maker and model.</summary>
    public static PropertyList CameraProperties { get; } = new(
    [
        new("CAMMANUF", Make),
        new("CAMMODEL", Model),
    ]);

    /// <summary>An image of random layer values from 0 to 65535.</summary>
    public static RawImage RandomImage(int width, int height, int seed = 1)
    {
        var image = new RawImage(width, height);
        var random = new Random(seed);
        for (int i = 0; i < image.Data.Length; i++) image.Data[i] = (ushort)random.Next(65536);
        return image;
    }

    /// <summary>An image whose values follow a pattern: "zero", "max", "random" or "gradient".</summary>
    public static RawImage PatternImage(string pattern, int width, int height)
    {
        if (pattern == "random") return RandomImage(width, height);
        var image = new RawImage(width, height);
        for (int i = 0; i < image.Data.Length; i++)
        {
            int pixel = i / 3, x = pixel % width, y = pixel / width;
            image.Data[i] = pattern switch
            {
                "zero" => 0,
                "max" => 65535,
                "gradient" => (ushort)((x * 997 + y * 313 + (i % 3) * 4099) % 65536),
                _ => throw new ArgumentException(pattern, nameof(pattern)),
            };
        }
        return image;
    }

    /// <summary>An 8-bit RGB image of random values.</summary>
    public static RgbImage RgbImage(int width, int height, int seed)
    {
        var pixels = new byte[width * height * 3];
        new Random(seed).NextBytes(pixels);
        return new RgbImage(width, height, pixels);
    }

    /// <summary>The preview images: a small RGB image and a JPEG image of other sizes.</summary>
    public static PreviewImages Previews(int seed = 7)
    {
        RgbImage small = RgbImage(5, 3, seed);
        RgbImage large = RgbImage(19, 11, seed + 1);
        return new PreviewImages(small, new JpegImage(large.Width, large.Height, BaselineJpegEncoder.Encode(large.Pixels, large.Width, large.Height)));
    }

    /// <summary>A complete content around <paramref name="image"/> (by default a random image of 23 x 70 pixels).</summary>
    public static DngContent Create(
        RawImage? image = null, uint rotation = 0, PropertyList? properties = null, PreviewImages? previews = null,
        PixelRectangle? activeArea = null, string originalFileName = "SDIM0001.X3F", ColorProfile? profile = null)
    {
        image ??= RandomImage(23, 70);
        return new DngContent
        {
            Image = image,
            ActiveArea = activeArea ?? new PixelRectangle(2, 3, image.Width - 1, image.Height - 2),
            Levels = Levels,
            Profile = profile ?? Profile,
            Previews = previews ?? Previews(),
            Rotation = rotation,
            Properties = properties ?? CameraProperties,
            OriginalFileName = originalFileName,
        };
    }

    /// <summary>Writes the DNG of <paramref name="content"/> into memory.</summary>
    public static byte[] Write(DngContent content, StepContext? context = null)
    {
        using var stream = new MemoryStream();
        DngWriter.Write(content, stream, context ?? new StepContext());
        return stream.ToArray();
    }

    /// <summary>Writes the DNG of <paramref name="content"/> into memory and opens it with the TIFF reader of the tests.</summary>
    public static TiffFile WriteAndRead(DngContent content) => TiffFile.Read(Write(content));

    /// <summary>The raw image directory: the first sub-directory of the first image directory.</summary>
    public static TiffDirectory RawDirectory(TiffFile file) => file.Directories[0].SubDirectories[0];

    /// <summary>The directory of the JPEG preview image: the second sub-directory of the first image directory.</summary>
    public static TiffDirectory JpegDirectory(TiffFile file) => file.Directories[0].SubDirectories[1];
}
