namespace MerrillConverter.Core.Processing;

/// <summary>
/// The border correction table of one layer (SRS-PRC-011, SRS-PRC-013): a
/// grid of correction factors that spans the whole stored image. A normalised
/// layer value multiplied by the factor at its position is the
/// border-corrected value.
/// </summary>
/// <remarks>
/// <para>
/// Layout: <see cref="Rows"/> x <see cref="Columns"/> points, row by row from
/// the top left; the factor of point (<c>row</c>, <c>column</c>) lies at
/// <c>row * Columns + column</c>. The factors have no unit (1 = no
/// correction).
/// </para>
/// <para>
/// Positions: the stored image of <c>W</c> x <c>H</c> pixels covers the
/// relative positions 0 to 1 in both directions; 0 is the left (top) edge of
/// the first column (row) and 1 the right (bottom) edge of the last one, so
/// the centre of the pixel in column <c>x</c> and row <c>y</c> lies at
/// <c>((x + 0.5) / W, (y + 0.5) / H)</c>. The points are spread evenly over
/// this range: point (<c>row</c>, <c>column</c>) lies at
/// <c>(column / (Columns - 1), row / (Rows - 1))</c>, the corner points on
/// the corners of the stored image.
/// </para>
/// <para>
/// Between the points the factor is interpolated linearly in both directions
/// (SRS-PRC-013); outside the range 0 to 1 the factor of the nearest edge
/// applies.
/// </para>
/// <para>
/// As a DNG <c>GainMap</c> applied to the active area (left <c>L</c>, top
/// <c>T</c>, <c>AW</c> x <c>AH</c> pixels) the table becomes: area 0, 0,
/// <c>AH</c>, <c>AW</c>; <c>MapPointsV</c> = <see cref="Rows"/>,
/// <c>MapPointsH</c> = <see cref="Columns"/>; <c>MapSpacingV</c> =
/// <c>H / AH / (Rows - 1)</c>, <c>MapSpacingH</c> = <c>W / AW / (Columns - 1)</c>;
/// <c>MapOriginV</c> = <c>-T / AH</c>, <c>MapOriginH</c> = <c>-L / AW</c>;
/// the factors in the order of <see cref="Factors"/> (SRS-DNG-007).
/// </para>
/// </remarks>
public sealed class BorderCorrectionTable
{
    private readonly double[] _factors;

    /// <param name="rows">Number of points from top to bottom, at least 2.</param>
    /// <param name="columns">Number of points from left to right, at least 2.</param>
    /// <param name="factors">The <c>rows * columns</c> factors, row by row.</param>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than 2 points in a direction.</exception>
    /// <exception cref="ArgumentException">The number of factors is not <c>rows * columns</c>.</exception>
    public BorderCorrectionTable(int rows, int columns, IReadOnlyList<double> factors)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 2);
        _factors = ValueCopy.Exactly(factors, checked(rows * columns), nameof(factors));
        Rows = rows;
        Columns = columns;
    }

    /// <summary>Number of points from top to bottom.</summary>
    public int Rows { get; }

    /// <summary>Number of points from left to right.</summary>
    public int Columns { get; }

    /// <summary>The factors of the points, row by row from the top left.</summary>
    public IReadOnlyList<double> Factors => _factors;

    /// <summary>The factor of the point in <paramref name="row"/> and <paramref name="column"/>.</summary>
    public double this[int row, int column]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(row);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Rows);
            ArgumentOutOfRangeException.ThrowIfNegative(column);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(column, Columns);
            return _factors[row * Columns + column];
        }
    }

    /// <summary>
    /// The factor at a position of the stored image, interpolated linearly in
    /// both directions between the four points around it (SRS-PRC-013).
    /// </summary>
    /// <param name="relativeX">Horizontal position: 0 at the left, 1 at the right edge of the stored image.</param>
    /// <param name="relativeY">Vertical position: 0 at the top, 1 at the bottom edge of the stored image.</param>
    public double Interpolate(double relativeX, double relativeY)
    {
        var (row, nextRow, rowFraction) = Locate(relativeY, Rows);
        var (column, nextColumn, columnFraction) = Locate(relativeX, Columns);

        double upper = _factors[row * Columns + column];
        upper += columnFraction * (_factors[row * Columns + nextColumn] - upper);
        double lower = _factors[nextRow * Columns + column];
        lower += columnFraction * (_factors[nextRow * Columns + nextColumn] - lower);
        return upper + rowFraction * (lower - upper);
    }

    /// <summary>
    /// The place of a relative position in one direction: the point before
    /// it, the point behind it and the fraction of the way between them.
    /// </summary>
    internal static (int Point, int NextPoint, double Fraction) Locate(double relativePosition, int points)
    {
        double position = relativePosition * (points - 1);
        int point = Math.Clamp((int)Math.Floor(position), 0, points - 1);
        return (point, Math.Min(point + 1, points - 1), Math.Clamp(position - point, 0, 1));
    }

    /// <summary>The factors of a row of points, from left to right.</summary>
    internal ReadOnlySpan<double> RowFactors(int row) => _factors.AsSpan(row * Columns, Columns);
}
