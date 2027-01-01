using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Processing;

/// <summary>
/// Step 5 of the conversion: sets the pixels that the camera data list as
/// saturated to the white level of their layer (SRS-PRC-009, SRS-PRC-010).
/// </summary>
/// <remarks>
/// As in the prototype: a pair whose count of saturated pixels runs past the
/// end of the stored image ends there; a last number without its partner is
/// not used. A list that is missing or holds floating-point numbers counts as
/// empty, without a note (SRS-X3F-011).
/// </remarks>
public static class SaturatedPixelStep
{
    /// <summary>The lists of the first (bottom), second and third (top) layer.</summary>
    private static readonly string[] Lists = ["SatMapR", "SatMapG", "SatMapB"];

    /// <summary>Share of the range from black to white below which a listed pixel is left as it is (SRS-PRC-010).</summary>
    private const double Limit = 0.9;

    /// <summary>Sets the listed pixels at or above the limit to the white level.</summary>
    /// <param name="cameraData">The camera data of the file.</param>
    /// <param name="image">The stored image, changed in place.</param>
    /// <param name="levels">Black and white level in the steps of the values of <paramref name="image"/>.</param>
    /// <param name="context">The context of the conversion; the cancellation signal is checked once per pair of the lists.</param>
    public static void Apply(CameraData cameraData, RawImage image, BlackAndWhiteLevel levels, StepContext context)
    {
        ArgumentNullException.ThrowIfNull(cameraData);
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(levels);
        ArgumentNullException.ThrowIfNull(context);

        ushort[] data = image.Data;
        long total = (long)image.Width * image.Height;
        for (int layer = 0; layer < 3; layer++)
        {
            if (!cameraData.Matrices.TryGetValue(Lists[layer], out var list) || list.IsFloat) continue;

            ushort white = (ushort)levels.WhiteLevel[layer];
            double black = levels.BlackLevel[layer];
            double threshold = black + Limit * (white - black);
            var runs = list.Integers;

            long position = 0;
            for (int i = 0; i + 1 < runs.Count; i += 2)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                position += CameraDataNumber.AsUnsigned(runs[i]);
                long end = Math.Min(position + CameraDataNumber.AsUnsigned(runs[i + 1]), total);
                for (; position < end; position++)
                {
                    long index = position * 3 + layer;
                    if (data[index] >= threshold) data[index] = white;
                }
            }
        }
    }
}
