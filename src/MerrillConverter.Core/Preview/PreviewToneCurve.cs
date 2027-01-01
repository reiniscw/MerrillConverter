using MerrillConverter.Core.Colour;

namespace MerrillConverter.Core.Preview;

/// <summary>
/// The tone curve of appendix A of the SRS and the encoding with the sRGB
/// curve to 8 bits for the rendering of the preview images (SRS-PRV-007,
/// SRS-PRV-009, SRS-PRV-016).
/// </summary>
public static class PreviewToneCurve
{
    // Inputs and outputs of the points of the curve, as double.
    private static readonly double[] Inputs = [.. ToneCurve.Points.Select(point => (double)point.Input)];
    private static readonly double[] Outputs = [.. ToneCurve.Points.Select(point => (double)point.Output)];

    /// <summary>
    /// The tone curve at <paramref name="input"/> (SRS-PRV-009): linear
    /// between its points; 0 for an input of 0 or below, 1 for an input of 1
    /// or above.
    /// </summary>
    /// <param name="input">The linear value divided by the camera white.</param>
    /// <returns>The linear output, from 0 to 1.</returns>
    public static double Evaluate(double input)
    {
        if (input <= 0) return 0;
        if (input >= 1) return 1;

        // The last point at or below the input and the first point above it.
        int low = 0, high = Inputs.Length - 1;
        while (high - low > 1)
        {
            int middle = (low + high) / 2;
            if (Inputs[middle] <= input) low = middle;
            else high = middle;
        }
        return Outputs[low] + (Outputs[high] - Outputs[low]) * (input - Inputs[low]) / (Inputs[high] - Inputs[low]);
    }

    /// <summary>
    /// Encodes a linear value from 0 to 1 with the sRGB curve to 8 bits,
    /// rounded to the nearest whole number (halves to even); 0 at or below 0,
    /// 255 at or above 1.
    /// </summary>
    public static byte EncodeSrgb(double linear)
    {
        if (linear <= 0) return 0;
        if (linear >= 1) return 255;
        double encoded = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
        return (byte)Math.Round(encoded * 255);
    }

    /// <summary>
    /// Applies the tone curve to a colour in linear ProPhoto RGB, divided by
    /// the camera white, so that its hue stays (SRS-PRV-016): the largest and
    /// the smallest of the three values, limited to 0 to 1, go through the
    /// curve; the middle one keeps its relative place between them, which is
    /// what determines the hue of the HSV model. Raw converters apply
    /// <c>ProfileToneCurve</c> in the same way.
    /// </summary>
    /// <param name="red">Red; changed in place.</param>
    /// <param name="green">Green; changed in place.</param>
    /// <param name="blue">Blue; changed in place.</param>
    public static void Apply(ref double red, ref double green, ref double blue)
    {
        red = Math.Clamp(red, 0, 1);
        green = Math.Clamp(green, 0, 1);
        blue = Math.Clamp(blue, 0, 1);
        double largest = Math.Max(red, Math.Max(green, blue)), smallest = Math.Min(red, Math.Min(green, blue));
        double newLargest = Evaluate(largest);
        if (largest == smallest)
        {
            red = green = blue = newLargest;
            return;
        }
        double newSmallest = Evaluate(smallest), scale = (newLargest - newSmallest) / (largest - smallest);
        red = newSmallest + (red - smallest) * scale;
        green = newSmallest + (green - smallest) * scale;
        blue = newSmallest + (blue - smallest) * scale;
    }
}
