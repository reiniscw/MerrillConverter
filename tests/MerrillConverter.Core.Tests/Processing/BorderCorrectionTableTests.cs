using MerrillConverter.Core.Processing;
using Xunit;

namespace MerrillConverter.Core.Tests.Processing;

/// <summary>The border correction tables and their interpolation (WP-2.7; SRS-PRC-013).</summary>
public class BorderCorrectionTableTests
{
    // 3 rows x 4 columns; point (row, column) has the factor 1 + row / 10 + column / 100,
    // except that the corners hold values of their own.
    private static readonly double[] Factors =
    [
        0.90, 1.01, 1.02, 1.30,
        1.10, 1.11, 1.12, 1.13,
        1.60, 1.21, 1.22, 2.00,
    ];

    private static BorderCorrectionTable CreateTable() => new(3, 4, Factors);

    [Fact]
    public void TC_U_17_AtThePoints_GivesTheirFactors()
    {
        var table = CreateTable();

        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 4; column++)
                Assert.Equal(Factors[row * 4 + column], table.Interpolate(column / 3.0, row / 2.0), 12);
    }

    [Fact]
    public void TC_U_17_AtTheCornersOfTheStoredImage_GivesTheCornerPoints()
    {
        var table = CreateTable();

        Assert.Equal(0.90, table.Interpolate(0, 0), 12);
        Assert.Equal(1.30, table.Interpolate(1, 0), 12);
        Assert.Equal(1.60, table.Interpolate(0, 1), 12);
        Assert.Equal(2.00, table.Interpolate(1, 1), 12);
    }

    [Fact]
    public void TC_U_17_BetweenThePoints_InterpolatesLinearlyInBothDirections()
    {
        var table = CreateTable();

        // A third of the way from column 0 to 1 in row 1: 1.10 + (1.11 - 1.10) / 3.
        Assert.Equal(1.10 + 0.01 / 3, table.Interpolate(1 / 9.0, 0.5), 12);

        // Halfway between rows 0 and 1 in column 2: (1.02 + 1.12) / 2.
        Assert.Equal(1.07, table.Interpolate(2 / 3.0, 0.25), 12);

        // In the middle of the four points of the top left cell: their mean.
        Assert.Equal((0.90 + 1.01 + 1.10 + 1.11) / 4, table.Interpolate(1 / 6.0, 0.25), 12);

        // A quarter to the right and three quarters down in the bottom right cell:
        // top edge 1.12 + 0.25 * (1.13 - 1.12), bottom edge 1.22 + 0.25 * (2.00 - 1.22).
        double top = 1.12 + 0.25 * 0.01, bottom = 1.22 + 0.25 * 0.78;
        Assert.Equal(top + 0.75 * (bottom - top), table.Interpolate((2 + 0.25) / 3, (1 + 0.75) / 2), 12);
    }

    [Fact]
    public void TC_U_17_CornerPixelsOfTheStoredImage_LieHalfAPixelInside()
    {
        // The table spans the whole stored image; the centre of the top left
        // pixel of a 100 x 50 image lies at (0.5 / 100, 0.5 / 50).
        var table = CreateTable();
        const int Width = 100, Height = 50;

        double x = 0.5 / Width * 3, y = 0.5 / Height * 2;   // positions in units of the point spacing
        double top = 0.90 + x * (1.01 - 0.90), bottom = 1.10 + x * (1.11 - 1.10);
        Assert.Equal(top + y * (bottom - top), table.Interpolate(0.5 / Width, 0.5 / Height), 12);

        double right = 1.30 + (1 - (Width - 0.5) / Width) * 3 * (1.02 - 1.30);
        Assert.Equal(right, table.Interpolate((Width - 0.5) / Width, 0), 12);
    }

    [Fact]
    public void Interpolate_OutsideTheStoredImage_GivesTheNearestEdge()
    {
        var table = CreateTable();

        Assert.Equal(0.90, table.Interpolate(-0.5, -1), 12);
        Assert.Equal(2.00, table.Interpolate(1.5, 2), 12);
        Assert.Equal(1.02, table.Interpolate(2 / 3.0, -0.25), 12);
        Assert.Equal(1.21, table.Interpolate(1 / 3.0, 7), 12);
    }

    [Fact]
    public void Indexer_GivesThePointRowByRow()
    {
        var table = CreateTable();

        Assert.Equal((3, 4), (table.Rows, table.Columns));
        Assert.Equal(1.12, table[1, 2]);
        Assert.Equal(Factors, table.Factors);
        Assert.Throws<ArgumentOutOfRangeException>(() => table[3, 0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => table[0, -1]);
    }

    [Fact]
    public void Constructor_CopiesTheFactors()
    {
        double[] factors = [1, 2, 3, 4];
        var table = new BorderCorrectionTable(2, 2, factors);

        factors[0] = 99;

        Assert.Equal(1, table[0, 0]);
    }

    [Fact]
    public void Constructor_WrongNumberOfPoints_Throws()
    {
        Assert.Throws<ArgumentException>(() => new BorderCorrectionTable(2, 3, [1, 2, 3, 4, 5]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BorderCorrectionTable(1, 3, [1, 2, 3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BorderCorrectionTable(3, 1, [1, 2, 3]));
    }

    [Fact]
    public void Tables_NeedExactlyThreeLayers()
    {
        var table = new BorderCorrectionTable(2, 2, [1, 1, 1, 1]);
        var other = new BorderCorrectionTable(3, 2, [1, 1, 1, 1, 1, 1]);

        var tables = new BorderCorrectionTables([table, other, table]);

        Assert.Same(other, tables.Layers[1]);
        Assert.Throws<ArgumentException>(() => new BorderCorrectionTables([table, table]));
        Assert.Throws<ArgumentException>(() => new BorderCorrectionTables([table, null!, table]));
    }
}
