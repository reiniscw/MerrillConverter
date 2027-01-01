using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>Saturated pixels (WP-3.2, SRS-PRC-009, SRS-PRC-010).</summary>
public class SaturatedPixelStepTests
{
    private const int Width = 6, Height = 4;
    private const int White = 4095;

    // Black level 95: the limit is 95 + 0.9 * (4095 - 95) = 3695.
    private const ushort AtLimit = 3695, BelowLimit = 3694;

    private static readonly BlackAndWhiteLevel Levels = new([95, 95, 95], [White, White, White]);

    private static StepContext Context => new(TestContext.Current.CancellationToken);

    private static CameraData Lists(params (string Name, long[] Values)[] lists) => new()
    {
        Matrices = lists.ToDictionary(list => list.Name, list => CameraDataMatrix.FromIntegers([list.Values.Length], list.Values)),
    };

    /// <summary>An image in which every value of every layer lies at or above the limit: 3700 + position.</summary>
    private static RawImage BrightImage()
    {
        var image = new RawImage(Width, Height);
        for (int i = 0; i < image.Data.Length; i++) image.Data[i] = (ushort)(3700 + i / 3);
        return image;
    }

    /// <summary>Asserts that exactly the given positions (counted row by row) of a layer are at the white level.</summary>
    private static void AssertSaturated(ushort[] before, RawImage after, int layer, params int[] positions)
    {
        for (int position = 0; position < Width * Height; position++)
        {
            int index = position * 3 + layer;
            ushort expected = positions.Contains(position) ? (ushort)White : before[index];
            Assert.True(expected == after.Data[index], $"Layer {layer}, position {position}: expected {expected}, found {after.Data[index]}.");
        }
    }

    [Fact]
    public void TC_U_15_ListsThatSkipPixelsAndRunAcrossTheEndOfARow_SetExactlyTheListedPixelsOfEachLayer()
    {
        var image = BrightImage();
        var before = (ushort[])image.Data.Clone();
        var cameraData = Lists(
            // First layer: skip 2, mark 3 (positions 2-4); skip 5, mark 2 (positions 10, 11).
            ("SatMapR", [2, 3, 5, 2]),
            // Second layer: skip 4, mark 4: positions 4-7, across the end of the first row.
            ("SatMapG", [4, 4]),
            // Third layer: mark 1 at the start; skip 20, mark 10: only 21-23 lie in the image;
            // a last number without its partner is not used.
            ("SatMapB", [0, 1, 20, 10, 1]));

        SaturatedPixelStep.Apply(cameraData, image, Levels, Context);

        AssertSaturated(before, image, 0, 2, 3, 4, 10, 11);
        AssertSaturated(before, image, 1, 4, 5, 6, 7);
        AssertSaturated(before, image, 2, 0, 21, 22, 23);
    }

    [Fact]
    public void TC_U_15_ListedPixelsJustBelowTheLimit_AreLeftAsTheyAre()
    {
        var image = BrightImage();
        image.Data[1 * 3] = BelowLimit;      // position 1, first layer
        image.Data[2 * 3] = AtLimit;         // position 2, first layer
        image.Data[8 * 3 + 1] = BelowLimit;  // position 8, second layer
        image.Data[9 * 3 + 1] = AtLimit;     // position 9, second layer
        image.Data[5 * 3 + 2] = 0;           // position 5, third layer: far below
        var before = (ushort[])image.Data.Clone();
        var cameraData = Lists(("SatMapR", [1, 2]), ("SatMapG", [8, 2]), ("SatMapB", [5, 2]));

        SaturatedPixelStep.Apply(cameraData, image, Levels, Context);

        AssertSaturated(before, image, 0, 2);
        AssertSaturated(before, image, 1, 9);
        AssertSaturated(before, image, 2, 6);
    }

    [Fact]
    public void TC_U_15_TheLimitAndTheWhiteLevel_AreThoseOfTheLayer()
    {
        // The second layer has another black and white level: limit 1000 + 0.9 * (2000 - 1000) = 1900.
        var levels = new BlackAndWhiteLevel([95, 1000, 95], [White, 2000, White]);
        var image = BrightImage();
        image.Data[0 * 3 + 1] = 1899;
        image.Data[1 * 3 + 1] = 1900;
        var before = (ushort[])image.Data.Clone();

        SaturatedPixelStep.Apply(Lists(("SatMapG", [0, 2])), image, levels, Context);

        Assert.Equal(1899, image.Data[0 * 3 + 1]);
        Assert.Equal(2000, image.Data[1 * 3 + 1]);
        for (int i = 0; i < image.Data.Length; i++)
            if (i != 1 * 3 + 1) Assert.Equal(before[i], image.Data[i]);
    }

    [Fact]
    public void TC_U_05_WithoutListsOfSaturatedPixels_TheImageIsUnchangedAndThereIsNoNote()
    {
        var image = BrightImage();
        var before = (ushort[])image.Data.Clone();
        var context = Context;

        SaturatedPixelStep.Apply(new CameraData(), image, Levels, context);
        DefectivePixelStep.Apply(new CameraData(), image, context);

        Assert.Equal(before, image.Data);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void Cancelled_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() =>
            SaturatedPixelStep.Apply(Lists(("SatMapR", [0, 1])), BrightImage(), Levels, new StepContext(cancellation.Token)));
    }
}
