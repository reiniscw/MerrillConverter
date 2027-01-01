// Feasibility prototype - not production code.
//
// Shot data: the properties of the X3F file as EXIF and DNG tags.

using System.Buffers.Binary;
using System.Globalization;

namespace MerrillProto;

internal static partial class DngWriter
{
    /// <summary>
    /// Translates the properties of an X3F file. Returns the tags for the
    /// first directory and those for the EXIF directory.
    /// </summary>
    private static (List<Entry> Main, List<Entry> Exif) BuildShotData(IReadOnlyDictionary<string, string> properties)
    {
        var main = new List<Entry>();
        var exif = new List<Entry>();
        var invariant = CultureInfo.InvariantCulture;

        string? Text(string name) =>
            properties.TryGetValue(name, out string? v) && v.Trim().Length > 0 ? v.Trim() : null;
        double? Number(string? text) =>
            text is not null && double.TryParse(text, NumberStyles.Float, invariant, out double d) ? d : null;

        exif.Add(new Entry(36864, TypeUndefined, 4, "0230"u8.ToArray()));           // ExifVersion

        // The camera stores its local time as seconds since 1970, without a time zone.
        if (Number(Text("TIME")) is { } time && time > 0)
        {
            string text = DateTime.UnixEpoch.AddSeconds(time).ToString("yyyy:MM:dd HH:mm:ss", invariant);
            main.Add(Ascii(306, text));                                             // DateTime
            exif.Add(Ascii(36867, text));                                           // DateTimeOriginal
            exif.Add(Ascii(36868, text));                                           // DateTimeDigitized
        }

        // Exposure time and aperture as the camera shows them ("1/160", "2.0", "5.6").
        if (Fraction(Text("SH_DESC")) is { } shutter)
            exif.Add(Rational(33434, shutter.Denominator, (double)shutter.Numerator / shutter.Denominator)); // ExposureTime
        else if (Number(Text("SHUTTER")) is { } seconds && seconds > 0)
            exif.Add(Rational(33434, 1000000, seconds));

        if ((Number(Text("AP_DESC")) ?? Number(Text("APERTURE"))) is { } aperture && aperture > 0)
            exif.Add(Rational(33437, 10, aperture));                                // FNumber

        if (Text("PMODE") is { } mode)
        {
            ushort program = mode switch { "M" => 1, "P" => 2, "A" => 3, "S" => 4, _ => 0 };
            if (program != 0) exif.Add(Short(34850, program));                      // ExposureProgram
        }

        if (Number(Text("ISO")) is { } iso && iso is > 0 and < 65536)
            exif.Add(Short(34855, (ushort)iso));                                    // ISOSpeedRatings

        if (Number(Text("EXPCOMP")) is { } compensation)
            exif.Add(SRational(37380, compensation));                               // ExposureBiasValue

        if (Text("AEMODE") is { } metering)
        {
            // Only the values seen in test files, translated as the camera
            // does it in its own JPEG: 8 = pattern, C = partial.
            ushort value = metering switch { "8" => 5, "C" => 6, _ => 0 };
            if (value != 0) exif.Add(Short(37383, value));                          // MeteringMode
        }

        if (Text("FLASH") is { } flash && flash is "ON" or "OFF")
            exif.Add(Short(37385, (ushort)(flash == "ON" ? 9 : 0)));                // Flash: fired (forced), not fired

        if (Number(Text("FLENGTH")) is { } focal && focal > 0)
            exif.Add(Rational(37386, 10, focal));                                   // FocalLength

        if (Text("WB_DESC") is { } wb)
            exif.Add(Short(41987, (ushort)(wb == "Auto" ? 0 : 1)));                 // WhiteBalance: auto, manual

        if (Number(Text("FLEQ35MM")) is { } equivalent && equivalent is > 0 and < 65536)
            exif.Add(Short(41989, (ushort)equivalent));                             // FocalLengthIn35mmFilm

        if (Text("CAMSERIAL") is { } serial)
        {
            exif.Add(Ascii(42033, serial));                                         // BodySerialNumber
            main.Add(Ascii(50735, serial));                                         // CameraSerialNumber
        }

        // Focal length range "19" or "17 to 50"; aperture range "2.8 to 16",
        // of which the first value is the largest aperture.
        var focalRange = Range(Text("LENSFRANGE"));
        var apertureRange = Range(Text("LENSARANGE"));
        if (focalRange is { } f && apertureRange is { } ap)
        {
            // The largest aperture at the long end of a zoom lens is not in the file.
            bool zoom = f.Last > f.First;
            var lens = new byte[32];
            void Put(int index, double value, bool known)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(lens.AsSpan(8 * index), known ? (uint)Math.Round(value * 10) : 0);
                BinaryPrimitives.WriteUInt32LittleEndian(lens.AsSpan(8 * index + 4), known ? 10u : 0u);
            }
            Put(0, f.First, true);
            Put(1, f.Last, true);
            Put(2, ap.First, true);
            Put(3, ap.First, !zoom);
            exif.Add(new Entry(42034, TypeRational, 4, lens));                      // LensSpecification
            main.Add(new Entry(50736, TypeRational, 4, lens));                      // LensInfo
        }

        return (main, exif);

        (double First, double Last)? Range(string? text)
        {
            if (text is null) return null;
            string[] parts = text.Split(" to ", StringSplitOptions.TrimEntries);
            if (Number(parts[0]) is not { } first || first <= 0) return null;
            double last = parts.Length > 1 && Number(parts[1]) is { } l && l > 0 ? l : first;
            return (first, last);
        }

        (uint Numerator, uint Denominator)? Fraction(string? text)
        {
            if (text is null) return null;
            string[] parts = text.Split('/');
            if (parts.Length == 2 && uint.TryParse(parts[0], out uint n) && uint.TryParse(parts[1], out uint d) && n > 0 && d > 0)
                return (n, d);
            if (parts.Length == 1 && Number(text) is { } seconds && seconds > 0)
                return ((uint)Math.Round(seconds * 10), 10);
            return null;
        }
    }
}
