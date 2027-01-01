using MerrillConverter.Core.Jpeg;
using MerrillConverter.Core.Tests.Helpers;
using Xunit;

namespace MerrillConverter.Core.Tests.Jpeg;

public class BaselineJpegEncoderTests
{
    // Tables K.1 and K.2 of ITU-T T.81, row by row.
    private static readonly int[] AnnexKLuminance =
    [
        16, 11, 10, 16, 24, 40, 51, 61, 12, 12, 14, 19, 26, 58, 60, 55,
        14, 13, 16, 24, 40, 57, 69, 56, 14, 17, 22, 29, 51, 87, 80, 62,
        18, 22, 37, 56, 68, 109, 103, 77, 24, 35, 55, 64, 81, 104, 113, 92,
        49, 64, 78, 87, 103, 121, 120, 101, 72, 92, 95, 98, 112, 100, 103, 99,
    ];

    private static readonly int[] AnnexKChrominance =
    [
        17, 18, 24, 47, 99, 99, 99, 99, 18, 21, 26, 66, 99, 99, 99, 99,
        24, 26, 56, 99, 99, 99, 99, 99, 47, 66, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
        99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99, 99,
    ];

    public static TheoryData<int, int> Sizes() => new() { { 1, 1 }, { 8, 8 }, { 9, 7 }, { 37, 29 }, { 1176, 784 } };

    // TC-U-54, part encoded stream: JFIF header, baseline, 8 bits.
    [Theory]
    [MemberData(nameof(Sizes))]
    public void TC_U_54_EncodedStream_HasJfifHeaderAndBaselineFrameWith8Bits(int width, int height)
    {
        IReadOnlyList<JpegSegment> segments = JpegSegmentReader.Read(Encode(width, height));

        Assert.Equal(JpegSegmentReader.Soi, segments[0].Marker);
        JpegSegment app0 = segments[1];
        Assert.Equal(JpegSegmentReader.App0, app0.Marker);
        Assert.Equal("JFIF\0"u8.ToArray(), app0.Payload[..5]);
        Assert.Equal(1, app0.Payload[5]); // major version

        // The only frame is a baseline frame (SOF0).
        JpegSegment frame = Assert.Single(segments, s => s.Marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC);
        Assert.Equal(0xC0, frame.Marker);
        Assert.Equal(8, frame.Payload[0]);
        Assert.Equal(height, (frame.Payload[1] << 8) | frame.Payload[2]);
        Assert.Equal(width, (frame.Payload[3] << 8) | frame.Payload[4]);
        Assert.Equal(JpegSegmentReader.Eoi, segments[^1].Marker);
    }

    // TC-U-54, part encoded stream: three components (Y, Cb, Cr) without subsampling.
    [Theory]
    [MemberData(nameof(Sizes))]
    public void TC_U_54_EncodedStream_HasThreeComponentsWithoutSubsampling(int width, int height)
    {
        IReadOnlyList<JpegSegment> segments = JpegSegmentReader.Read(Encode(width, height));

        byte[] frame = segments.Single(s => s.Marker == 0xC0).Payload;
        Assert.Equal(3, frame[5]);
        Assert.Equal(6 + 3 * 3, frame.Length);
        for (int c = 0; c < 3; c++)
        {
            Assert.Equal(c + 1, frame[6 + 3 * c]);    // component identifiers 1, 2, 3 of JFIF: Y, Cb, Cr
            Assert.Equal(0x11, frame[7 + 3 * c]);     // sampling factors 1 x 1
        }

        // One scan over all three components, all coefficients, no successive approximation.
        byte[] scan = Assert.Single(segments, s => s.Marker == JpegSegmentReader.Sos).Payload;
        Assert.Equal(3, scan[0]);
        Assert.Equal([1, 2, 3], new[] { scan[1], scan[3], scan[5] });
        Assert.Equal([0, 63, 0], scan[7..10]);

        // Baseline: at most two DC and two AC tables (B.2.4.2).
        foreach (JpegSegment dht in segments.Where(s => s.Marker == JpegSegmentReader.Dht))
            Assert.True((dht.Payload[0] & 0x0F) <= 1 && (dht.Payload[0] >> 4) <= 1);
    }

    // TC-U-54, part encoded stream: quantisation tables of annex K multiplied by 0.2 and rounded.
    [Fact]
    public void TC_U_54_EncodedStream_QuantisationTablesAreAnnexKTimes0Point2Rounded()
    {
        IReadOnlyList<JpegSegment> segments = JpegSegmentReader.Read(Encode(37, 29));

        var tables = new Dictionary<int, int[]>();
        foreach (JpegSegment dqt in segments.Where(s => s.Marker == JpegSegmentReader.Dqt))
        {
            for (int p = 0; p < dqt.Payload.Length; p += 65)
            {
                Assert.Equal(0, dqt.Payload[p] >> 4); // 8-bit values
                var natural = new int[64];
                for (int k = 0; k < 64; k++)
                    natural[ZigZagPosition(k)] = dqt.Payload[p + 1 + k];
                tables[dqt.Payload[p] & 0x0F] = natural;
            }
        }

        // The table each component uses (frame header) holds the expected values.
        byte[] frame = segments.Single(s => s.Marker == 0xC0).Payload;
        Assert.Equal(Scaled(AnnexKLuminance), tables[frame[8]]);
        Assert.Equal(Scaled(AnnexKChrominance), tables[frame[11]]);
        Assert.Equal(Scaled(AnnexKChrominance), tables[frame[14]]);
    }

    [Fact]
    public void Encode_SameImage_GivesSameStream()
    {
        Assert.Equal(Encode(37, 29), Encode(37, 29));
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(65536, 1, 65536 * 3)]
    [InlineData(2, 2, 11)]
    public void Encode_InvalidArguments_Throw(int width, int height, int length)
    {
        var rgb = new byte[length];

        Assert.ThrowsAny<ArgumentException>(() => BaselineJpegEncoder.Encode(rgb, width, height));
    }

    private static int[] Scaled(int[] values) =>
        values.Select(v => (int)Math.Round(v * 0.2, MidpointRounding.AwayFromZero)).ToArray();

    // Position in the block of step k of the zig-zag sequence (figure A.6 of ITU-T T.81).
    private static int ZigZagPosition(int k)
    {
        int step = 0;
        for (int sum = 0; sum < 15; sum++)
        {
            for (int i = 0; i <= sum; i++)
            {
                // Diagonals alternate direction: even sums run upwards, odd sums downwards.
                int row = sum % 2 == 0 ? sum - i : i;
                int column = sum - row;
                if (row > 7 || column > 7)
                    continue;
                if (step++ == k)
                    return row * 8 + column;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(k));
    }

    private static byte[] Encode(int width, int height)
    {
        // A colourful image with smooth areas and sharp edges.
        var rgb = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 3;
                rgb[i] = (byte)(255 * x / Math.Max(1, width - 1));
                rgb[i + 1] = (byte)(255 * y / Math.Max(1, height - 1));
                rgb[i + 2] = (byte)((x / 5 + y / 3) % 2 == 0 ? 230 : 20);
            }
        }
        return BaselineJpegEncoder.Encode(rgb, width, height);
    }
}
