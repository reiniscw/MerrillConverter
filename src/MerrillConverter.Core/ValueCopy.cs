namespace MerrillConverter.Core;

/// <summary>Copies the values that a data carrier keeps, after checking their number.</summary>
internal static class ValueCopy
{
    /// <summary>A copy of <paramref name="values"/>, which must hold exactly <paramref name="count"/> values.</summary>
    public static T[] Exactly<T>(IReadOnlyList<T> values, int count, string name)
    {
        ArgumentNullException.ThrowIfNull(values, name);
        if (values.Count != count)
            throw new ArgumentException($"{count} values are needed, {values.Count} are given.", name);
        return [.. values];
    }
}
