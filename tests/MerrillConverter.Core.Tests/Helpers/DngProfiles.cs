namespace MerrillConverter.Core.Tests.Helpers;

/// <summary>The colour profiles of a DNG with their fields as they are stored.</summary>
internal static class DngProfiles
{
    /// <summary>The fields that belong to a colour profile and that the first image directory holds for the main profile.</summary>
    private static readonly HashSet<ushort> ProfileTags =
    [
        TiffTag.ColorMatrix1, TiffTag.ForwardMatrix1, TiffTag.CalibrationIlluminant1, TiffTag.ProfileName,
        TiffTag.ProfileHueSatMapDims, TiffTag.ProfileHueSatMapData1, TiffTag.ProfileToneCurve, TiffTag.DefaultBlackRender,
    ];

    /// <summary>The main profile, then the additional ones in the order of the file; an additional one with all its fields.</summary>
    public static List<(string Name, Dictionary<ushort, byte[]> Fields)> Read(TiffFile file)
    {
        TiffDirectory first = file.Directories[0];
        return
        [
            Profile(first.Entries.Where(entry => ProfileTags.Contains(entry.Tag))),
            .. first.ExtraProfiles.Select(profile => Profile(profile.Entries)),
        ];
    }

    private static (string, Dictionary<ushort, byte[]>) Profile(IEnumerable<TiffEntry> entries)
    {
        TiffEntry[] fields = [.. entries];
        return (fields.Single(entry => entry.Tag == TiffTag.ProfileName).Text, fields.ToDictionary(entry => entry.Tag, entry => entry.Data));
    }
}
