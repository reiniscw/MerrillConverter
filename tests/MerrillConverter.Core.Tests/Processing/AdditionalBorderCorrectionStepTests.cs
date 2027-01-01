using MerrillConverter.Core.Processing;
using MerrillConverter.Core.X3f;
using Xunit;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>The additional border correction (WP-3.4; SRS-PRC-016 to SRS-PRC-018).</summary>
public class AdditionalBorderCorrectionStepTests
{
    private const int Precision = 14;

    // The constructed value: first row f0, f1 (first layer), second row g0, g1 (third layer).
    private const double F0 = 0.05, F1 = 0.11, G0 = -0.02, G1 = 0.07;

    /// <summary>Tables of 5 x 7 points (centre in row 2, column 3); each layer has values of its own.</summary>
    private static BorderCorrectionTables Tables() => new(
    [.. Enumerable.Range(0, 3).Select(layer =>
        new BorderCorrectionTable(5, 7, [.. Enumerable.Range(0, 35).Select(i => 1.0 + 0.1 * layer + 0.003 * i)]))]);

    private static CameraData Camera(string listEntry = "Sunlight") => new()
    {
        PropertyLists = new Dictionary<string, PropertyList>
        {
            ["WhiteBalanceColorShadingFactor"] = new([new(listEntry, "ShadingOfSunlight"), new("Shade", "ShadingOfShade")]),
        },
        Matrices = new Dictionary<string, CameraDataMatrix>
        {
            ["ShadingOfSunlight"] = CameraDataMatrix.FromFloats([2, 2], [F0, F1, G0, G1]),
            ["ShadingOfShade"] = CameraDataMatrix.FromFloats([2, 2], [0.9, 0.9, 0.9, 0.9]),
        },
    };

    private static X3fHeader Header(string whiteBalance) => new(3, 0, 0, whiteBalance, "Neutral");

    // ---- TC-U-19 ----------------------------------------------------------

    /// <summary>
    /// Points of the 5 x 7 table and their <c>r^2 = (9*dx^2 + 4*dy^2) / 13</c>:
    /// the centre, the middle of each edge and the corners.
    /// </summary>
    public static TheoryData<int, int, double> Points() => new()
    {
        { 2, 3, 0 },            // centre: dx = 0, dy = 0
        { 0, 3, 4.0 / 13 },     // middle of the top edge: dx = 0, dy = -1
        { 4, 3, 4.0 / 13 },     // middle of the bottom edge: dx = 0, dy = 1
        { 2, 0, 9.0 / 13 },     // middle of the left edge: dx = -1, dy = 0
        { 2, 6, 9.0 / 13 },     // middle of the right edge: dx = 1, dy = 0
        { 0, 0, 1 },            // corners: dx = +-1, dy = +-1
        { 0, 6, 1 },
        { 4, 0, 1 },
        { 4, 6, 1 },
        { 1, 4, (9 * (1.0 / 3) * (1.0 / 3) + 4 * 0.25) / 13 }, // dx = 1/3, dy = -1/2
    };

    [Theory]
    [MemberData(nameof(Points))]
    public void TC_U_19_SwitchedOn_MultipliesFirstAndThirdLayerAndLeavesTheSecond(int row, int column, double r2)
    {
        BorderCorrectionTables tables = Tables();
        var context = new StepContext();

        BorderCorrectionTables result = AdditionalBorderCorrectionStep.Apply(tables, Camera(), Header("Sunlight"), true, context);

        Assert.Equal(tables.Layers[0][row, column] * (1 + F1 * r2 + F0 * r2 * r2), result.Layers[0][row, column], Precision);
        Assert.Equal(tables.Layers[1][row, column], result.Layers[1][row, column]);
        Assert.Equal(tables.Layers[2][row, column] * (1 + G1 * r2 + G0 * r2 * r2), result.Layers[2][row, column], Precision);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void TC_U_19_SwitchedOn_KeepsTheSizesAndDoesNotChangeTheInput()
    {
        BorderCorrectionTables tables = Tables();
        double[][] before = [.. tables.Layers.Select(table => table.Factors.ToArray())];

        BorderCorrectionTables result = AdditionalBorderCorrectionStep.Apply(tables, Camera(), Header("Sunlight"), true, new StepContext());

        for (int layer = 0; layer < 3; layer++)
        {
            Assert.Equal((5, 7), (result.Layers[layer].Rows, result.Layers[layer].Columns));
            Assert.Equal(before[layer], tables.Layers[layer].Factors);
        }
    }

    [Fact]
    public void TC_U_19_SwitchedOff_TablesUnchangedAndNoNote()
    {
        BorderCorrectionTables tables = Tables();
        double[][] before = [.. tables.Layers.Select(table => table.Factors.ToArray())];
        var context = new StepContext();

        BorderCorrectionTables result = AdditionalBorderCorrectionStep.Apply(tables, Camera(), Header("Sunlight"), false, context);

        for (int layer = 0; layer < 3; layer++) Assert.Equal(before[layer], result.Layers[layer].Factors);
        Assert.Empty(context.Notes);
    }

    [Fact]
    public void Apply_ValueForAnotherWhiteBalance_IsUsedForThatWhiteBalance()
    {
        // "Shade" has 0.9 everywhere: the corner of the first layer becomes 1 + 0.9 + 0.9 times its value.
        BorderCorrectionTables tables = Tables();

        BorderCorrectionTables result = AdditionalBorderCorrectionStep.Apply(tables, Camera(), Header("Shade"), true, new StepContext());

        Assert.Equal(tables.Layers[0][0, 0] * 2.8, result.Layers[0][0, 0], Precision);
    }

    [Fact]
    public void Apply_DaylightWithoutItsOwnValue_UsesTheValueOfSunlight()
    {
        BorderCorrectionTables tables = Tables();

        BorderCorrectionTables result = AdditionalBorderCorrectionStep.Apply(tables, Camera(), Header("Daylight"), true, new StepContext());

        Assert.Equal(tables.Layers[2][4, 6] * (1 + G1 + G0), result.Layers[2][4, 6], Precision);
    }

    // ---- SRS-PRC-018 -----------------------------------------------------------

    public static TheoryData<string> MissingValues() => ["list", "entry", "matrix", "wrong size"];

    [Theory]
    [MemberData(nameof(MissingValues))]
    public void Apply_SwitchedOnWithoutTheValue_TablesUnchangedWithTheNote(string missing)
    {
        BorderCorrectionTables tables = Tables();
        CameraData camera = missing switch
        {
            "list" => new CameraData(),
            "entry" => Camera(listEntry: "Incandescent"),
            "matrix" => new CameraData { PropertyLists = Camera().PropertyLists },
            _ => new CameraData
            {
                PropertyLists = Camera().PropertyLists,
                Matrices = new Dictionary<string, CameraDataMatrix> { ["ShadingOfSunlight"] = CameraDataMatrix.FromFloats([2], [F0, F1]) },
            },
        };
        var context = new StepContext();

        BorderCorrectionTables result = AdditionalBorderCorrectionStep.Apply(tables, camera, Header("Sunlight"), true, context);

        Assert.Same(tables, result);
        Assert.Equal([NoteCode.AdditionalBorderCorrectionNotAvailable], context.Notes);
    }

    [Fact]
    public void Apply_SwitchedOffWithoutTheValue_NoNote()
    {
        var context = new StepContext();

        AdditionalBorderCorrectionStep.Apply(Tables(), new CameraData(), Header("Sunlight"), false, context);

        Assert.Empty(context.Notes);
    }
}
