using MerrillConverter.Core.Jpeg;
using MerrillConverter.Core.Tests.Helpers;
using Xunit;

namespace MerrillConverter.Core.Tests.Jpeg;

public class LosslessJpegEncoderTests
{
    private const int Width = 37;
    private const int Components = 3;

    public static TheoryData<string, int> PatternsAndHeights()
    {
        var data = new TheoryData<string, int>();
        foreach (string pattern in new[] { "zero", "max", "random", "gradient" })
            foreach (int height in new[] { 1, 64, 65, 200 })
                data.Add(pattern, height);
        return data;
    }

    public static TheoryData<int> Heights() => [1, 64, 65, 200];

    // TC-U-42, part encoding and decoding: the strips decode to exactly the input.
    [Theory]
    [MemberData(nameof(PatternsAndHeights))]
    public void TC_U_42_Encoding_DecodedValuesAreIdenticalToInput(string pattern, int height)
    {
        ushort[] image = CreateImage(pattern, Width, height, Components);

        byte[][] strips = LosslessJpegEncoder.EncodeStrips(image, Width, height, Components, CancellationToken.None);

        Assert.Equal(image, DecodeStrips(strips));
    }

    // TC-U-42, part encoding and decoding: strips of 64 rows, the last one shorter.
    [Theory]
    [MemberData(nameof(Heights))]
    public void TC_U_42_Encoding_StripsOf64RowsTheLastOneShorter(int height)
    {
        ushort[] image = CreateImage("random", Width, height, Components);

        byte[][] strips = LosslessJpegEncoder.EncodeStrips(image, Width, height, Components, CancellationToken.None);

        int expectedCount = (height + 63) / 64;
        Assert.Equal(expectedCount, strips.Length);
        Assert.Equal(expectedCount, LosslessJpegEncoder.GetStripCount(height));
        for (int i = 0; i < strips.Length; i++)
        {
            LosslessJpegImage strip = LosslessJpegDecoder.Decode(strips[i]);
            int expectedHeight = i < strips.Length - 1 ? 64 : height - 64 * (strips.Length - 1);
            Assert.Equal(expectedHeight, strip.Height);
            Assert.Equal(Width, strip.Width);
        }
    }

    // TC-U-42, part encoding and decoding: each strip is a lossless JPEG stream
    // with 3 components, precision 16 and predictor 1.
    [Theory]
    [MemberData(nameof(Heights))]
    public void TC_U_42_Encoding_EachStripIsLosslessStreamWith3ComponentsPrecision16Predictor1(int height)
    {
        ushort[] image = CreateImage("gradient", Width, height, Components);

        byte[][] strips = LosslessJpegEncoder.EncodeStrips(image, Width, height, Components, CancellationToken.None);

        foreach (byte[] stream in strips)
        {
            LosslessJpegImage strip = LosslessJpegDecoder.Decode(stream);
            Assert.Equal(0xC3, strip.FrameMarker); // lossless, Huffman coding
            Assert.Equal(3, strip.Components);
            Assert.Equal(16, strip.Precision);
            Assert.Equal(1, strip.Predictor);
            Assert.Equal(0, strip.PointTransform);
        }
    }

    [Fact]
    public void EncodeStrips_ExtremeValues_RoundTrip()
    {
        // Neighbours that differ by every amount up to 2^15 in both directions.
        ushort[] levels = [0, 1, 32767, 32768, 32769, 65534, 65535];
        var random = new Random(7);
        int width = 50, height = 70;
        var image = new ushort[width * height * Components];
        for (int i = 0; i < image.Length; i++)
            image[i] = levels[random.Next(levels.Length)];

        byte[][] strips = LosslessJpegEncoder.EncodeStrips(image, width, height, Components, CancellationToken.None);

        Assert.Equal(image, DecodeStrips(strips));
    }

    [Theory]
    [InlineData(1, 1, 3)]
    [InlineData(1, 7, 3)]
    [InlineData(7, 1, 3)]
    [InlineData(13, 5, 3)]
    [InlineData(13, 5, 1)]
    [InlineData(13, 5, 4)]
    [InlineData(4704, 3, 3)]
    public void EncodeStrip_OddSizes_RoundTrip(int width, int height, int components)
    {
        ushort[] image = CreateImage("random", width, height, components);

        LosslessJpegImage decoded = LosslessJpegDecoder.Decode(
            LosslessJpegEncoder.EncodeStrip(image, width, height, components));

        Assert.Equal(width, decoded.Width);
        Assert.Equal(height, decoded.Height);
        Assert.Equal(components, decoded.Components);
        Assert.Equal(image, decoded.Samples);
    }

    [Fact]
    public void EncodeStrip_CategoryFrequenciesThatNeedCodesLongerThan16Bits_RoundTrip()
    {
        // Category k occurs Fibonacci(17 - k) times; a plain Huffman code for
        // these frequencies is longer than 16 bits, which annex K.3 shortens.
        var differences = new List<int>();
        int a = 1, b = 1;
        for (int category = 16; category >= 0; category--)
        {
            for (int i = 0; i < a; i++)
                differences.Add(category == 0 ? 0 : 1 << (category - 1));
            (a, b) = (b, a + b);
        }
        var random = new Random(3);
        int[] shuffled = differences.OrderBy(_ => random.Next()).ToArray();

        // One row of one component: each sample is the left one plus the difference.
        var image = new ushort[shuffled.Length];
        int value = 32768;
        for (int i = 0; i < image.Length; i++)
        {
            value = (value + shuffled[i]) & 0xFFFF;
            image[i] = (ushort)value;
        }

        byte[] stream = LosslessJpegEncoder.EncodeStrip(image, image.Length, 1, 1);

        Assert.Equal(image, LosslessJpegDecoder.Decode(stream).Samples);
    }

    [Fact]
    public void EncodeStrips_FullWidthRandomImage_RoundTrip()
    {
        int width = 4704, height = 70;
        ushort[] image = CreateImage("random", width, height, Components);

        byte[][] strips = LosslessJpegEncoder.EncodeStrips(image, width, height, Components, CancellationToken.None);

        Assert.Equal(2, strips.Length);
        Assert.Equal(image, DecodeStrips(strips));
    }

    [Fact]
    public void EncodeStrips_EachStripIsTheStreamOfItsRows()
    {
        int height = 130;
        ushort[] image = CreateImage("gradient", Width, height, Components);

        byte[][] strips = LosslessJpegEncoder.EncodeStrips(image, Width, height, Components, CancellationToken.None);

        int stride = Width * Components;
        for (int i = 0; i < strips.Length; i++)
        {
            int rows = Math.Min(64, height - 64 * i);
            byte[] expected = LosslessJpegEncoder.EncodeStrip(
                image.AsSpan(64 * i * stride, rows * stride), Width, rows, Components);
            Assert.Equal(expected, strips[i]);
        }
    }

    [Fact]
    public void EncodeStrips_Cancelled_Throws()
    {
        ushort[] image = CreateImage("random", Width, 200, Components);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            LosslessJpegEncoder.EncodeStrips(image, Width, 200, Components, cancellation.Token));
    }

    [Theory]
    [InlineData(0, 1, 3, 0)]
    [InlineData(1, 0, 3, 0)]
    [InlineData(65536, 1, 3, 65536 * 3)]
    [InlineData(2, 2, 0, 0)]
    [InlineData(2, 2, 5, 20)]
    [InlineData(2, 2, 3, 11)]
    public void EncodeStrips_InvalidArguments_Throw(int width, int height, int components, int sampleCount)
    {
        var samples = new ushort[sampleCount];

        Assert.ThrowsAny<ArgumentException>(() =>
            LosslessJpegEncoder.EncodeStrips(samples, width, height, components, CancellationToken.None));
        Assert.ThrowsAny<ArgumentException>(() =>
            LosslessJpegEncoder.EncodeStrip(samples, width, height, components));
    }

    private static ushort[] DecodeStrips(byte[][] strips) =>
        strips.SelectMany(strip => LosslessJpegDecoder.Decode(strip).Samples).ToArray();

    private static ushort[] CreateImage(string pattern, int width, int height, int components)
    {
        var image = new ushort[width * height * components];
        var random = new Random(42);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                for (int c = 0; c < components; c++)
                {
                    int i = (y * width + x) * components + c;
                    image[i] = pattern switch
                    {
                        "zero" => 0,
                        "max" => 65535,
                        "random" => (ushort)random.Next(65536),
                        // Each component runs in another direction over the whole range.
                        "gradient" => (ushort)(65535L * (c switch
                        {
                            0 => x * (height + 1L) + y,
                            1 => y * (width + 1L) + x,
                            _ => (width - 1L - x) * (height + 1L) + (height - 1L - y),
                        }) / Math.Max(1L, (width + 1L) * (height + 1L))),
                        _ => throw new ArgumentException(pattern),
                    };
                }
            }
        }
        return image;
    }
}
