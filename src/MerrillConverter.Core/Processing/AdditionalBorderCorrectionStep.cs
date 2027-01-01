using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// The additional border correction (SRS-PRC-016 to SRS-PRC-018): multiplies
/// the points of the border correction tables of the first and the third
/// layer by a factor that grows towards the edges of the table.
/// </summary>
public static class AdditionalBorderCorrectionStep
{
    /// <summary>
    /// The list of the camera data that names, per white balance setting, the
    /// matrix of 2 x 2 numbers of SRS-PRC-016.
    /// </summary>
    private const string FactorList = "WhiteBalanceColorShadingFactor";

    /// <summary>Applies the additional border correction to the tables.</summary>
    /// <param name="tables">The border correction tables of <see cref="BorderCorrectionStep"/>.</param>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="header">The file header; its white balance setting selects the value (SRS-COL-001 applies).</param>
    /// <param name="additionalBorderCorrection">Whether the additional border correction is switched on.</param>
    /// <param name="context">
    /// The context of the conversion. Receives the note
    /// <see cref="NoteCode.AdditionalBorderCorrectionNotAvailable"/> when the
    /// correction is switched on and the camera data do not contain its value
    /// for the white balance setting of the shot (SRS-PRC-018).
    /// </param>
    /// <returns>
    /// New tables with the corrected points of the first and the third layer
    /// and the table of the second layer unchanged; <paramref name="tables"/>
    /// itself when the correction is switched off or not available.
    /// </returns>
    public static BorderCorrectionTables Apply(
        BorderCorrectionTables tables, CameraData cameraData, X3fHeader header, bool additionalBorderCorrection, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(tables);
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(context);
        context.CancellationToken.ThrowIfCancellationRequested();

        if (!additionalBorderCorrection) return tables;
        if (cameraData.GetFloatsForWhiteBalance(FactorList, header.WhiteBalance, 4) is not { } value)
        {
            context.AddNote(NoteCode.AdditionalBorderCorrectionNotAvailable);
            return tables;
        }

        // First row f0, f1 for the first layer; second row g0, g1 for the third layer.
        return new BorderCorrectionTables(
        [
            Multiply(tables.Layers[0], value[0], value[1]),
            tables.Layers[1],
            Multiply(tables.Layers[2], value[2], value[3]),
        ]);
    }

    /// <summary>
    /// Multiplies each point by <c>1 + c1*r^2 + c0*r^4</c>, with
    /// <c>r^2 = (9*dx^2 + 4*dy^2) / 13</c> and <c>dx</c>, <c>dy</c> running
    /// from -1 to 1 over the columns and rows of the table (SRS-PRC-017).
    /// </summary>
    private static BorderCorrectionTable Multiply(BorderCorrectionTable table, double c0, double c1)
    {
        var factors = new double[table.Rows * table.Columns];
        for (int row = 0; row < table.Rows; row++)
        {
            double dy = 2.0 * row / (table.Rows - 1) - 1;
            for (int column = 0; column < table.Columns; column++)
            {
                double dx = 2.0 * column / (table.Columns - 1) - 1;
                double r2 = (dx * dx * 9 + dy * dy * 4) / 13;
                int i = row * table.Columns + column;
                factors[i] = table.Factors[i] * (1 + c1 * r2 + c0 * r2 * r2);
            }
        }
        return new BorderCorrectionTable(table.Rows, table.Columns, factors);
    }
}
