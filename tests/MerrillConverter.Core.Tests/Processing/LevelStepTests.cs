using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>Black level, white level and active area (WP-2.2).</summary>
public class LevelStepTests
{
    // A stored image of 20 x 12 pixels; the kept part of the sensor starts at
    // column 100 and row 50, so the areas are given in coordinates that differ
    // from the positions in the image.
    private const int Width = 20, Height = 12;
    private static readonly long[] Keep = [100, 50, 119, 61];

    private static readonly long[] DarkTop = [104, 50, 115, 51];        // image columns 4-15, rows 0-1
    private static readonly long[] DarkBottom = [104, 60, 115, 61];     // image columns 4-15, rows 10-11
    private static readonly long[] DarkColumns = [101, 102, 117, 118];  // left: image columns 1-2; right: 17-18

    private static StepContext Context => new(TestContext.Current.CancellationToken);

    private static CameraData Data(params (string Name, long[] Values)[] matrices) => new()
    {
        Matrices = matrices.ToDictionary(m => m.Name, m => CameraDataMatrix.FromIntegers([m.Values.Length], m.Values)),
    };

    private static CameraData DarkAreaData(bool top = true, bool bottom = true, bool columns = true, bool keep = true)
    {
        var matrices = new List<(string, long[])> { ("ImageDepth", [12]) };
        if (keep) matrices.Add(("KeepImageArea", Keep));
        if (top) matrices.Add(("DarkShieldTop", DarkTop));
        if (bottom) matrices.Add(("DarkShieldBottom", DarkBottom));
        if (columns) matrices.Add(("DarkShieldColRange", DarkColumns));
        return Data([.. matrices]);
    }

    /// <summary>
    /// An image whose top area holds 10, bottom area 20, left columns 31 and
    /// right columns 4000 in the first layer (plus 1 and 2 in the others); all
    /// other pixels hold 1000.
    /// </summary>
    private static RawImage DarkAreaImage()
    {
        var image = new RawImage(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int value = x is 1 or 2 ? 31
                    : x is 17 or 18 ? 4000
                    : x is >= 4 and <= 15 && y is 0 or 1 ? 10
                    : x is >= 4 and <= 15 && y is 10 or 11 ? 20
                    : 1000;
                for (int k = 0; k < 3; k++) image.Data[(y * Width + x) * 3 + k] = (ushort)(value + k);
            }
        return image;
    }

    [Fact]
    public void TC_U_10_BlackLevel_IsTheUnroundedMeanOfTopBottomAndLeftArea()
    {
        var levels = LevelStep.Determine(DarkAreaData(), DarkAreaImage(), Context);

        // 24 pixels in each area: (24 * 10 + 24 * 20 + 24 * 31) / 72, plus 1 and 2 in the other layers.
        double expected = (10 + 20 + 31) / 3.0;
        Assert.Equal(expected, levels.BlackLevel[0], 1e-12);
        Assert.Equal(expected + 1, levels.BlackLevel[1], 1e-12);
        Assert.Equal(expected + 2, levels.BlackLevel[2], 1e-12);
        Assert.NotEqual(Math.Round(expected), levels.BlackLevel[0]);
    }

    [Fact]
    public void TC_U_10_BlackLevel_RightColumnRangeHasNoInfluence()
    {
        var image = DarkAreaImage();
        var before = LevelStep.Determine(DarkAreaData(), image, Context).BlackLevel.ToArray();

        for (int y = 0; y < Height; y++)
            foreach (int x in new[] { 17, 18 })
                for (int k = 0; k < 3; k++) image.Data[(y * Width + x) * 3 + k] = 60000;

        Assert.Equal(before, LevelStep.Determine(DarkAreaData(), image, Context).BlackLevel);
    }

    [Fact]
    public void TC_U_10_BlackLevel_AreasOfALowerResolution_AreScaledWithKeepImageArea()
    {
        // The kept part of the sensor is twice the size of the stored image.
        var data = Data(("ImageDepth", [12]), ("KeepImageArea", [0, 0, 39, 23]), ("DarkShieldTop", [8, 0, 31, 3]));
        var image = new RawImage(Width, Height);
        Array.Fill(image.Data, (ushort)1000);
        for (int y = 0; y < 2; y++)
            for (int x = 4; x < 16; x++)
                for (int k = 0; k < 3; k++) image.Data[(y * Width + x) * 3 + k] = (ushort)(10 * x + k);

        var levels = LevelStep.Determine(data, image, Context);

        // Columns 4 to 15 hold 40 to 150 in steps of 10: mean 95.
        Assert.Equal([95.0, 96.0, 97.0], levels.BlackLevel);
    }

    [Fact]
    public void BlackLevel_AreaThatIsMissingOrOutsideTheImage_IsLeftOut()
    {
        Assert.Equal(31.0, LevelStep.Determine(DarkAreaData(top: false, bottom: false), DarkAreaImage(), Context).BlackLevel[0], 1e-12);
        Assert.Equal(15.0, LevelStep.Determine(DarkAreaData(columns: false), DarkAreaImage(), Context).BlackLevel[0], 1e-12);

        var outside = Data(("ImageDepth", [12]), ("KeepImageArea", Keep), ("DarkShieldTop", [0, 0, 99, 49]), ("DarkShieldBottom", DarkBottom));
        Assert.Equal(20.0, LevelStep.Determine(outside, DarkAreaImage(), Context).BlackLevel[0], 1e-12);
    }

    [Fact]
    public void BlackLevel_AreasPartlyOutsideTheKeptPart_AreCut()
    {
        // The top area reaches beyond the kept part on the left and at the top.
        var data = Data(("ImageDepth", [12]), ("KeepImageArea", Keep), ("DarkShieldTop", [90, 40, 115, 51]));
        var image = DarkAreaImage();

        // Columns 0 to 15 of rows 0 and 1; per row 12 pixels with 10, 2 with 31 and 2 with 1000.
        Assert.Equal((12 * 10 + 2 * 31 + 2 * 1000) / 16.0, LevelStep.Determine(data, image, Context).BlackLevel[0], 1e-12);
    }

    [Fact]
    public void BlackLevel_WithoutAnyArea_FailsWithBlackLevelAreasMissing()
    {
        var exception = Assert.Throws<ConversionException>(() =>
            LevelStep.Determine(DarkAreaData(top: false, bottom: false, columns: false), DarkAreaImage(), Context));
        Assert.Equal(CauseCode.BlackLevelAreasMissing, exception.Cause);

        // Only the right column range: not used.
        var rightOnly = Data(("ImageDepth", [12]), ("KeepImageArea", Keep), ("DarkShieldColRange", [0, 0, 117, 118]));
        exception = Assert.Throws<ConversionException>(() => LevelStep.Determine(rightOnly, DarkAreaImage(), Context));
        Assert.Equal(CauseCode.BlackLevelAreasMissing, exception.Cause);
    }

    [Fact]
    public void BlackLevel_WithoutKeepImageArea_FailsWithActiveAreaMissing()
    {
        var exception = Assert.Throws<ConversionException>(() => LevelStep.Determine(DarkAreaData(keep: false), DarkAreaImage(), Context));
        Assert.Equal(CauseCode.ActiveAreaMissing, exception.Cause);
    }

    [Fact]
    public void BlackLevel_Cancelled_ThrowsOperationCanceledException()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            LevelStep.Determine(DarkAreaData(), DarkAreaImage(), new StepContext(cancellation.Token)));
    }

    [Fact]
    public void TC_U_11_WhiteLevel_FromImageDepth()
    {
        var levels = LevelStep.Determine(DarkAreaData(), DarkAreaImage(), Context);
        Assert.Equal([4095, 4095, 4095], levels.WhiteLevel);

        // ImageDepth takes precedence over RawSaturationLevel.
        var both = Data(("KeepImageArea", Keep), ("DarkShieldTop", DarkTop), ("ImageDepth", [14]), ("RawSaturationLevel", [3000, 3100, 3200]));
        Assert.Equal([16383, 16383, 16383], LevelStep.Determine(both, DarkAreaImage(), Context).WhiteLevel);
    }

    [Fact]
    public void TC_U_11_WhiteLevel_WithoutImageDepth_IsRawSaturationLevel()
    {
        var data = Data(("KeepImageArea", Keep), ("DarkShieldTop", DarkTop), ("RawSaturationLevel", [3000, 3100, 3200]));
        Assert.Equal([3000, 3100, 3200], LevelStep.Determine(data, DarkAreaImage(), Context).WhiteLevel);
    }

    [Fact]
    public void WhiteLevel_Missing_FailsWithWhiteLevelMissing()
    {
        var withoutBoth = Data(("KeepImageArea", Keep), ("DarkShieldTop", DarkTop));
        var unusable = Data(("KeepImageArea", Keep), ("DarkShieldTop", DarkTop), ("ImageDepth", [17]), ("RawSaturationLevel", [3000, 0, 3200]));

        foreach (var data in new[] { withoutBoth, unusable })
        {
            var exception = Assert.Throws<ConversionException>(() => LevelStep.Determine(data, DarkAreaImage(), Context));
            Assert.Equal(CauseCode.WhiteLevelMissing, exception.Cause);
        }
    }

    [Fact]
    public void ActiveArea_IsActiveImageAreaInPositionsOfTheStoredImage()
    {
        var data = Data(("KeepImageArea", Keep), ("ActiveImageArea", [102, 51, 117, 59]));

        var area = ActiveAreaStep.Determine(data, new RawImage(Width, Height), Context);

        Assert.Equal(new PixelRectangle(2, 1, 18, 10), area);
        Assert.Equal((16, 9), (area.Width, area.Height));
    }

    [Fact]
    public void ActiveArea_InFullResolution_AsInTheFilesOfTheMerrillCameras()
    {
        var data = Data(("KeepImageArea", [0, 0, 4927, 3263]), ("ActiveImageArea", [64, 36, 4767, 3171]));

        var area = ActiveAreaStep.Determine(data, new RawImage(4928, 3264), Context);

        Assert.Equal(new PixelRectangle(64, 36, 4768, 3172), area);
        Assert.Equal((4704, 3136), (area.Width, area.Height));
    }

    [Fact]
    public void ActiveArea_MissingOrNotInTheImage_FailsWithActiveAreaMissing()
    {
        CameraData[] cases =
        [
            Data(("KeepImageArea", Keep)),
            Data(("ActiveImageArea", [102, 51, 117, 59])),
            Data(("KeepImageArea", [119, 50, 100, 61]), ("ActiveImageArea", [102, 51, 117, 59])),
            Data(("KeepImageArea", Keep), ("ActiveImageArea", [0, 0, 99, 49])),
            Data(("KeepImageArea", Keep), ("ActiveImageArea", [102, 51, 117])),
        ];

        foreach (var data in cases)
        {
            var exception = Assert.Throws<ConversionException>(() => ActiveAreaStep.Determine(data, new RawImage(Width, Height), Context));
            Assert.Equal(CauseCode.ActiveAreaMissing, exception.Cause);
        }
    }
}
