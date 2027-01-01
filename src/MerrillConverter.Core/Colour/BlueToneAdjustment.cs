namespace MerrillConverter.Core.Colour;

/// <summary>
/// The blue tone adjustment (SRS-COL-015 to SRS-COL-017, SRS-COL-022, SRS-PRV-015,
/// appendix C of the SRS): a fixed table of hue shifts that brings cyan and
/// blue tones closer to the camera image. The DNG writer stores the table;
/// the preview images are changed with <see cref="ShiftHue"/>.
/// </summary>
/// <remarks>
/// The hue is the one of the HSV model, computed from linear ProPhoto RGB
/// values, as the DNG specification defines it for
/// <c>ProfileHueSatMapData1</c>.
/// </remarks>
public static class BlueToneAdjustment
{
    /// <summary>Number of hue divisions of the table: one every 10 degrees from 0 degrees on.</summary>
    public const int HueDivisions = 36;

    /// <summary>Number of saturation divisions, the smallest that the DNG specification allows; both hold the same values.</summary>
    public const int SaturationDivisions = 2;

    /// <summary>Number of value divisions.</summary>
    public const int ValueDivisions = 1;

    /// <summary>
    /// The colour mode whose shots the table fits. In Neutral the camera turns
    /// cyan and blue tones towards blue; a colour chart in Standard shows no such
    /// turn (section 20 of the concept).
    /// </summary>
    private const string FittingColorMode = "Neutral";

    private const double DegreesPerDivision = 360.0 / HueDivisions;

    /// <summary>The first division with a shift: 140 degrees.</summary>
    private const int FirstShiftedDivision = 14;

    /// <summary>The shifts in degrees from <see cref="FirstShiftedDivision"/> on; all other divisions have the shift 0.</summary>
    private static readonly float[] Shifts = [1.7f, 5.8f, 13.4f, 18.0f, 16.7f, 15.5f, 14.3f, 12.0f, 8.4f, 4.6f, 1.5f];

    /// <summary>The hue shift of each division in degrees.</summary>
    public static IReadOnlyList<float> HueShifts { get; } = CreateHueShifts();

    /// <summary>Whether the adjustment, when it is switched on, acts on shots in this colour mode (SRS-COL-022).</summary>
    /// <param name="colorMode">The colour mode of the shot (SRS-COL-018).</param>
    public static bool ActsOn(string colorMode) => string.Equals(colorMode, FittingColorMode, StringComparison.Ordinal);

    /// <summary>
    /// The shift for a hue in degrees, from 0 to below 360: linear between
    /// the two neighbouring divisions, across 360 degrees as well.
    /// </summary>
    public static double ShiftAt(double hue)
    {
        double position = hue / DegreesPerDivision;
        int below = (int)position;
        double share = position - below;
        return HueShifts[below % HueDivisions] * (1 - share) + HueShifts[(below + 1) % HueDivisions] * share;
    }

    /// <summary>
    /// Shifts the hue of a colour given in linear ProPhoto RGB (D50);
    /// negative values count as 0. Saturation and value of the HSV model stay
    /// the same.
    /// </summary>
    /// <param name="red">Red; changed in place.</param>
    /// <param name="green">Green; changed in place.</param>
    /// <param name="blue">Blue; changed in place.</param>
    /// <returns>False when the colour has no hue or a hue without a shift; the three values are then left as they are.</returns>
    internal static bool ShiftHue(ref double red, ref double green, ref double blue)
    {
        double r = Math.Max(red, 0), g = Math.Max(green, 0), b = Math.Max(blue, 0);
        double value = Math.Max(r, Math.Max(g, b)), chroma = value - Math.Min(r, Math.Min(g, b));
        if (chroma <= 0) return false;

        // The hue in sixths of the circle.
        double sector = r == value ? (g - b) / chroma : g == value ? 2 + (b - r) / chroma : 4 + (r - g) / chroma;
        if (sector < 0) sector += 6;
        double shift = ShiftAt(sector * 60);
        if (shift == 0) return false;

        // The shifts are positive and below 60 degrees, and hues from 250 degrees on have none.
        sector += shift / 60;
        int whole = (int)sector;
        double part = sector - whole, low = value - chroma;
        double falling = value - chroma * part, rising = low + chroma * part;
        (red, green, blue) = whole switch
        {
            0 => (value, rising, low),
            1 => (falling, value, low),
            2 => (low, value, rising),
            3 => (low, falling, value),
            4 => (rising, low, value),
            _ => (value, low, falling),
        };
        return true;
    }

    private static float[] CreateHueShifts()
    {
        var shifts = new float[HueDivisions];
        Shifts.CopyTo(shifts, FirstShiftedDivision);
        return shifts;
    }
}
