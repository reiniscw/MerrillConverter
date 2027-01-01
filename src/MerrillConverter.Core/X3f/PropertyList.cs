using System.Diagnostics.CodeAnalysis;

namespace MerrillConverter.Core.X3f;

/// <summary>
/// A list of named text values: the property list of an X3F file with the
/// shot data, or a property list of the camera data. An entry that is missing
/// or empty counts as not present (SRS-X3F-011).
/// </summary>
/// <remarks>
/// A test can build a property list with the constructor (section 8.9 of the
/// architecture documentation). When a name occurs more than once, the last
/// value counts.
/// </remarks>
public sealed class PropertyList
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly List<string> _names = [];

    /// <summary>Creates a property list from its entries, in the order of the file.</summary>
    public PropertyList(IEnumerable<KeyValuePair<string, string>> entries)
    {
        foreach (var (name, value) in entries)
        {
            if (!_values.ContainsKey(name)) _names.Add(name);
            _values[name] = value;
        }
    }

    /// <summary>A property list without entries.</summary>
    public static PropertyList Empty { get; } = new([]);

    /// <summary>
    /// The names of all entries in the order of their first occurrence,
    /// including those whose value is empty.
    /// </summary>
    public IReadOnlyList<string> Names => _names;

    /// <summary>
    /// Whether the property list of an X3F file names Adobe RGB as the colour
    /// space of the shot (SRS-COL-014); otherwise it is sRGB, also when the
    /// entry <c>COLORSPACE</c> is not present.
    /// </summary>
    public bool IsAdobeRgb => this["COLORSPACE"] == "AdobeRGB";

    /// <summary>The value of an entry, or null when the entry is missing or empty.</summary>
    public string? this[string name] => TryGetValue(name, out string? value) ? value : null;

    /// <summary>Looks up an entry. Returns false when it is missing or empty.</summary>
    public bool TryGetValue(string name, [NotNullWhen(true)] out string? value)
    {
        if (_values.TryGetValue(name, out value) && value.Length > 0) return true;
        value = null;
        return false;
    }
}
