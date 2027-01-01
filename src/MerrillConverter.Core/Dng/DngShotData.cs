using System.Globalization;
using MerrillConverter.Core.X3f;

namespace MerrillConverter.Core.Dng;

/// <summary>
/// The shot data of the DNG (section 3.6 of the SRS): the entries of the
/// property list as fields of the first image directory and of the EXIF
/// directory, according to table 1 of the SRS. Entries that table 1 does not
/// name are not looked at (SRS-MET-006).
/// </summary>
/// <remarks>
/// Details that the SRS leaves open follow the prototype
/// (<c>Prototype/MerrillProto/DngWriter.Exif.cs</c>): values are trimmed and
/// a value that is empty after trimming counts as not present; numbers are
/// read in the invariant culture; exposure time, aperture and focal lengths
/// are rationals with the denominators of the prototype. A value that is not
/// a finite number or does not fit the number format of its field counts as
/// a value that table 1 does not name, and its field is left out.
/// </remarks>
internal static class DngShotData
{
    /// <summary>Seconds from 1970-01-01 to the end of the year 9999, the last time that EXIF can state.</summary>
    private static readonly double LastTime = (DateTime.MaxValue - DateTime.UnixEpoch).TotalSeconds;

    /// <summary>Builds the fields of the first image directory and those of the EXIF directory.</summary>
    public static (List<TiffEntry> FirstDirectory, List<TiffEntry> ExifDirectory) Build(PropertyList properties)
    {
        var first = new List<TiffEntry>();
        var exif = new List<TiffEntry>
        {
            TiffEntry.Undefined(DngTag.ExifVersion, "0230"u8.ToArray()),    // SRS-MET-002
        };

        // SRS-MET-003: local time of the camera, without a time zone.
        if (Number(properties, "TIME") is { } time && time > 0 && time < LastTime)
        {
            string text = DateTime.UnixEpoch.AddSeconds(time).ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture);
            first.Add(TiffEntry.Ascii(DngTag.DateTime, text));
            exif.Add(TiffEntry.Ascii(DngTag.DateTimeOriginal, text));
            exif.Add(TiffEntry.Ascii(DngTag.DateTimeDigitized, text));
        }

        if (ExposureTime(Text(properties, "SH_DESC")) is { } shown)
            exif.Add(TiffEntry.Rational(DngTag.ExposureTime, shown));
        else if (Number(properties, "SHUTTER") is { } seconds && seconds > 0 && Fraction(seconds, 1_000_000) is { } exposure)
            exif.Add(TiffEntry.Rational(DngTag.ExposureTime, exposure));

        if ((Number(properties, "AP_DESC") ?? Number(properties, "APERTURE")) is { } aperture && aperture > 0
            && Fraction(aperture, 10) is { } fNumber)
            exif.Add(TiffEntry.Rational(DngTag.FNumber, fNumber));

        ushort program = Text(properties, "PMODE") switch { "M" => 1, "P" => 2, "A" => 3, "S" => 4, _ => 0 };
        if (program != 0) exif.Add(TiffEntry.Short(DngTag.ExposureProgram, program));

        if (Number(properties, "ISO") is { } iso && iso is >= 1 and < 65536)
            exif.Add(TiffEntry.Short(DngTag.PhotographicSensitivity, (ushort)iso));

        if (Number(properties, "EXPCOMP") is { } compensation && Math.Abs(compensation) < int.MaxValue / 1e6)
            exif.Add(TiffEntry.SRational(DngTag.ExposureBiasValue, 1_000_000, compensation));

        // The values that the cameras write into their own JPEG images.
        ushort metering = Text(properties, "AEMODE") switch { "8" => 5, "A" => 2, "C" => 6, _ => 0 };
        if (metering != 0) exif.Add(TiffEntry.Short(DngTag.MeteringMode, metering));

        switch (Text(properties, "FLASH"))
        {
            case "ON": exif.Add(TiffEntry.Short(DngTag.Flash, 9)); break;   // fired, compulsory flash mode
            case "OFF": exif.Add(TiffEntry.Short(DngTag.Flash, 0)); break;  // not fired
        }

        if (Number(properties, "FLENGTH") is { } focalLength && focalLength > 0 && Fraction(focalLength, 10) is { } focal)
            exif.Add(TiffEntry.Rational(DngTag.FocalLength, focal));

        if (Number(properties, "FLEQ35MM") is { } equivalent && equivalent is >= 1 and < 65536)
            exif.Add(TiffEntry.Short(DngTag.FocalLengthIn35mmFilm, (ushort)equivalent));

        if (Text(properties, "WB_DESC") is { } whiteBalance)
            exif.Add(TiffEntry.Short(DngTag.WhiteBalance, (ushort)(whiteBalance == "Auto" ? 0 : 1)));

        if (Text(properties, "CAMSERIAL") is { } serial)
        {
            exif.Add(TiffEntry.Ascii(DngTag.BodySerialNumber, serial));
            first.Add(TiffEntry.Ascii(DngTag.CameraSerialNumber, serial));
        }

        if (LensSpecification(Range(properties, "LENSFRANGE"), Range(properties, "LENSARANGE")) is { } lens)
        {
            exif.Add(TiffEntry.Rational(DngTag.LensSpecification, lens));
            first.Add(TiffEntry.Rational(DngTag.LensInfo, lens));
        }

        return (first, exif);
    }

    /// <summary>
    /// SRS-MET-004: shortest and longest focal length, largest aperture at
    /// both; for a zoom lens the aperture at the longest focal length is
    /// unknown (0/0). Both ranges are needed.
    /// </summary>
    private static (uint, uint)[]? LensSpecification((double First, double Last)? focal, (double First, double Last)? aperture)
    {
        if (focal is not { } f || aperture is not { } a) return null;
        if (Fraction(f.First, 10) is not { } shortest || Fraction(f.Last, 10) is not { } longest
            || Fraction(a.First, 10) is not { } largest) return null;
        bool zoom = f.Last > f.First;
        return [shortest, longest, largest, zoom ? (0u, 0u) : largest];
    }

    /// <summary>
    /// The exposure time as the camera shows it: a fraction such as "1/160"
    /// is kept as it is; a number of seconds such as "2.0" is stored in tenths.
    /// </summary>
    private static (uint, uint)? ExposureTime(string? text)
    {
        if (text is null) return null;
        string[] parts = text.Split('/');
        if (parts.Length == 2)
        {
            return uint.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint numerator)
                && uint.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint denominator)
                && numerator > 0 && denominator > 0
                ? (numerator, denominator)
                : null;
        }
        return parts.Length == 1 && ParseNumber(text) is { } seconds && seconds > 0 ? Fraction(seconds, 10) : null;
    }

    /// <summary>A range such as "17 to 50", or a single value such as "19" (first = last).</summary>
    private static (double First, double Last)? Range(PropertyList properties, string name)
    {
        if (Text(properties, name) is not { } text) return null;
        string[] parts = text.Split(" to ", StringSplitOptions.TrimEntries);
        if (ParseNumber(parts[0]) is not { } first || first <= 0) return null;
        double last = parts.Length > 1 && ParseNumber(parts[1]) is { } value && value > 0 ? value : first;
        return (first, last);
    }

    /// <summary>The value as an unsigned rational with the given denominator, or null when it does not fit.</summary>
    private static (uint, uint)? Fraction(double value, uint denominator)
    {
        double numerator = Math.Round(value * denominator);
        return numerator is >= 0 and <= uint.MaxValue ? ((uint)numerator, denominator) : null;
    }

    private static string? Text(PropertyList properties, string name) =>
        properties[name]?.Trim() is { Length: > 0 } text ? text : null;

    private static double? Number(PropertyList properties, string name) => ParseNumber(Text(properties, name));

    private static double? ParseNumber(string? text) =>
        text is not null && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            && double.IsFinite(value)
            ? value
            : null;
}
