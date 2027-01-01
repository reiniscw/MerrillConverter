// Feasibility prototype - not production code.
//
// The camera lists the pixels it regards as saturated, one list per layer
// ("SatMapR", "SatMapG", "SatMapB"). Their raw values lie a little below the
// white level (around 4040 to 4060 of 4095 in most test files), so a raw
// converter would take them for valid values. This step raises them to the
// white level. The lists are not used by the Kalpanika X3F Tools; their
// layout (pairs of "pixels to skip" and "saturated pixels in a row", counted
// row by row over the whole stored image) was found by comparing them with
// the raw data.

namespace MerrillProto;

internal static class Saturation
{
    public static string Apply(RawImage image, Camf camf, ColorData color)
    {
        string[] names = ["SatMapR", "SatMapG", "SatMapB"];
        long total = (long)image.Columns * image.Rows;
        var raised = new int[3];
        var listed = new int[3];

        for (int k = 0; k < 3; k++)
        {
            if (!camf.Matrices.TryGetValue(names[k], out var map) || map.IsFloat) continue;
            uint[] runs = map.Integers;
            ushort white = (ushort)color.WhiteLevel[k];
            // Listed pixels that the bad pixel repair has replaced by darker
            // neighbours are left alone.
            double threshold = color.BlackLevel[k] + 0.9 * (white - color.BlackLevel[k]);

            long position = 0;
            for (int i = 0; i + 1 < runs.Length; i += 2)
            {
                position += runs[i];
                for (uint n = 0; n < runs[i + 1] && position < total; n++, position++)
                {
                    listed[k]++;
                    long index = position * 3 + k;
                    if (image.Data[index] < threshold) continue;
                    image.Data[index] = white;
                    raised[k]++;
                }
            }
        }

        return $"listed {string.Join(" ", listed)}, raised to white {string.Join(" ", raised)}";
    }
}
