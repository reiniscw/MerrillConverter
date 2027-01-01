using System.Windows.Markup;

namespace MerrillConverter.App.Resources;

/// <summary>
/// A text of the user interface with the mark of its access key, the letter
/// that reaches the control together with Alt (SRS-UI-049):
/// <c>{r:AccessText Command_Start}</c> gives "_Convert all". The letter has an
/// entry of its own in the resources, so that the texts stay free of marks.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class AccessTextExtension : MarkupExtension
{
    private const string KeyPrefix = "AccessKey_";

    public AccessTextExtension()
    {
    }

    public AccessTextExtension(string key)
    {
        Key = key;
    }

    /// <summary>The key of the text in the resources.</summary>
    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    /// <summary>The key of the text whose letter is used, when it is not that of <see cref="Key"/>.</summary>
    public string? LetterOf { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) => Mark(Texts.Get(Key), Texts.Get(KeyPrefix + (LetterOf ?? Key)));

    /// <summary>Puts the mark before the first occurrence of the letter, at the beginning of a word if there is one.</summary>
    private static string Mark(string text, string letter)
    {
        int index = text.StartsWith(letter, StringComparison.OrdinalIgnoreCase)
            ? 0
            : text.IndexOf(" " + letter, StringComparison.OrdinalIgnoreCase) is >= 0 and var space ? space + 1
            : text.IndexOf(letter, StringComparison.OrdinalIgnoreCase);
        return index < 0 ? text : text.Insert(index, "_");
    }
}
