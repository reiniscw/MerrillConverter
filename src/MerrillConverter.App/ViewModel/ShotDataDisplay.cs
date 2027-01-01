using MerrillConverter.App.Resources;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.App.ViewModel;

/// <summary>
/// The shot data of the selected file as the main window shows them
/// (SRS-UI-009, SRS-UI-010). A value whose entries are not present is empty.
/// </summary>
/// <param name="Camera">The camera model (<c>CAMMODEL</c>).</param>
/// <param name="Lens">Focal length and largest aperture of the lens, for example "19 mm F2.8" or "17-50 mm F2.8".</param>
/// <param name="ExposureTime">The exposure time, for example "1/160 s".</param>
/// <param name="Aperture">The aperture, for example "f/5.6", with the decimal separator of the language.</param>
/// <param name="Iso">The ISO value, for example "100".</param>
public sealed record ShotDataDisplay(string Camera, string Lens, string ExposureTime, string Aperture, string Iso)
{
    /// <summary>The ISO value with its name, for example "ISO 100".</summary>
    public string IsoText => Iso.Length == 0 ? string.Empty : $"ISO {Iso}";

    /// <summary>All values in one line, for a narrow window.</summary>
    public string Summary => string.Join(" \u00b7 ", new[] { Camera, Lens, ExposureTime, Aperture, IsoText }.Where(value => value.Length > 0));

    private const string RangeSeparator = " to ";

    /// <summary>
    /// Takes the values from the property list. The numbers are shown as the
    /// camera wrote them; exposure time and aperture come from the entries
    /// that the DNG uses as well (table 1 of the SRS).
    /// </summary>
    public static ShotDataDisplay From(PropertyList properties)
    {
        ArgumentNullException.ThrowIfNull(properties);

        string? exposureTime = Text(properties, "SH_DESC") ?? Text(properties, "SHUTTER");
        string? aperture = Text(properties, "AP_DESC") ?? Text(properties, "APERTURE");
        return new ShotDataDisplay(
            Text(properties, "CAMMODEL") ?? string.Empty,
            FormatLens(properties),
            exposureTime is null ? string.Empty : exposureTime + " s",
            aperture is null ? string.Empty : "f/" + aperture.Replace(".", Texts.CultureOf(Texts.Language).NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal),
            Text(properties, "ISO") ?? string.Empty);
    }

    /// <summary>
    /// "19 mm F2.8" for a lens with a fixed focal length, "17-50 mm F2.8" for
    /// a zoom lens (SRS-UI-010): the focal lengths of <c>LENSFRANGE</c> and
    /// the first value of <c>LENSARANGE</c>, the largest aperture.
    /// </summary>
    private static string FormatLens(PropertyList properties)
    {
        if (Text(properties, "LENSFRANGE") is not { } focalRange)
        {
            return string.Empty;
        }

        string[] focal = focalRange.Split(RangeSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        string focalLength = focal.Length > 1 && focal[0] != focal[^1] ? focal[0] + "-" + focal[^1] : focal[0];
        string lens = focalLength + " mm";

        if (Text(properties, "LENSARANGE") is { } apertureRange
            && apertureRange.Split(RangeSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) is [var largest, ..])
        {
            lens += " F" + largest;
        }

        return lens;
    }

    /// <summary>The value of an entry; <see langword="null"/> when it is missing or empty (SRS-X3F-011).</summary>
    private static string? Text(PropertyList properties, string name) =>
        properties[name]?.Trim() is { Length: > 0 } text ? text : null;
}
