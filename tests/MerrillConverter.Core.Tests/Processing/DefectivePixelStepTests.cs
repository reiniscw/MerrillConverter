using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>Replacement of defective pixels (WP-3.1, SRS-PRC-004, SRS-PRC-005).</summary>
public class DefectivePixelStepTests
{
    private const int Width = 11, Height = 9;

    /// <summary>Marks a defective pixel before the step, far from any value of a neighbour.</summary>
    private const ushort Marker = 60000;

    private static StepContext Context => new(TestContext.Current.CancellationToken);

    /// <summary>Camera data with a list <c>BadPixelsF20</c> of the given pixels (row, column, unused number).</summary>
    private static CameraData F20(params (int X, int Y)[] pixels) => new()
    {
        Matrices = new Dictionary<string, CameraDataMatrix>
        {
            ["BadPixelsF20"] = CameraDataMatrix.FromIntegers([3, pixels.Length],
                [.. pixels.SelectMany(p => new long[] { p.Y, p.X, 0 })]),
        },
    };

    /// <summary>An image whose layer values differ per pixel and layer: <c>100 * (k + 1) + 7 * x + 3 * y + (x * y) % 5</c>.</summary>
    private static RawImage Image(int width = Width, int height = Height)
    {
        var image = new RawImage(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                for (int k = 0; k < 3; k++)
                    image.Data[(y * width + x) * 3 + k] = (ushort)(100 * (k + 1) + 7 * x + 3 * y + x * y % 5);
        return image;
    }

    /// <summary>An image with a linear ramp: the mean of two opposite neighbours or of all four equals the value of the pixel.</summary>
    private static RawImage Ramp(int width, int height)
    {
        var image = new RawImage(width, height);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                for (int k = 0; k < 3; k++)
                    image.Data[(y * width + x) * 3 + k] = Ramp(x, y, k);
        return image;
    }

    private static ushort Ramp(int x, int y, int k) => (ushort)(1000 + 10 * x + 20 * y + 300 * k);

    private static ushort Get(RawImage image, int x, int y, int k) => image.Data[(y * image.Width + x) * 3 + k];

    private static void Set(RawImage image, int x, int y, ushort value)
    {
        for (int k = 0; k < 3; k++) image.Data[(y * image.Width + x) * 3 + k] = value;
    }

    /// <summary>The mean of the given values, rounded half up as whole numbers.</summary>
    private static ushort Mean(params int[] values) => (ushort)((values.Sum() + values.Length / 2) / values.Length);

    /// <summary>Asserts that every pixel except <paramref name="changed"/> has its value of <paramref name="before"/>.</summary>
    private static void AssertOthersUnchanged(ushort[] before, RawImage after, params (int X, int Y)[] changed)
    {
        for (int y = 0; y < after.Height; y++)
            for (int x = 0; x < after.Width; x++)
            {
                if (changed.Contains((x, y))) continue;
                for (int k = 0; k < 3; k++)
                    Assert.True(before[(y * after.Width + x) * 3 + k] == Get(after, x, y, k), $"Pixel ({x},{y}) layer {k} changed.");
            }
    }

    [Fact]
    public void TC_U_12_SinglePixel_BecomesTheRoundedMeanOfItsFourNeighbours()
    {
        var image = Image();
        Set(image, 5, 4, Marker);
        // Neighbours of layer 0: left 140, right 155, above 137, below 142 -> 574 / 4 = 143.5, rounded half up to 144.
        image.Data[(4 * Width + 4) * 3] = 140;
        image.Data[(4 * Width + 6) * 3] = 155;
        image.Data[(3 * Width + 5) * 3] = 137;
        image.Data[(5 * Width + 5) * 3] = 142;
        var before = (ushort[])image.Data.Clone();

        DefectivePixelStep.Apply(F20((5, 4)), image, Context);

        Assert.Equal(144, Get(image, 5, 4, 0));
        for (int k = 1; k < 3; k++)
            Assert.Equal(Mean(Get(image, 4, 4, k), Get(image, 6, 4, k), Get(image, 5, 3, k), Get(image, 5, 5, k)), Get(image, 5, 4, k));
        AssertOthersUnchanged(before, image, (5, 4));
    }

    [Fact]
    public void TC_U_12_PixelWithDefectiveLeftNeighbour_UsesTheNeighboursAboveAndBelow()
    {
        var image = Image();
        Set(image, 5, 4, Marker);
        Set(image, 4, 4, Marker);
        var before = (ushort[])image.Data.Clone();

        DefectivePixelStep.Apply(F20((5, 4), (4, 4)), image, Context);

        for (int k = 0; k < 3; k++)
        {
            // Both have a defective neighbour to the left or right, so both take above and below in the first pass.
            Assert.Equal(Mean(before[(3 * Width + 5) * 3 + k], before[(5 * Width + 5) * 3 + k]), Get(image, 5, 4, k));
            Assert.Equal(Mean(before[(3 * Width + 4) * 3 + k], before[(5 * Width + 4) * 3 + k]), Get(image, 4, 4, k));
        }
        AssertOthersUnchanged(before, image, (5, 4), (4, 4));
    }

    [Fact]
    public void TC_U_12_PixelWithDefectiveNeighboursLeftAndAbove_IsReplacedInTheSecondPassFromAllFour()
    {
        var image = Image();
        foreach (var (x, y) in new[] { (5, 4), (4, 4), (5, 3) }) Set(image, x, y, Marker);
        var before = (ushort[])image.Data.Clone();
        int B(int x, int y, int k) => before[(y * Width + x) * 3 + k];

        DefectivePixelStep.Apply(F20((5, 4), (4, 4), (5, 3)), image, Context);

        for (int k = 0; k < 3; k++)
        {
            // First pass: the left neighbour takes above and below, the upper one left and right.
            ushort left = Mean(B(4, 3, k), B(4, 5, k));
            ushort above = Mean(B(4, 3, k), B(6, 3, k));
            Assert.Equal(left, Get(image, 4, 4, k));
            Assert.Equal(above, Get(image, 5, 3, k));
            // Second pass: the pixel itself from the replaced values and its two good neighbours.
            Assert.Equal(Mean(left, B(6, 4, k), above, B(5, 5, k)), Get(image, 5, 4, k));
        }
        AssertOthersUnchanged(before, image, (5, 4), (4, 4), (5, 3));
    }

    [Fact]
    public void TC_U_12_ClusterThatNeedsSeveralPasses_IsReplacedFromTheOutsideIn()
    {
        // A cross with arms of two pixels around (5, 4): the arms in the first pass, the centre in the second.
        var cross = new[] { (5, 4), (3, 4), (4, 4), (6, 4), (7, 4), (5, 2), (5, 3), (5, 5), (5, 6) };
        var image = Image();
        foreach (var (x, y) in cross) Set(image, x, y, Marker);
        var before = (ushort[])image.Data.Clone();
        int B(int x, int y, int k) => before[(y * Width + x) * 3 + k];

        DefectivePixelStep.Apply(F20(cross), image, Context);

        for (int k = 0; k < 3; k++)
        {
            foreach (int x in new[] { 3, 4, 6, 7 }) Assert.Equal(Mean(B(x, 3, k), B(x, 5, k)), Get(image, x, 4, k));
            foreach (int y in new[] { 2, 3, 5, 6 }) Assert.Equal(Mean(B(4, y, k), B(6, y, k)), Get(image, 5, y, k));
            Assert.Equal(Mean(Get(image, 4, 4, k), Get(image, 6, 4, k), Get(image, 5, 3, k), Get(image, 5, 5, k)), Get(image, 5, 4, k));
        }
        AssertOthersUnchanged(before, image, cross);
    }

    [Fact]
    public void TC_U_12_ClusterWhoseCentreIsReachedOnlyWithTwoNeighbours_IsReplacedAfterAPassWithoutReplacement()
    {
        // A block of 3 x 3 pixels: no pixel has two opposite good neighbours. After a pass without
        // replacement the corners take their two good neighbours, then the edges their left and
        // right (or upper and lower) neighbours, then the centre all four.
        var block = new List<(int X, int Y)>();
        for (int y = 3; y <= 5; y++)
            for (int x = 4; x <= 6; x++) block.Add((x, y));
        var image = Image();
        foreach (var (x, y) in block) Set(image, x, y, Marker);
        var before = (ushort[])image.Data.Clone();
        int B(int x, int y, int k) => before[(y * Width + x) * 3 + k];

        DefectivePixelStep.Apply(F20([.. block]), image, Context);

        for (int k = 0; k < 3; k++)
        {
            ushort topLeft = Mean(B(3, 3, k), B(4, 2, k));
            ushort topRight = Mean(B(7, 3, k), B(6, 2, k));
            ushort bottomLeft = Mean(B(3, 5, k), B(4, 6, k));
            ushort bottomRight = Mean(B(7, 5, k), B(6, 6, k));
            Assert.Equal(topLeft, Get(image, 4, 3, k));
            Assert.Equal(topRight, Get(image, 6, 3, k));
            Assert.Equal(bottomLeft, Get(image, 4, 5, k));
            Assert.Equal(bottomRight, Get(image, 6, 5, k));

            ushort top = Mean(topLeft, topRight), bottom = Mean(bottomLeft, bottomRight);
            ushort left = Mean(topLeft, bottomLeft), right = Mean(topRight, bottomRight);
            Assert.Equal(top, Get(image, 5, 3, k));
            Assert.Equal(bottom, Get(image, 5, 5, k));
            Assert.Equal(left, Get(image, 4, 4, k));
            Assert.Equal(right, Get(image, 6, 4, k));

            Assert.Equal(Mean(left, right, top, bottom), Get(image, 5, 4, k));
        }
        AssertOthersUnchanged(before, image, [.. block]);
    }

    [Fact]
    public void TC_U_12_PixelsWithoutUsableNeighbours_KeepTheirValues()
    {
        // A single row: pixels 1 to 3 are listed; 1 and 3 have one good neighbour, 2 none.
        var row = Image(width: 5, height: 1);
        var rowBefore = (ushort[])row.Data.Clone();
        DefectivePixelStep.Apply(F20((1, 0), (2, 0), (3, 0)), row, Context);
        Assert.Equal(rowBefore, row.Data);

        // Every pixel of an image listed.
        var all = Image(width: 3, height: 3);
        var allBefore = (ushort[])all.Data.Clone();
        DefectivePixelStep.Apply(F20([.. Enumerable.Range(0, 9).Select(i => (i % 3, i / 3))]), all, Context);
        Assert.Equal(allBefore, all.Data);
    }

    [Fact]
    public void TC_U_12_CornerPixelOfTheImage_IsReplacedFromItsTwoNeighbours()
    {
        // Corner pixel (0, 0) has two good neighbours (right and below), not opposite each other,
        // and is replaced after a pass without replacement.
        var image = Image(width: 4, height: 3);
        Set(image, 0, 0, Marker);
        var before = (ushort[])image.Data.Clone();

        DefectivePixelStep.Apply(F20((0, 0)), image, Context);

        for (int k = 0; k < 3; k++)
            Assert.Equal(Mean(before[3 + k], before[4 * 3 + k]), Get(image, 0, 0, k));
        AssertOthersUnchanged(before, image, (0, 0));
    }

    public static TheoryData<string> ListNames() => ["BadPixels", "BadPixelsF20", "Jpeg_BadClusters", "HighlightPixelsInfo", "BadPixelsChromaF23"];

    [Theory]
    [MemberData(nameof(ListNames))]
    public void TC_U_12_EachList_NamesThePixelsAtItsCoordinates(string list)
    {
        const int width = 16, height = 12;
        // The kept part of the sensor starts at column 20 and row 8; only BadPixels is given in coordinates of the sensor.
        const long keepLeft = 20, keepTop = 8;
        (int X, int Y)[] expected;
        CameraDataMatrix matrix;
        switch (list)
        {
            case "BadPixels":
                expected = [(3, 2), (10, 7), (15, 5)];
                // Column of the sensor in bits 8 to 19, row in bits 20 to 31; the low 8 bits are not used.
                matrix = CameraDataMatrix.FromIntegers([5],
                [
                    ((3 + keepLeft) << 8) | ((2 + keepTop) << 20) | 0x5A,
                    ((10 + keepLeft) << 8) | ((7 + keepTop) << 20),
                    ((15 + keepLeft) << 8) | ((5 + keepTop) << 20),
                    ((10 + keepLeft) << 8) | ((7 + keepTop) << 20),         // listed twice
                    ((5 + keepLeft) << 8) | ((height + keepTop) << 20),     // below the stored image
                ]);
                break;
            case "BadPixelsF20" or "Jpeg_BadClusters":
                expected = [(3, 2), (10, 7)];
                // Row, column and a number that is not used, per pixel; the first dimension is 3.
                matrix = CameraDataMatrix.FromIntegers([3, 3], [2, 3, 999, 7, 10, 999, 4, width, 999]);
                break;
            case "HighlightPixelsInfo":
                // First column 2, first row 1, every 6th column and every 5th row.
                expected = [(2, 1), (8, 1), (14, 1), (2, 6), (8, 6), (14, 6), (2, 11), (8, 11), (14, 11)];
                matrix = CameraDataMatrix.FromIntegers([4], [2, 1, 6, 5]);
                break;
            default: // BadPixelsChromaF23
                expected = [(3, 2), (9, 2), (12, 5)];
                // Row 2: columns 3 and 9, each followed by a number that is not used, ended by 0; row 5: column 12.
                matrix = CameraDataMatrix.FromIntegers([10], [2, 3, 77, 9, 77, 0, 5, 12, 77, 0]);
                break;
        }
        var cameraData = new CameraData
        {
            Matrices = new Dictionary<string, CameraDataMatrix>
            {
                [list] = matrix,
                ["KeepImageArea"] = CameraDataMatrix.FromIntegers([4], [keepLeft, keepTop, keepLeft + width - 1, keepTop + height - 1]),
            },
        };
        var image = Ramp(width, height);
        foreach (var (x, y) in expected) Set(image, x, y, Marker);

        DefectivePixelStep.Apply(cameraData, image, Context);

        // The mean of neighbours of a linear ramp is the value of the pixel: every marked pixel was replaced.
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                for (int k = 0; k < 3; k++)
                    Assert.True(Ramp(x, y, k) == Get(image, x, y, k), $"Pixel ({x},{y}) layer {k}: {Get(image, x, y, k)}.");
    }

    [Fact]
    public void BadPixelsWithoutKeepImageArea_AreNotUsed()
    {
        var image = Image();
        Set(image, 3, 2, Marker);
        var before = (ushort[])image.Data.Clone();
        var cameraData = new CameraData
        {
            Matrices = new Dictionary<string, CameraDataMatrix>
            {
                ["BadPixels"] = CameraDataMatrix.FromIntegers([1], [(3 << 8) | (2 << 20)]),
            },
        };

        DefectivePixelStep.Apply(cameraData, image, Context);

        Assert.Equal(before, image.Data);
    }

    [Fact]
    public void TC_U_05_WithoutListsOfDefectivePixels_TheImageIsUnchangedAndThereIsNoNote()
    {
        var image = Image();
        var before = (ushort[])image.Data.Clone();
        var context = Context;

        DefectivePixelStep.Apply(new CameraData(), image, context);

        Assert.Equal(before, image.Data);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void Cancelled_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var image = Image();
        Set(image, 5, 4, Marker);

        Assert.ThrowsAny<OperationCanceledException>(() =>
            DefectivePixelStep.Apply(F20((5, 4)), image, new StepContext(cancellation.Token)));
    }
}
