using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;
using static MerrillConverter.Core.Tests.Processing.BorderCorrectionTestData;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>
/// The border correction tables from the calibration sets (WP-3.3;
/// SRS-PRC-011, SRS-PRC-012, SRS-PRC-014).
/// </summary>
/// <remarks>
/// Sets named <c>SpatialGainsProps_&lt;aperture&gt;_&lt;lens position&gt;</c>
/// lie at the point (1 / aperture, lens position); the shot lies at
/// (1 / <c>CaptureAperture</c>, 1 / (1/f - 1/d)) with the focal length f and
/// the focus distance d in millimetres. Weights of exactly 0.5 come out of
/// the floating-point calculation within a few units of the last place,
/// hence the tolerance of the blended values.
/// </remarks>
public class BorderCorrectionStepTests
{
    private const int Exact = 14, Blended = 9;

    private static readonly CalibrationSet F4At32 = CalibrationSet.Create("SpatialGainsProps_4_32", 1);
    private static readonly CalibrationSet F8At32 = CalibrationSet.Create("SpatialGainsProps_8_32", 2);
    private static readonly CalibrationSet F4At48 = CalibrationSet.Create("SpatialGainsProps_4_48", 3);
    private static readonly CalibrationSet F8At48 = CalibrationSet.Create("SpatialGainsProps_8_48", 4);
    private static readonly CalibrationSet[] FourSets = [F4At32, F8At32, F4At48, F8At48];

    // ---- TC-U-16 ----------------------------------------------------------

    [Fact]
    public void TC_U_16_ShotExactlyOnOneSet_GivesTheTablesOfThatSet()
    {
        // Aperture 4, focal length 32 mm, focus distance infinity: lens position 32.
        var context = new StepContext();

        var tables = BorderCorrectionStep.Compute(Camera(FourSets, captureAperture: 4.0), Properties(32), context);

        AssertTables([(F4At32, 1.0)], tables);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void TC_U_16_TableValues_AreMinGainsPlusDeltaTimesTheStoredValue()
    {
        var set = CalibrationSet.Create("SpatialGainsProps_4_32", 7);

        var tables = BorderCorrectionStep.Compute(Camera([set]), Properties(32), new StepContext());

        Assert.NotNull(tables);
        for (int layer = 0; layer < 3; layer++)
        {
            BorderCorrectionTable table = tables.Layers[layer];
            Assert.Equal((CalibrationSet.Rows, CalibrationSet.Columns), (table.Rows, table.Columns));
            for (int j = 0; j < table.Factors.Count; j++)
                Assert.Equal(set.MinGains[layer] + set.Deltas[layer] * set.Stored[layer][j], table.Factors[j], Exact);
        }
    }

    [Fact]
    public void TC_U_16_HalfwayBetweenTwoApertures_GivesTheMeanOfTheirTables()
    {
        // 1 / aperture halfway between 1/4 and 1/8: 0.1875, aperture 5.333...
        var tables = BorderCorrectionStep.Compute(Camera([F4At32, F8At32], captureAperture: 1 / 0.1875), Properties(32), new StepContext());

        AssertTables([(F4At32, 0.5), (F8At32, 0.5)], tables, Blended);
    }

    [Fact]
    public void TC_U_16_HalfwayBetweenTwoFocusDistances_GivesTheMeanOfTheirTables()
    {
        // Focal length 32 mm, focus distance 160 mm: lens position 1 / (1/32 - 1/160) = 40, halfway between 32 and 48.
        var tables = BorderCorrectionStep.Compute(Camera([F4At32, F4At48], objectDistanceCentimetres: 16), Properties(32), new StepContext());

        AssertTables([(F4At32, 0.5), (F4At48, 0.5)], tables, Blended);
    }

    // Sets that do not surround the shot as a complete grid have weights that
    // do not add up to 1; the image would become brighter or darker as a whole.
    [Fact]
    public void TC_U_16_IncompleteGridOfSets_GivesNoTablesAndTheNote()
    {
        double distance = FocusDistanceCentimetres(32, 44);
        CalibrationSet[][] incomplete =
        [
            [F4At32, F8At48], [F8At32, F4At48],
            [F8At32, F4At48, F8At48], [F4At32, F4At48, F8At48], [F4At32, F8At32, F8At48], [F4At32, F8At32, F4At48],
        ];
        foreach (CalibrationSet[] sets in incomplete)
        {
            var context = new StepContext();

            var tables = BorderCorrectionStep.Compute(Camera(sets, captureAperture: 1 / 0.15625, objectDistanceCentimetres: distance), Properties(32), context);

            Assert.Null(tables);
            Assert.Equal([NoteCode.BorderCorrectionNotAvailable], context.Notes);
        }
    }

    [Fact]
    public void TC_U_16_BetweenFourSets_GivesTheBilinearBlend()
    {
        // 1 / aperture a quarter of the way from 1/8 to 1/4 (0.15625), lens position 44 (three quarters from 32 to 48).
        double distance = FocusDistanceCentimetres(32, 44);

        var tables = BorderCorrectionStep.Compute(Camera(FourSets, captureAperture: 1 / 0.15625, objectDistanceCentimetres: distance), Properties(32), new StepContext());

        AssertTables([(F8At32, 0.75 * 0.25), (F4At32, 0.25 * 0.25), (F8At48, 0.75 * 0.75), (F4At48, 0.25 * 0.75)], tables, Blended);
    }

    [Fact]
    public void TC_U_16_ShotOutsideTheRangeOfTheSets_GivesTheTablesOfTheNearestSet()
    {
        // Aperture 16 (1/16 below 1/8) and lens position 60 (beyond 48): the nearest set is aperture 8 at 48.
        double distance = FocusDistanceCentimetres(32, 60);

        var tables = BorderCorrectionStep.Compute(Camera(FourSets, captureAperture: 16, objectDistanceCentimetres: distance), Properties(32), new StepContext());

        AssertTables([(F8At48, 1.0)], tables);
    }

    [Fact]
    public void TC_U_16_WithoutFocalLength_Uses30Millimetres()
    {
        // With 30 mm a focus distance of 90 mm gives the lens position 1 / (1/30 - 1/90) = 45, halfway between 30 and 60.
        CalibrationSet near = CalibrationSet.Create("SpatialGainsProps_4_30", 5), far = CalibrationSet.Create("SpatialGainsProps_4_60", 6);

        var tables = BorderCorrectionStep.Compute(Camera([near, far], objectDistanceCentimetres: 9), Properties(null), new StepContext());

        AssertTables([(near, 0.5), (far, 0.5)], tables, Blended);
    }

    [Fact]
    public void TC_U_16_FocalLengthFromThePropertyList_IsUsed()
    {
        // With 32 mm the focus distance of 90 mm gives 1 / (1/32 - 1/90) = 49.655..., not 45.
        CalibrationSet near = CalibrationSet.Create("SpatialGainsProps_4_30", 5), far = CalibrationSet.Create("SpatialGainsProps_4_60", 6);
        double weightFar = (LensPosition(32, 90) - 30) / 30;

        var tables = BorderCorrectionStep.Compute(Camera([near, far], objectDistanceCentimetres: 9), Properties(32), new StepContext());

        AssertTables([(near, 1 - weightFar), (far, weightFar)], tables, Blended);
    }

    public static TheoryData<long?, double> LensesAndShortestFocusDistances() => new()
    {
        { 1003, 200 },
        { 1004, 280 },
        { 1005, 226 },
        { 1234, 280 },
        { null, 280 },
    };

    /// <summary>
    /// Sets of the DP Merrill cameras: <c>SpatialGain_Fstop</c> holds the
    /// apertures, a set name holds the index of its aperture and INF
    /// (infinity) or MOD (shortest focus distance). The shot lies halfway
    /// between the lens positions of INF and MOD of the expected shortest
    /// focus distance, so it blends both sets equally only with that distance.
    /// </summary>
    [Theory]
    [MemberData(nameof(LensesAndShortestFocusDistances))]
    public void TC_U_16_LensInformation_GivesTheShortestFocusDistance(long? lensInformation, double shortestFocusDistance)
    {
        const double FocalLength = 32;
        CalibrationSet f8Infinity = CalibrationSet.Create("SpatialGainsProps_0_INF", 1), f8Shortest = CalibrationSet.Create("SpatialGainsProps_0_MOD", 2);
        CalibrationSet f4Infinity = CalibrationSet.Create("SpatialGainsProps_1_INF", 3), f4Shortest = CalibrationSet.Create("SpatialGainsProps_1_MOD", 4);
        double halfway = (FocalLength + LensPosition(FocalLength, shortestFocusDistance)) / 2;
        CameraData camera = Camera([f8Infinity, f8Shortest, f4Infinity, f4Shortest], captureAperture: 4,
            objectDistanceCentimetres: FocusDistanceCentimetres(FocalLength, halfway), lensInformation: lensInformation, apertures: [8.0, 4.0]);

        var tables = BorderCorrectionStep.Compute(camera, Properties(FocalLength), new StepContext());

        AssertTables([(f4Infinity, 0.5), (f4Shortest, 0.5)], tables, Blended);
    }

    [Fact]
    public void Compute_SetsWithApertureIndex_UseTheApertureOfThatIndexAndInfinityForInf()
    {
        // Aperture 8 (index 0) at focus distance infinity: exactly the set 0_INF.
        CalibrationSet f8Infinity = CalibrationSet.Create("SpatialGainsProps_0_INF", 1), f8Shortest = CalibrationSet.Create("SpatialGainsProps_0_MOD", 2);
        CalibrationSet f4Infinity = CalibrationSet.Create("SpatialGainsProps_1_INF", 3);
        CameraData camera = Camera([f8Infinity, f8Shortest, f4Infinity], captureAperture: 8, apertures: [8.0, 4.0]);

        var tables = BorderCorrectionStep.Compute(camera, Properties(32), new StepContext());

        AssertTables([(f8Infinity, 1.0)], tables);
    }

    [Fact]
    public void Compute_DoesNotUseAListThatIncludeBlocksDoesNotName()
    {
        // The nearest set is in the camera data but not named in IncludeBlocks.
        CameraData camera = Camera([F8At32], captureAperture: 4, change: (lists, matrices) =>
        {
            lists[F4At32.Name] = F4At32.Entries();
            for (int layer = 0; layer < 3; layer++)
                matrices[F4At32.MatrixName(layer)] = CameraDataMatrix.FromIntegers([CalibrationSet.Rows, CalibrationSet.Columns], F4At32.Stored[layer]);
        });

        var tables = BorderCorrectionStep.Compute(camera, Properties(32), new StepContext());

        AssertTables([(F8At32, 1.0)], tables);
    }

    // ---- SRS-PRC-014: data missing -----------------------------------------

    public static TheoryData<string> MissingData() =>
    [
        "CaptureAperture", "IncludeBlocks", "calibration set", "GainsTableB", "table matrix", "MinGainsG", "DeltaR",
        "float table", "one-dimensional table", "tables of different size",
    ];

    [Theory]
    [MemberData(nameof(MissingData))]
    public void Compute_DataMissing_ReturnsNoTablesWithTheNote(string missing)
    {
        // The shot lies amid the four sets, so that all four are blended.
        CameraData camera = Camera(FourSets, captureAperture: missing == "CaptureAperture" ? null : 1 / 0.1875,
            objectDistanceCentimetres: FocusDistanceCentimetres(32, 40), change: (lists, matrices) =>
            {
                switch (missing)
                {
                    case "IncludeBlocks": lists.Remove("IncludeBlocks"); break;
                    case "calibration set":
                        foreach (CalibrationSet set in FourSets) lists.Remove(set.Name);
                        break;
                    case "GainsTableB": lists[F8At48.Name] = Without(F8At48.Entries(), "GainsTableB"); break;
                    case "table matrix": matrices.Remove(F4At32.MatrixName(1)); break;
                    case "MinGainsG": lists[F4At48.Name] = Without(F4At48.Entries(), "MinGainsG"); break;
                    case "DeltaR": lists[F8At32.Name] = Without(F8At32.Entries(), "DeltaR"); break;
                    case "float table": matrices[F4At32.MatrixName(0)] = CameraDataMatrix.FromFloats([2, 3], [1, 1, 1, 1, 1, 1]); break;
                    case "one-dimensional table": matrices[F4At32.MatrixName(2)] = CameraDataMatrix.FromIntegers([6], [1, 2, 3, 4, 5, 6]); break;
                    case "tables of different size": matrices[F8At48.MatrixName(1)] = CameraDataMatrix.FromIntegers([3, 2], [1, 2, 3, 4, 5, 6]); break;
                }
            });
        var context = new StepContext();

        var tables = BorderCorrectionStep.Compute(camera, Properties(32), context);

        Assert.Null(tables);
        Assert.Equal([NoteCode.BorderCorrectionNotAvailable], context.Notes);
    }

    // A table with fewer than 2 points in a direction cannot span the image:
    // it counts as incomplete (decision of the project owner). All tables of
    // all sets have that size, so that they do not differ in size.
    [Theory]
    [InlineData(1, 4)]
    [InlineData(4, 1)]
    [InlineData(1, 1)]
    public void Compute_TablesWithFewerThanTwoPointsInADirection_ReturnsNoTablesWithTheNote(int rows, int columns)
    {
        CameraData camera = Camera(FourSets, captureAperture: 4.0, change: (_, matrices) =>
        {
            foreach (CalibrationSet set in FourSets)
                for (int layer = 0; layer < 3; layer++)
                    matrices[set.MatrixName(layer)] = CameraDataMatrix.FromIntegers([rows, columns], [.. Enumerable.Repeat(100L, rows * columns)]);
        });
        var context = new StepContext();

        var tables = BorderCorrectionStep.Compute(camera, Properties(32), context);

        Assert.Null(tables);
        Assert.Equal([NoteCode.BorderCorrectionNotAvailable], context.Notes);
    }

    [Fact]
    public void Compute_IncompleteSetThatIsNotSelected_DoesNotMatter()
    {
        // The set of aperture 8 at 48 lacks a table but lies in no quadrant as the nearest set.
        CalibrationSet broken = CalibrationSet.Create("SpatialGainsProps_8_49", 9);
        var context = new StepContext();
        CameraData camera = Camera([.. FourSets, broken], change: (lists, _) => lists[broken.Name] = Without(broken.Entries(), "GainsTableR"));

        var tables = BorderCorrectionStep.Compute(camera, Properties(32), context);

        AssertTables([(F4At32, 1.0)], tables);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void Compute_Cancelled_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            BorderCorrectionStep.Compute(Camera(FourSets), Properties(32), new StepContext(cancellation.Token)));
    }

    private static PropertyList Without(PropertyList list, string name) =>
        new(list.Names.Where(entry => entry != name).Select(entry => new KeyValuePair<string, string>(entry, list[entry]!)));

    /// <summary>Asserts that each layer table is the weighted sum of the tables of the given sets.</summary>
    private static void AssertTables((CalibrationSet Set, double Weight)[] blend, BorderCorrectionTables? tables, int precision = Exact)
    {
        Assert.NotNull(tables);
        for (int layer = 0; layer < 3; layer++)
        {
            BorderCorrectionTable table = tables.Layers[layer];
            Assert.Equal((CalibrationSet.Rows, CalibrationSet.Columns), (table.Rows, table.Columns));
            for (int j = 0; j < table.Factors.Count; j++)
            {
                double expected = blend.Sum(part => part.Weight * part.Set.Table(layer)[j]);
                Assert.Equal(expected, table.Factors[j], precision);
            }
        }
    }
}
