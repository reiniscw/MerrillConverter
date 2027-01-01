namespace MerrillConverter.Core.Processing;

/// <summary>
/// The border correction of a layer at the pixels of an area, row by row. It
/// gives exactly the factors of <see cref="BorderCorrectionTable.Interpolate"/>
/// at the centres of the pixels, but computes what is the same for all rows
/// (the position of a column between the points) only once.
/// </summary>
internal sealed class AreaBorderCorrection
{
    private readonly BorderCorrectionTable? _table;
    private readonly PixelRectangle _area;
    private readonly int _imageHeight;
    private readonly ColumnPosition[] _columns;

    internal readonly record struct ColumnPosition(int Column, int NextColumn, double Fraction);

    /// <param name="table">The table of the layer; null without border correction, the factor is then 1 (SRS-PRC-014).</param>
    /// <param name="area">The area, in the stored image.</param>
    /// <param name="imageWidth">Width of the stored image.</param>
    /// <param name="imageHeight">Height of the stored image.</param>
    public AreaBorderCorrection(BorderCorrectionTable? table, PixelRectangle area, int imageWidth, int imageHeight)
    {
        _table = table;
        _area = area;
        _imageHeight = imageHeight;
        _columns = new ColumnPosition[table is null ? 0 : area.Width];
        for (int column = 0; column < _columns.Length; column++)
        {
            var (first, next, fraction) = BorderCorrectionTable.Locate((area.Left + (column + 0.5)) / imageWidth, table!.Columns);
            _columns[column] = new ColumnPosition(first, next, fraction);
        }
    }

    /// <summary>One object per layer.</summary>
    public static AreaBorderCorrection[] ForLayers(BorderCorrectionTables? tables, PixelRectangle area, int imageWidth, int imageHeight) =>
        [.. Enumerable.Range(0, 3).Select(layer => new AreaBorderCorrection(tables?.Layers[layer], area, imageWidth, imageHeight))];

    /// <summary>The factors of a row of the area; row 0 is its first row.</summary>
    public Row GetRow(int row)
    {
        if (_table is null) return default;
        var (upper, lower, fraction) = BorderCorrectionTable.Locate((_area.Top + (row + 0.5)) / _imageHeight, _table.Rows);
        return new Row(_columns, _table.RowFactors(upper), _table.RowFactors(lower), fraction);
    }

    /// <summary>The factors of one row.</summary>
    public readonly ref struct Row
    {
        private readonly ReadOnlySpan<ColumnPosition> _columns;
        private readonly ReadOnlySpan<double> _upper;
        private readonly ReadOnlySpan<double> _lower;
        private readonly double _fraction;

        internal Row(ReadOnlySpan<ColumnPosition> columns, ReadOnlySpan<double> upper, ReadOnlySpan<double> lower, double fraction)
        {
            _columns = columns;
            _upper = upper;
            _lower = lower;
            _fraction = fraction;
        }

        /// <summary>The factor at the centre of the pixel in a column of the area; column 0 is its first column.</summary>
        public double this[int column]
        {
            get
            {
                if (_columns.IsEmpty) return 1.0;
                ColumnPosition position = _columns[column];
                double upper = _upper[position.Column];
                upper += position.Fraction * (_upper[position.NextColumn] - upper);
                double lower = _lower[position.Column];
                lower += position.Fraction * (_lower[position.NextColumn] - lower);
                return upper + _fraction * (lower - upper);
            }
        }
    }
}
