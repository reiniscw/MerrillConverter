namespace MerrillConverter.Core.Processing;

/// <summary>
/// Whole numbers of the camera data as the lists of defective and saturated
/// pixels use them.
/// </summary>
internal static class CameraDataNumber
{
    /// <summary>
    /// The number as an unsigned 32-bit value, the type of the lists in the
    /// Kalpanika X3F Tools and in the prototype. The reader keeps signed
    /// 16-bit numbers with their sign; such a negative number becomes the
    /// large unsigned value the prototype reads, so that it lies outside the
    /// image as it does there.
    /// </summary>
    public static long AsUnsigned(long value) => unchecked((uint)value);
}
