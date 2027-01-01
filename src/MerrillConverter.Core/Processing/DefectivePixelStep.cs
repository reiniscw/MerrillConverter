using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Step 3 of the conversion: replaces the pixels that the camera data list as
/// defective (SRS-PRC-004, SRS-PRC-005).
/// </summary>
/// <remarks>
/// <para>
/// The five lists are read as in the Kalpanika X3F Tools; the details follow
/// the prototype. Positions that lie outside the stored image are ignored, a
/// pixel listed twice counts once. A list that is missing or holds
/// floating-point numbers counts as empty, without a note (SRS-X3F-011).
/// </para>
/// <list type="bullet">
/// <item><c>BadPixels</c>: one 32-bit number per pixel, the column of the
/// sensor in bits 8 to 19 and the row in bits 20 to 31; converted to the
/// stored image by subtracting the first column and row of
/// <c>KeepImageArea</c>, without scaling. Without <c>KeepImageArea</c> the
/// list is not used.</item>
/// <item><c>BadPixelsF20</c> and <c>Jpeg_BadClusters</c>: only with two
/// dimensions of which the first is 3; the second is the number of pixels,
/// each three numbers: row and column of the stored image and a third number
/// that is not used.</item>
/// <item><c>HighlightPixelsInfo</c>: four numbers: first column, first row,
/// column step, row step; every pixel of this grid to the end of the image,
/// when both steps are greater than 0.</item>
/// <item><c>BadPixelsChromaF23</c>: groups of a row followed by pairs of a
/// column and a number that is not used, each group ended by a column of
/// 0.</item>
/// </list>
/// <para>
/// The replaced value is the mean of the neighbours rounded half up, in
/// whole numbers. Within a pass a pixel uses only neighbours that are not
/// defective, whose values the pass does not change; the result therefore
/// does not depend on the order in which the pixels of a pass are replaced.
/// </para>
/// </remarks>
public static class DefectivePixelStep
{
    private const string BadPixels = "BadPixels";
    private const string KeepImageAreaName = "KeepImageArea";
    private const string HighlightPixelsInfo = "HighlightPixelsInfo";
    private const string BadPixelsChromaF23 = "BadPixelsChromaF23";

    /// <summary>The lists of three numbers per pixel: row, column, a number that is not used.</summary>
    private static readonly string[] TripleLists = ["BadPixelsF20", "Jpeg_BadClusters"];

    /// <summary>Replaces the listed pixels in passes, in all three layers.</summary>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="image">The stored image, changed in place.</param>
    /// <param name="context">The context of the conversion; the cancellation signal is checked once per pass.</param>
    public static void Apply(CameraData cameraData, RawImage image, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(context);

        var listed = new ListedPixels(image.Width, image.Height);
        ReadLists(cameraData, listed);
        context.CancellationToken.ThrowIfCancellationRequested();
        Replace(image, listed, context.CancellationToken);
    }

    private static void ReadLists(CameraData cameraData, ListedPixels listed)
    {
        // The order of the lists is that of the prototype; it does not change the result.
        if (cameraData.GetIntegers(KeepImageAreaName, 4) is { } keep &&
            cameraData.Matrices.TryGetValue(BadPixels, out var badPixels) && !badPixels.IsFloat)
        {
            long keepLeft = CameraDataNumber.AsUnsigned(keep[0]), keepTop = CameraDataNumber.AsUnsigned(keep[1]);
            foreach (long value in badPixels.Integers)
            {
                long entry = CameraDataNumber.AsUnsigned(value);
                listed.Add(((entry & 0x000fff00) >> 8) - keepLeft, ((entry & 0xfff00000) >> 20) - keepTop);
            }
        }

        foreach (string name in TripleLists)
        {
            if (!cameraData.Matrices.TryGetValue(name, out var list) || list.IsFloat ||
                list.Dimensions.Count != 2 || list.Dimensions[0] != 3)
                continue;
            for (int i = 0; i < list.Dimensions[1]; i++)
                listed.Add(CameraDataNumber.AsUnsigned(list.Integers[3 * i + 1]), CameraDataNumber.AsUnsigned(list.Integers[3 * i]));
        }

        if (cameraData.GetIntegers(HighlightPixelsInfo, 4) is { } grid)
        {
            long firstColumn = CameraDataNumber.AsUnsigned(grid[0]), firstRow = CameraDataNumber.AsUnsigned(grid[1]);
            long columnStep = CameraDataNumber.AsUnsigned(grid[2]), rowStep = CameraDataNumber.AsUnsigned(grid[3]);
            if (columnStep > 0 && rowStep > 0)
                for (long row = firstRow; row < listed.Height; row += rowStep)
                    for (long column = firstColumn; column < listed.Width; column += columnStep)
                        listed.Add(column, row);
        }

        if (cameraData.Matrices.TryGetValue(BadPixelsChromaF23, out var chroma) && !chroma.IsFloat)
        {
            const long NoRow = -1;
            long row = NoRow;
            var values = chroma.Integers;
            for (int i = 0; i < values.Count; i++)
            {
                long value = CameraDataNumber.AsUnsigned(values[i]);
                if (row == NoRow) row = value;
                else if (value == 0) row = NoRow;
                else
                {
                    listed.Add(value, row);
                    i++; // the number after the column is not used
                }
            }
        }
    }

    /// <summary>
    /// The passes of SRS-PRC-004 and SRS-PRC-005: four neighbours, else left
    /// and right, else above and below; once a pass replaces nothing, in
    /// addition exactly two neighbours of any direction. Ends when such a
    /// pass replaces nothing or no listed pixel is left.
    /// </summary>
    private static void Replace(RawImage image, ListedPixels listed, CancellationToken cancellationToken)
    {
        int width = image.Width, height = image.Height;
        bool[] defective = listed.Defective;
        ushort[] data = image.Data;
        var pending = listed.Pixels;
        var left = new List<int>();
        var replaced = new List<int>();
        bool acceptTwoNeighbours = false;
        Span<int> neighbours = stackalloc int[4];

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            left.Clear();
            replaced.Clear();

            foreach (int pixel in pending)
            {
                int x = pixel % width, y = pixel / width;
                bool hasLeft = x > 0 && !defective[pixel - 1];
                bool hasRight = x < width - 1 && !defective[pixel + 1];
                bool hasAbove = y > 0 && !defective[pixel - width];
                bool hasBelow = y < height - 1 && !defective[pixel + width];
                int good = (hasLeft ? 1 : 0) + (hasRight ? 1 : 0) + (hasAbove ? 1 : 0) + (hasBelow ? 1 : 0);

                if (hasLeft && hasRight && hasAbove && hasBelow) { }
                else if (hasLeft && hasRight) hasAbove = hasBelow = false;
                else if (hasAbove && hasBelow) hasLeft = hasRight = false;
                else if (!(acceptTwoNeighbours && good == 2))
                {
                    left.Add(pixel);
                    continue;
                }

                int count = 0;
                if (hasLeft) neighbours[count++] = (pixel - 1) * 3;
                if (hasRight) neighbours[count++] = (pixel + 1) * 3;
                if (hasAbove) neighbours[count++] = (pixel - width) * 3;
                if (hasBelow) neighbours[count++] = (pixel + width) * 3;

                int target = pixel * 3;
                for (int layer = 0; layer < 3; layer++)
                {
                    int sum = 0;
                    for (int n = 0; n < count; n++) sum += data[neighbours[n] + layer];
                    data[target + layer] = (ushort)((sum + count / 2) / count);
                }
                replaced.Add(pixel);
            }

            if (replaced.Count == 0)
            {
                if (acceptTwoNeighbours) return; // the listed pixels that are left keep their values
                acceptTwoNeighbours = true;
            }
            foreach (int pixel in replaced) defective[pixel] = false;
            (pending, left) = (left, pending);
        }
    }

    /// <summary>The listed pixels: a mark per pixel of the stored image and the list in the order of listing.</summary>
    private sealed class ListedPixels(int width, int height)
    {
        public int Width { get; } = width;

        public int Height { get; } = height;

        public bool[] Defective { get; } = new bool[width * height];

        public List<int> Pixels { get; } = [];

        /// <summary>Lists a pixel; positions outside the stored image and pixels listed before are ignored.</summary>
        public void Add(long column, long row)
        {
            if (column < 0 || column >= Width || row < 0 || row >= Height) return;
            int pixel = (int)(row * Width + column);
            if (Defective[pixel]) return;
            Defective[pixel] = true;
            Pixels.Add(pixel);
        }
    }
}
